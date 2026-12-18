using System.Net;
using BankAssist.Application.Kyc;
using BankAssist.Application.Tickets;
using BankAssist.Domain.Enums;

namespace BankAssist.Tests.Api;

[Collection(ApiCollection.Name)]
public class AuthorizationTests(ApiFactory api)
{
    [Fact]
    public async Task A_customer_cannot_reach_another_customers_data()
    {
        var owner = await api.CustomerAsync();
        var other = await api.CustomerAsync(name: "Other Person");
        var application = await owner.ApplyAsync();
        var document = await (await owner.UploadAsync(application.Id, KycDocumentType.Pan)).ReadAsync<KycDocumentDto>();
        var ticket = await owner.PostAsync<TicketDetailDto>("/api/v1/tickets", new CreateTicketRequest("Help", "Please", application.Id));
        var documents = $"/api/v1/applications/{application.Id}/documents";

        HttpResponseMessage[] responses =
        [
            await other.GetAsync($"/api/v1/applications/{application.Id}"),
            await other.GetAsync(documents),
            await other.GetAsync($"{documents}/{document.Id}/download-link"),
            await other.UploadAsync(application.Id, KycDocumentType.Aadhaar),
            await other.GetAsync($"/api/v1/tickets/{ticket.Id}"),
            await other.SendJsonAsync($"/api/v1/tickets/{ticket.Id}/replies", new ReplyRequest("Hi")),
            await other.SendJsonAsync("/api/v1/tickets", new CreateTicketRequest("Help", "Please", application.Id))
        ];

        // 404, not 403, so that the response does not confirm that the record exists.
        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.NotFound);
        (await owner.GetAsync($"/api/v1/applications/{application.Id}")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("GET", "/api/v1/applications")]
    [InlineData("GET", "/api/v1/tickets")]
    [InlineData("GET", "/api/v1/users")]
    [InlineData("POST", "/api/v1/products")]
    [InlineData("POST", "/api/v1/applications/8a0c7d3e-0000-4000-8000-000000000000/status")]
    [InlineData("POST", "/api/v1/ai/tickets/8a0c7d3e-0000-4000-8000-000000000000/analyze")]
    public async Task Customers_cannot_use_staff_endpoints(string method, string url)
    {
        var customer = await api.CustomerAsync();
        (await customer.SendAsync(new HttpRequestMessage(new HttpMethod(method), url))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await api.Anonymous().SendAsync(new HttpRequestMessage(new HttpMethod(method), url))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("GET", "/api/v1/users")]
    [InlineData("POST", "/api/v1/products")]
    public async Task Agents_cannot_use_admin_endpoints(string method, string url)
    {
        var agent = await api.AgentAsync();
        (await agent.SendAsync(new HttpRequestMessage(new HttpMethod(method), url))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Responses_carry_security_headers()
    {
        var response = await api.Anonymous().GetAsync("/api/v1/products");
        response.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
        response.Headers.GetValues("X-Frame-Options").Should().Equal("DENY");
        response.Headers.Should().Contain(h => h.Key == "Strict-Transport-Security");
        response.Headers.Should().Contain(h => h.Key == "Content-Security-Policy");
    }
}
