using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using BankAssist.Api.Controllers;
using BankAssist.Application.Audit;
using BankAssist.Application.Auth;
using Microsoft.EntityFrameworkCore;

namespace BankAssist.Tests.Api;

[Collection(ApiCollection.Name)]
public partial class AccountSecurityTests(ApiFactory api)
{
    private const string Login = "/api/v1/auth/login", Register = "/api/v1/auth/register";
    private const string NewPassword = "Another-Secret-42";

    private async Task<(HttpClient Client, RegisterRequest User, AuthResponse Session)> NewUserAsync()
    {
        var user = new RegisterRequest("Ravi Kumar", $"{Guid.NewGuid():N}@example.com", ApiFactory.Password);
        var client = api.Anonymous();
        var session = await (await client.PostAsJsonAsync(Register, user)).ReadAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new("Bearer", session.AccessToken);
        return (client, user, session);
    }

    private async Task<string> LastEmailAsync(string to, string subject)
    {
        string body = "";
        await api.InDbAsync(async db => body = (await db.OutboxEmails.AsNoTracking()
            .Where(m => m.ToAddress == to && m.Subject == $"BankAssist: {subject}")
            .OrderByDescending(m => m.Id).FirstAsync()).Body);
        return body;
    }

    private Task<HttpResponseMessage> SignInAsync(string email, string password, string? code = null) =>
        api.Anonymous().PostAsJsonAsync(Login, new LoginRequest(email, password, code));

    [GeneratedRegex(@"token=([^\s&]+)")]
    private static partial Regex TokenInLink();

    [GeneratedRegex(@"code is (\d{6})")]
    private static partial Regex CodeInEmail();

    [Fact]
    public async Task A_reset_link_sets_a_new_password_once_and_ends_every_session()
    {
        var (client, user, _) = await NewUserAsync();

        (await api.Anonymous().PostAsJsonAsync("/api/v1/auth/forgot-password", new ForgotPasswordRequest(user.Email)))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);
        var body = await LastEmailAsync(user.Email, "Reset your password");
        body.Should().Contain("/reset-password?email=");
        var token = Uri.UnescapeDataString(TokenInLink().Match(body).Groups[1].Value);

        var reset = new ResetPasswordRequest(user.Email, token, NewPassword);
        (await api.Anonymous().PostAsJsonAsync("/api/v1/auth/reset-password", reset)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await api.Anonymous().PostAsJsonAsync("/api/v1/auth/reset-password", reset with { NewPassword = "Third-Secret-42" }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest, "a reset link works once");

        (await client.PostAsync("/api/v1/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SignInAsync(user.Email, user.Password)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SignInAsync(user.Email, NewPassword)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await LastEmailAsync(user.Email, "Your password was reset")).Should().Contain("signed out");
    }

    [Fact]
    public async Task Forgot_password_does_not_reveal_whether_an_email_is_registered()
    {
        var response = await api.Anonymous().PostAsJsonAsync("/api/v1/auth/forgot-password", new ForgotPasswordRequest("nobody@example.com"));
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        await api.InDbAsync(async db => (await db.OutboxEmails.AnyAsync(m => m.ToAddress == "nobody@example.com")).Should().BeFalse());
    }

    [Fact]
    public async Task A_forged_reset_token_is_refused()
    {
        var (_, user, _) = await NewUserAsync();
        (await api.Anonymous().PostAsJsonAsync("/api/v1/auth/reset-password", new ResetPasswordRequest(user.Email, "forged", NewPassword)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Changing_the_password_needs_the_current_one_and_keeps_this_session()
    {
        var (client, user, _) = await NewUserAsync();

        (await client.PostAsJsonAsync("/api/v1/auth/change-password", new ChangePasswordRequest("Wrong-Password-1", NewPassword)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var session = await (await client.PostAsJsonAsync("/api/v1/auth/change-password", new ChangePasswordRequest(user.Password, NewPassword)))
            .ReadAsync<AuthResponse>();

        session.AccessToken.Should().NotBeEmpty();
        (await client.PostAsync("/api/v1/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.OK, "the new cookie replaced the old one");
        (await SignInAsync(user.Email, NewPassword)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Two_step_sign_in_asks_for_the_emailed_code()
    {
        var (client, user, _) = await NewUserAsync();
        (await client.PutAsJsonAsync("/api/v1/auth/security/two-factor", new TwoFactorRequest(true, "Wrong-Password-1")))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await (await client.PutAsJsonAsync("/api/v1/auth/security/two-factor", new TwoFactorRequest(true, user.Password)))
            .ReadAsync<SecuritySettingsDto>()).TwoFactorEnabled.Should().BeTrue();

        var first = await (await SignInAsync(user.Email, user.Password)).ReadAsync<LoginResponse>();
        first.CodeRequired.Should().BeTrue();
        first.Session.Should().BeNull();
        var code = CodeInEmail().Match(await LastEmailAsync(user.Email, "Your sign-in code")).Groups[1].Value;

        var wrong = code == "000000" ? "111111" : "000000";
        (await SignInAsync(user.Email, user.Password, wrong)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var second = await (await SignInAsync(user.Email, user.Password, code)).ReadAsync<LoginResponse>();
        second.Session!.User.Email.Should().Be(user.Email);
    }

    [Fact]
    public async Task Sign_ins_and_failures_are_audited()
    {
        var (_, user, session) = await NewUserAsync();
        await SignInAsync(user.Email, "Wrong-Password-1");
        await SignInAsync(user.Email, user.Password);

        await api.InDbAsync(async db =>
        {
            var actions = await db.AuditEntries.AsNoTracking().Where(a => a.ActorId == session.User.Id).Select(a => a.Action).ToListAsync();
            actions.Should().Contain([AuditActions.Registered, AuditActions.SignInFailed, AuditActions.SignedIn]);
        });
    }
}
