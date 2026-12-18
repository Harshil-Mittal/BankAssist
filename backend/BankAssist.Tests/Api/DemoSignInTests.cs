using System.Net;
using System.Net.Http.Json;
using BankAssist.Api.Controllers;
using BankAssist.Application.Audit;
using BankAssist.Application.Settings;
using Microsoft.EntityFrameworkCore;

namespace BankAssist.Tests.Api;

[Collection(ApiCollection.Name)]
public class DemoSignInTests(ApiFactory api)
{
    private const string SettingUrl = "/api/v1/settings/demo-sign-in";

    [Fact]
    public async Task Quick_demo_sign_in_is_off_until_an_admin_turns_it_on()
    {
        var anonymous = api.Anonymous();
        (await anonymous.GetAsync<DemoSignInStatus>("/api/v1/auth/demo")).Enabled.Should().BeFalse();
        (await anonymous.PostAsync("/api/v1/auth/demo/admin", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await (await api.AgentAsync()).PutAsJsonAsync(SettingUrl, new SetDemoSignInRequest(true), ApiFactory.Json))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task When_on_each_button_signs_in_to_its_demo_account_and_the_normal_sign_in_still_works()
    {
        var admin = await api.AdminAsync();
        try
        {
            var saved = await (await admin.PutAsJsonAsync(SettingUrl, new SetDemoSignInRequest(true), ApiFactory.Json)).ReadAsync<DemoSignInDto>();
            saved.Enabled.Should().BeTrue();
            await api.InDbAsync(async db => (await db.AuditEntries.AnyAsync(e => e.Action == AuditActions.DemoSignInChanged)).Should().BeTrue());

            var anonymous = api.Anonymous();
            (await anonymous.GetAsync<DemoSignInStatus>("/api/v1/auth/demo")).Enabled.Should().BeTrue();
            foreach (var role in new[] { "Customer", "Agent", "Admin" })
            {
                var session = await (await anonymous.PostAsync($"/api/v1/auth/demo/{role.ToLowerInvariant()}", null)).ReadAsync<AuthResponse>();
                session.User.Role.Should().Be(role);
                session.AccessToken.Should().NotBeNullOrWhiteSpace();
            }
            (await anonymous.PostAsync("/api/v1/auth/demo/root", null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await api.AgentAsync()).Should().NotBeNull();
        }
        finally
        {
            (await admin.PutAsJsonAsync(SettingUrl, new SetDemoSignInRequest(false), ApiFactory.Json)).EnsureSuccessStatusCode();
        }
    }
}
