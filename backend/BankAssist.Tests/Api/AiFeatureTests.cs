using System.Net;
using BankAssist.Application.Assistant;
using BankAssist.Application.Audit;
using BankAssist.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BankAssist.Tests.Api;

[Collection(ApiCollection.Name)]
public class AiFeatureTests(ApiFactory api)
{
    private static object Ask(string question) => new { messages = new[] { new { fromCustomer = true, text = question } } };

    [Fact]
    public async Task The_help_chat_answers_from_the_customers_own_applications()
    {
        var customer = await api.CustomerAsync(name: "Chat Tester");
        var application = await customer.ApplyAsync();

        var reply = await customer.PostAsync<ChatReplyDto>("/api/v1/ai/chat", Ask("Which documents do I still need?"));

        reply.ModelId.Should().Be("fake");
        reply.Reply.Should().Contain(application.Reference).And.Contain("PAN card");
        reply.SuggestTicket.Should().BeFalse();
    }

    [Fact]
    public async Task The_help_chat_suggests_a_ticket_for_fraud_and_stores_nothing()
    {
        var customer = await api.CustomerAsync();
        var before = 0;
        await api.InDbAsync(async db => before = await db.Tickets.CountAsync());

        var reply = await customer.PostAsync<ChatReplyDto>("/api/v1/ai/chat", Ask("There is a fraud transaction on my account"));

        reply.SuggestTicket.Should().BeTrue();
        reply.TicketSubject.Should().NotBeNullOrWhiteSpace();
        await api.InDbAsync(async db => (await db.Tickets.CountAsync()).Should().Be(before));
    }

    [Fact]
    public async Task The_help_chat_is_for_customers_and_checks_its_input()
    {
        (await (await api.AgentAsync()).SendJsonAsync("/api/v1/ai/chat", Ask("Hi"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var customer = await api.CustomerAsync();
        var lastFromAssistant = new { messages = new[] { new { fromCustomer = false, text = "Hello" } } };
        (await customer.SendJsonAsync("/api/v1/ai/chat", lastFromAssistant)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await customer.SendJsonAsync("/api/v1/ai/chat", Ask(new string('a', 1001)))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task An_agent_can_assess_an_application_and_the_decision_notes_the_suggestion()
    {
        var customer = await api.CustomerAsync();
        var agent = await api.AgentAsync();
        var application = await customer.ApplyAsync();
        var url = $"/api/v1/ai/applications/{application.Id}";

        (await agent.GetAsync($"{url}/assessment")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var assessment = await agent.PostAsync<AssessmentDto>($"{url}/assess", new { });
        assessment.ModelId.Should().Be("fake");
        assessment.Recommendation.Should().Be(AiRecommendation.NeedsInformation, "no KYC documents are uploaded yet");
        assessment.Signals.Should().Contain(s => s.Label == "KYC incomplete" && s.Kind == SignalKind.Concern);

        api.Time.Advance(TimeSpan.FromSeconds(1));
        (await agent.MoveAsync(application.Id, ApplicationStatus.UnderReview)).EnsureSuccessStatusCode();
        (await agent.GetAsync<AssessmentDto>($"{url}/assessment")).IsStale.Should().BeTrue();

        await agent.UploadAndVerifyAllAsync(customer, application.Id);
        (await agent.MoveAsync(application.Id, ApplicationStatus.KycVerified)).EnsureSuccessStatusCode();
        api.Time.Advance(TimeSpan.FromSeconds(1));
        var fresh = await agent.PostAsync<AssessmentDto>($"{url}/assess", new { });
        fresh.Signals.Should().Contain(s => s.Label == "KYC verified");
        fresh.Recommendation.Should().NotBe(AiRecommendation.NeedsInformation);

        (await agent.MoveAsync(application.Id, ApplicationStatus.Approved)).EnsureSuccessStatusCode();
        await api.InDbAsync(async db =>
        {
            var entries = await db.AuditEntries.Where(e => e.EntityId == application.Id).ToListAsync();
            entries.Count(e => e.Action == AuditActions.ApplicationAssessed).Should().Be(2);
            entries.Single(e => e.Action == AuditActions.ApplicationStatusChanged && e.Summary.Contains("Approved"))
                .Summary.Should().EndWith($"(AI suggested: {ApplicationAssessmentService.Describe(fresh.Recommendation)})");
        });

        (await agent.SendJsonAsync($"{url}/assess", new { })).StatusCode.Should().Be(HttpStatusCode.Conflict, "a decided application is not assessed");
        (await agent.GetAsync<AssessmentDto>($"{url}/assessment")).Id.Should().Be(fresh.Id);
    }

    [Fact]
    public async Task Customers_cannot_see_or_request_assessments()
    {
        var customer = await api.CustomerAsync();
        var application = await customer.ApplyAsync();
        (await customer.SendJsonAsync($"/api/v1/ai/applications/{application.Id}/assess", new { })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await customer.GetAsync($"/api/v1/ai/applications/{application.Id}/assessment")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await (await api.AgentAsync()).SendJsonAsync($"/api/v1/ai/applications/{Guid.NewGuid()}/assess", new { })).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
