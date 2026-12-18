using System.Net;
using System.Net.Http.Json;
using BankAssist.Application.Assistant;
using BankAssist.Application.Audit;
using BankAssist.Application.Common;
using BankAssist.Application.Settings;
using BankAssist.Domain.Enums;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BankAssist.Tests.Api;

[Collection(ApiCollection.Name)]
public class SettingsTests(ApiFactory api)
{
    private const string Url = "/api/v1/settings/ai";

    [Fact]
    public async Task Only_admins_see_the_ai_settings_and_the_sample_engine_is_the_default()
    {
        (await (await api.AgentAsync()).GetAsync(Url)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var settings = await (await api.AdminAsync()).GetAsync<AiSettingsDto>(Url);

        settings.Provider.Should().Be(AiProvider.Sample);
        settings.Providers.Should().ContainSingle(p => p.Provider == AiProvider.Groq).Which.Configured.Should().BeFalse();
    }

    [Fact]
    public async Task A_provider_without_its_key_cannot_be_chosen()
    {
        var response = await (await api.AdminAsync()).PutAsJsonAsync(Url, new SetAiProviderRequest(AiProvider.Groq), ApiFactory.Json);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Switching_providers_takes_effect_at_once_and_a_failure_falls_back_to_the_sample_engine()
    {
        var groq = new StubChat();
        await using var withGroq = api.WithWebHostBuilder(b =>
        {
            b.UseSetting("Ai:Groq:ApiKey", "test-key");
            b.ConfigureTestServices(s => s.AddKeyedSingleton<IAiHelpChat>(AiProvider.Groq, groq));
        });
        var admin = Client(withGroq, await api.AdminAsync());
        var customer = Client(withGroq, await api.CustomerAsync());
        var ask = new { messages = new[] { new { fromCustomer = true, text = "Hello" } } };

        try
        {
            var saved = await (await admin.PutAsJsonAsync(Url, new SetAiProviderRequest(AiProvider.Groq), ApiFactory.Json)).ReadAsync<AiSettingsDto>();
            saved.Provider.Should().Be(AiProvider.Groq);
            saved.ChangedBy.Should().NotBeNullOrWhiteSpace();
            await api.InDbAsync(async db => (await db.AuditEntries.AnyAsync(e => e.Action == AuditActions.AiProviderChanged)).Should().BeTrue());

            (await customer.PostAsync<ChatReplyDto>("/api/v1/ai/chat", ask)).ModelId.Should().Be("groq/test");

            groq.Fail = true;
            (await customer.PostAsync<ChatReplyDto>("/api/v1/ai/chat", ask)).ModelId.Should().Be("fake");

            var test = await admin.PostAsync<AiTestResult>($"{Url}/test", new SetAiProviderRequest(AiProvider.Groq));
            test.Succeeded.Should().BeFalse();
            test.Message.Should().Contain("Rate limit");
        }
        finally
        {
            (await admin.PutAsJsonAsync(Url, new SetAiProviderRequest(AiProvider.Sample), ApiFactory.Json)).EnsureSuccessStatusCode();
        }
    }

    private static HttpClient Client(WebApplicationFactory<Program> factory, HttpClient signedIn)
    {
        var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Authorization = signedIn.DefaultRequestHeaders.Authorization;
        return client;
    }

    private sealed class StubChat : IAiHelpChat
    {
        public bool Fail { get; set; }

        public Task<HelpChatResult> AnswerAsync(HelpChatContext context, CancellationToken ct) => Fail
            ? throw new ExternalServiceException("The assistant is unavailable right now.", new HttpRequestException("Rate limit reached."))
            : Task.FromResult(new HelpChatResult(new HelpAnswer("Hi from Groq.", false, null), "groq/test", 1, 1));
    }
}
