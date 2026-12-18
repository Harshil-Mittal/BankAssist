using System.Net;
using System.Net.Http.Json;
using System.Text;
using BankAssist.Application.Analytics;
using BankAssist.Application.Audit;
using BankAssist.Application.Common;
using BankAssist.Application.Notifications;
using BankAssist.Application.Tickets;
using Microsoft.EntityFrameworkCore;

namespace BankAssist.Tests.Api;

[Collection(ApiCollection.Name)]
public class InsightsTests(ApiFactory api)
{
    [Fact]
    public async Task Staff_see_analytics_and_customers_do_not()
    {
        var customer = await api.CustomerAsync();
        await customer.ApplyAsync();
        var agent = await api.AgentAsync();

        var analytics = await agent.GetAsync<AnalyticsDto>("/api/v1/analytics?days=7");
        analytics.Days.Should().Be(7);
        analytics.ApplicationsByDay.Should().HaveCount(7);
        analytics.Kpis.ApplicationsReceived.Should().BePositive();
        analytics.Kpis.NewCustomers.Should().BePositive();

        (await agent.GetAsync("/api/v1/analytics?days=12")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await customer.GetAsync("/api/v1/analytics")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Admins_read_the_audit_log_and_agents_cannot()
    {
        var customer = await api.CustomerAsync();
        var application = await customer.ApplyAsync();
        var admin = await api.AdminAsync();

        var page = await admin.GetAsync<PagedResult<AuditEntryDto>>(
            $"/api/v1/audit?action={AuditActions.ApplicationSubmitted}&search={application.Reference}");
        page.Items.Should().ContainSingle().Which.ActorName.Should().Be("Ravi Kumar");

        (await (await api.AgentAsync()).GetAsync("/api/v1/audit")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Exports_are_csv_and_are_themselves_audited()
    {
        var customer = await api.CustomerAsync();
        await customer.PostAsync<TicketDetailDto>("/api/v1/tickets", new CreateTicketRequest("=HYPERLINK(\"x\")", "Please call me back.", null));
        var admin = await api.AdminAsync();

        var response = await admin.GetAsync("/api/v1/exports/tickets.csv");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/csv");
        response.Content.Headers.ContentDisposition!.FileName.Should().EndWith(".csv");
        var text = Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync());
        text.Should().Contain("\"'=HYPERLINK(\"\"x\"\")\"", "a formula typed by a customer must not run in Excel");

        (await (await api.AgentAsync()).GetAsync("/api/v1/exports/tickets.csv")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await api.InDbAsync(async db =>
            (await db.AuditEntries.AnyAsync(a => a.Action == AuditActions.DataExported && a.Summary.Contains("tickets"))).Should().BeTrue());
    }

    [Fact]
    public async Task Turning_off_ticket_emails_keeps_the_in_app_notification_only()
    {
        var customer = await api.CustomerAsync(name: "Meera Iyer");
        (await (await customer.PutAsJsonAsync("/api/v1/notifications/preferences", new NotificationPreferencesDto(true, true, false)))
            .ReadAsync<NotificationPreferencesDto>()).Tickets.Should().BeFalse();
        (await customer.GetAsync<NotificationPreferencesDto>("/api/v1/notifications/preferences")).Should().Be(new NotificationPreferencesDto(true, true, false));

        var ticket = await customer.PostAsync<TicketDetailDto>("/api/v1/tickets", new CreateTicketRequest("Card limit", "Please raise my limit.", null));
        await (await api.AgentAsync()).PostAsync<TicketDetailDto>($"/api/v1/tickets/{ticket.Id}/replies", new ReplyRequest("Done."));

        await api.InDbAsync(async db =>
        {
            (await db.OutboxEmails.AnyAsync(m => m.Body.Contains(ticket.Reference) && m.Body.StartsWith("Dear Meera Iyer"))).Should().BeFalse();
            (await db.Notifications.AnyAsync(n => n.Message.Contains(ticket.Reference))).Should().BeTrue();
        });
    }

    [Theory]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("-42.5", "-42.5")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("a,b", "\"a,b\"")]
    [InlineData("say \"hi\"", "\"say \"\"hi\"\"\"")]
    public void Csv_cells_are_quoted_and_defused(string value, string expected) => Csv.Cell(value).Should().Be(expected);
}
