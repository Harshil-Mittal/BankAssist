using System.Net;
using System.Net.Http.Json;
using BankAssist.Application.Assistant;
using BankAssist.Application.Tickets;
using BankAssist.Domain.Enums;
using BankAssist.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.TestHost;

namespace BankAssist.Tests.Api;

[Collection(ApiCollection.Name)]
public class TicketTests(ApiFactory api)
{
    [Fact]
    public async Task An_agent_analyses_then_replies_and_the_customer_never_sees_the_analysis()
    {
        var customer = await api.CustomerAsync();
        var agent = await api.AgentAsync();
        var application = await customer.ApplyAsync();
        var ticket = await customer.PostAsync<TicketDetailDto>("/api/v1/tickets",
            new CreateTicketRequest("Slow application", "I am upset about this delay.", application.Id));

        var insight = await agent.PostAsync<AiInsightDto>($"/api/v1/ai/tickets/{ticket.Id}/analyze", new { });

        insight.ModelId.Should().Be("fake");
        insight.Sentiment.Should().Be(Sentiment.Negative);
        insight.SentimentScore.Should().BeInRange(-1, 0);
        insight.SuggestedReply.Should().StartWith("Dear Ravi Kumar,");
        insight.NextBestActions.Should().Contain(a => a.Action == "Request missing KYC");
        (await agent.GetAsync<TicketDetailDto>($"/api/v1/tickets/{ticket.Id}")).Messages.Should().BeEmpty("analysis must not send anything");

        api.Time.Advance(TimeSpan.FromSeconds(1));
        var replied = await agent.PostAsync<TicketDetailDto>($"/api/v1/tickets/{ticket.Id}/replies", new ReplyRequest("We are on it."));
        (replied.Status, replied.AssignedAgentName).Should().Be((TicketStatus.AwaitingCustomer, "Asha Agent"));
        replied.LatestInsight!.IsStale.Should().BeFalse("the agent's own reply does not change what the customer said");

        var seen = await customer.GetAsync<TicketDetailDto>($"/api/v1/tickets/{ticket.Id}");
        seen.Messages.Should().ContainSingle().Which.IsFromAgent.Should().BeTrue();
        seen.LatestInsight.Should().BeNull();

        await customer.PostAsync<TicketDetailDto>($"/api/v1/tickets/{ticket.Id}/replies", new ReplyRequest("Still waiting."));
        (await agent.GetAsync<TicketDetailDto>($"/api/v1/tickets/{ticket.Id}")).LatestInsight!.IsStale.Should().BeTrue();

        // Both replies are also sent by email: to the customer, then to the agent now handling the ticket.
        await api.InDbAsync(async db =>
        {
            var emails = await db.OutboxEmails.AsNoTracking().Where(m => m.Body.Contains(ticket.Reference)).ToListAsync();
            emails.Should().ContainSingle(m => m.Subject == "BankAssist: New reply from support" && m.Body.StartsWith("Dear Ravi Kumar,"));
            emails.Should().ContainSingle(m => m.Subject == "BankAssist: Customer replied" && m.ToAddress == DataSeeder.AgentEmail);
        });
    }

    [Fact]
    public async Task Personal_data_is_masked_before_it_reaches_the_assistant()
    {
        var spy = new SpyAssistant();
        await using var spied = api.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IAiAssistantService>(spy)));
        var customer = await api.CustomerAsync();
        var ticket = await customer.PostAsync<TicketDetailDto>("/api/v1/tickets",
            new CreateTicketRequest("From Ravi Kumar", "PAN ABCPK4321L, Aadhaar 2345 6789 0123, call 9812345678", null));
        await customer.PostAsync<TicketDetailDto>($"/api/v1/tickets/{ticket.Id}/replies", new ReplyRequest("or ravi@example.com"));

        // Same database and signing key, but with the assistant replaced.
        var agent = spied.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        agent.DefaultRequestHeaders.Authorization = (await api.AgentAsync()).DefaultRequestHeaders.Authorization;
        (await agent.PostAsync($"/api/v1/ai/tickets/{ticket.Id}/analyze", null)).EnsureSuccessStatusCode();

        spy.Received!.Subject.Should().Be("From [CUSTOMER]");
        spy.Received.Description.Should().Be("PAN [PAN], Aadhaar [AADHAAR], call [PHONE]");
        spy.Received.Messages.Should().ContainSingle().Which.Body.Should().Be("or [EMAIL]");
    }

    [Fact]
    public async Task The_inbox_counts_tickets_by_status()
    {
        var customer = await api.CustomerAsync(name: "Inbox Counter");
        var agent = await api.AgentAsync();
        foreach (var subject in new[] { "First", "Second" })
            await customer.PostAsync<TicketDetailDto>("/api/v1/tickets", new CreateTicketRequest(subject, "Please", null));
        var answered = await customer.PostAsync<TicketDetailDto>("/api/v1/tickets", new CreateTicketRequest("Third", "Please", null));
        await agent.PostAsync<TicketDetailDto>($"/api/v1/tickets/{answered.Id}/replies", new ReplyRequest("Done."));

        var counts = await agent.GetAsync<Dictionary<TicketStatus, int>>("/api/v1/tickets/counts?search=inbox counter");
        counts.Should().BeEquivalentTo(new Dictionary<TicketStatus, int> { [TicketStatus.Open] = 2, [TicketStatus.AwaitingCustomer] = 1 });
        (await customer.GetAsync("/api/v1/tickets/counts")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task An_empty_reply_is_refused()
    {
        var customer = await api.CustomerAsync();
        var ticket = await customer.PostAsync<TicketDetailDto>("/api/v1/tickets", new CreateTicketRequest("Help", "Please", null));
        (await customer.SendJsonAsync($"/api/v1/tickets/{ticket.Id}/replies", new ReplyRequest(" "))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private sealed class SpyAssistant : IAiAssistantService
    {
        public AiTicketContext? Received { get; private set; }

        public Task<AiAnalysisResult> AnalyzeAsync(AiTicketContext context, CancellationToken ct)
        {
            Received = context;
            return Task.FromResult(new AiAnalysisResult(new AiAnalysis("s", Sentiment.Neutral, 0, "r", []), "spy", 1, 1));
        }
    }

    [Fact]
    public async Task A_customer_can_rate_a_request_only_once_it_is_resolved()
    {
        var customer = await api.CustomerAsync();
        var agent = await api.AgentAsync();
        var ticket = await customer.PostAsync<TicketDetailDto>("/api/v1/tickets", new CreateTicketRequest("Card limit", "Please raise my limit.", null));

        (await customer.SendJsonAsync($"/api/v1/tickets/{ticket.Id}/rating", new RateTicketRequest(5, null)))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        await agent.PostAsync<TicketDetailDto>($"/api/v1/tickets/{ticket.Id}/replies", new ReplyRequest("Done."));
        (await agent.PutAsJsonAsync($"/api/v1/tickets/{ticket.Id}", new UpdateTicketRequest(TicketStatus.Resolved, TicketPriority.Medium), ApiFactory.Json))
            .EnsureSuccessStatusCode();

        (await customer.SendJsonAsync($"/api/v1/tickets/{ticket.Id}/rating", new RateTicketRequest(6, null)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await agent.SendJsonAsync($"/api/v1/tickets/{ticket.Id}/rating", new RateTicketRequest(5, null)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var rated = await customer.PostAsync<TicketDetailDto>($"/api/v1/tickets/{ticket.Id}/rating", new RateTicketRequest(4, " Quick reply "));
        (rated.Rating, rated.RatingComment).Should().Be((4, "Quick reply"));
    }
}
