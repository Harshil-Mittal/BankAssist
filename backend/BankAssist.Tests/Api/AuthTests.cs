using System.Net;
using System.Net.Http.Json;
using BankAssist.Api.Controllers;
using BankAssist.Application.Auth;
using BankAssist.Application.Common;
using BankAssist.Application.Users;

namespace BankAssist.Tests.Api;

[Collection(ApiCollection.Name)]
public class AuthTests(ApiFactory api)
{
    private const string Login = "/api/v1/auth/login", Refresh = "/api/v1/auth/refresh", Register = "/api/v1/auth/register";

    private static RegisterRequest NewUser(string password = ApiFactory.Password) => new("Ravi Kumar", $"{Guid.NewGuid():N}@example.com", password);

    private static string RefreshCookie(HttpResponseMessage response) =>
        response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("bankassist_refresh="));

    private async Task<HttpStatusCode> RefreshWithAsync(string setCookie)
    {
        using var client = api.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        var request = new HttpRequestMessage(HttpMethod.Post, Refresh) { Headers = { { "Cookie", setCookie.Split(';')[0] } } };
        return (await client.SendAsync(request)).StatusCode;
    }

    [Fact]
    public async Task Registering_creates_a_customer_and_keeps_the_refresh_token_out_of_the_body()
    {
        var response = await api.Anonymous().PostAsJsonAsync(Register, NewUser());

        var cookie = RefreshCookie(response);
        cookie.Should().ContainAll("httponly", "secure", "samesite=strict", "path=/api/v1/auth");
        (await response.Content.ReadAsStringAsync()).Should().NotContain(cookie.Split(';')[0].Split('=')[1]);
        (await response.ReadAsync<AuthResponse>()).User.Role.Should().Be(Roles.Customer);
    }

    [Theory]
    [InlineData("short1!A")]
    [InlineData("nouppercase1!")]
    [InlineData("NoDigitsHere!")]
    public async Task A_weak_password_is_refused(string password) =>
        (await api.Anonymous().PostAsJsonAsync(Register, NewUser(password))).StatusCode.Should().Be(HttpStatusCode.BadRequest);

    [Fact]
    public async Task An_email_can_only_be_registered_once()
    {
        var user = NewUser();
        (await api.Anonymous().PostAsJsonAsync(Register, user)).EnsureSuccessStatusCode();
        (await api.Anonymous().PostAsJsonAsync(Register, user with { Email = user.Email.ToUpperInvariant() }))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account()
    {
        var user = NewUser();
        await api.Anonymous().PostAsJsonAsync(Register, user);
        for (var i = 0; i < 5; i++)
            (await api.Anonymous().PostAsJsonAsync(Login, new LoginRequest(user.Email, "wrong"))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        (await api.Anonymous().PostAsJsonAsync(Login, new LoginRequest(user.Email, user.Password))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Unknown_email_and_wrong_password_look_the_same()
    {
        var user = NewUser();
        await api.Anonymous().PostAsJsonAsync(Register, user);
        async Task<string> DetailAsync(string email)
        {
            var response = await api.Anonymous().PostAsJsonAsync(Login, new LoginRequest(email, "wrong"));
            return (await response.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>())!.Detail!;
        }
        (await DetailAsync(user.Email)).Should().Be(await DetailAsync("nobody@example.com"));
    }

    [Fact]
    public async Task A_refresh_token_works_once_and_reuse_ends_the_whole_session()
    {
        var client = api.Anonymous();
        var first = RefreshCookie(await client.PostAsJsonAsync(Register, NewUser()));
        var second = RefreshCookie(await client.PostAsync(Refresh, null));
        second.Should().NotBe(first);

        (await RefreshWithAsync(first)).Should().Be(HttpStatusCode.Unauthorized, "it was already used");
        (await RefreshWithAsync(second)).Should().Be(HttpStatusCode.Unauthorized, "reuse suggests theft, so the family is revoked");
    }

    [Fact]
    public async Task Logging_out_ends_the_session_on_the_server()
    {
        var client = api.Anonymous();
        var cookie = RefreshCookie(await client.PostAsJsonAsync(Register, NewUser()));
        (await client.PostAsync("/api/v1/auth/logout", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await RefreshWithAsync(cookie)).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_deactivated_user_cannot_sign_in_or_refresh()
    {
        var user = NewUser();
        var registered = await api.Anonymous().PostAsJsonAsync(Register, user);
        var session = await registered.ReadAsync<AuthResponse>();
        var admin = await api.AdminAsync();

        (await admin.PutAsJsonAsync($"/api/v1/users/{session.User.Id}/active", new SetUserActiveRequest(false))).EnsureSuccessStatusCode();

        (await RefreshWithAsync(RefreshCookie(registered))).Should().Be(HttpStatusCode.Unauthorized);
        (await api.Anonymous().PostAsJsonAsync(Login, new LoginRequest(user.Email, user.Password))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}

/// <summary>These tests change the clock or the limits, so each has an API of its own.</summary>
public class AuthExpiryTests
{
    // The JWT library compares against the real clock, so these tokens are issued in the past instead of moving time on.
    [Theory]
    [InlineData(14, HttpStatusCode.OK)]
    [InlineData(16, HttpStatusCode.Unauthorized)]
    public async Task Access_tokens_last_15_minutes(int ageInMinutes, HttpStatusCode expected)
    {
        await using var api = new ApiFactory { Time = new(DateTimeOffset.UtcNow.AddMinutes(-ageInMinutes)) };
        await api.InitializeAsync();
        var client = await api.CustomerAsync(withProfile: false);
        (await client.GetAsync("/api/v1/profile/me")).StatusCode.Should().Be(expected);
        await ((IAsyncLifetime)api).DisposeAsync();
    }

    [Fact]
    public async Task A_session_ends_7_days_after_sign_in_even_if_it_is_used()
    {
        await using var api = new ApiFactory();
        await api.InitializeAsync();
        var client = await api.CustomerAsync(withProfile: false);

        api.Time.Advance(TimeSpan.FromDays(6));
        (await client.PostAsync("/api/v1/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        api.Time.Advance(TimeSpan.FromDays(1.1));
        (await client.PostAsync("/api/v1/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        await ((IAsyncLifetime)api).DisposeAsync();
    }

    private sealed class LimitedApi : ApiFactory { protected override int LoginsPerMinute => 3; }

    [Fact]
    public async Task Sign_in_attempts_are_rate_limited()
    {
        await using var api = new LimitedApi();
        await api.InitializeAsync();
        var client = api.Anonymous();
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
            statuses.Add((await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("a@example.com", "x"))).StatusCode);

        statuses.Should().Equal(HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests);
        await ((IAsyncLifetime)api).DisposeAsync();
    }
}
