using System.Net;
using BankAssist.Application.Applications;
using BankAssist.Application.Common;
using BankAssist.Application.Kyc;
using BankAssist.Application.Notifications;
using BankAssist.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BankAssist.Tests.Api;

[Collection(ApiCollection.Name)]
public class ApplicationFlowTests(ApiFactory api)
{
    [Fact]
    public async Task An_application_can_go_from_submitted_to_approved()
    {
        var customer = await api.CustomerAsync();
        var agent = await api.AgentAsync();
        var application = await customer.ApplyAsync();
        application.MissingDocuments.Should().HaveCount(3);

        (await agent.MoveAsync(application.Id, ApplicationStatus.UnderReview)).EnsureSuccessStatusCode();
        (await agent.MoveAsync(application.Id, ApplicationStatus.KycVerified)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        await agent.UploadAndVerifyAllAsync(customer, application.Id);
        (await agent.MoveAsync(application.Id, ApplicationStatus.KycVerified)).EnsureSuccessStatusCode();
        (await agent.MoveAsync(application.Id, ApplicationStatus.Approved, "Welcome")).EnsureSuccessStatusCode();

        var detail = await customer.GetAsync<ApplicationDetailDto>($"/api/v1/applications/{application.Id}");
        detail.Status.Should().Be(ApplicationStatus.Approved);
        detail.History.Select(h => h.ToStatus).Should().Equal(
            ApplicationStatus.Submitted, ApplicationStatus.UnderReview, ApplicationStatus.KycVerified, ApplicationStatus.Approved);

        var notifications = await customer.GetAsync<PagedResult<NotificationDto>>("/api/v1/notifications");
        notifications.Items[0].Title.Should().Be("Application approved");
        await api.InDbAsync(async db =>
            (await db.OutboxEmails.CountAsync(m => m.Subject.Contains("approved") && m.Body.Contains(application.Reference))).Should().Be(1));
    }

    [Fact]
    public async Task A_second_open_application_for_the_same_product_is_refused()
    {
        var customer = await api.CustomerAsync();
        await customer.ApplyAsync();
        (await customer.SendJsonAsync("/api/v1/applications", await customer.ApplicationRequestAsync())).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Applying_without_a_complete_profile_is_refused()
    {
        var customer = await api.CustomerAsync(withProfile: false);
        (await customer.SendJsonAsync("/api/v1/applications", await customer.ApplicationRequestAsync()))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Rejecting_without_remarks_is_refused()
    {
        var application = await (await api.CustomerAsync()).ApplyAsync();
        (await (await api.AgentAsync()).MoveAsync(application.Id, ApplicationStatus.Rejected)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task The_queue_can_be_filtered_and_paged()
    {
        var name = "Queue Tester";
        var customer = await api.CustomerAsync(name: name);
        await customer.ApplyAsync(ProductType.PersonalLoan);
        await customer.ApplyAsync(ProductType.CreditCard);
        var agent = await api.AgentAsync();

        var page = await agent.GetAsync<PagedResult<ApplicationListItemDto>>("/api/v1/applications?search=queue tester&pageSize=1&page=2");
        (page.TotalCount, page.Items.Count).Should().Be((2, 1));
        var cards = await agent.GetAsync<PagedResult<ApplicationListItemDto>>("/api/v1/applications?search=queue tester&productType=CreditCard");
        cards.Items.Should().ContainSingle().Which.CustomerName.Should().Be(name);

        var counts = await agent.GetAsync<Dictionary<ApplicationStatus, int>>("/api/v1/applications/counts?search=queue tester&status=Approved");
        counts.Should().Equal(new Dictionary<ApplicationStatus, int> { [ApplicationStatus.Submitted] = 2 }, "counts ignore the status filter");
        (await customer.GetAsync("/api/v1/applications/counts")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await agent.GetAsync("/api/v1/applications?pageSize=101")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task When_requests_race_only_one_wins()
    {
        // InMemory has no transactions or constraints, so this is only meaningful on PostgreSQL.
        if (ApiFactory.PostgresServer is null) return;

        var customer = await api.CustomerAsync();
        var request = await customer.ApplicationRequestAsync();
        var created = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => customer.SendJsonAsync("/api/v1/applications", request)));
        created.Select(r => r.StatusCode).Order().Should().Equal(
            HttpStatusCode.Created, HttpStatusCode.Conflict, HttpStatusCode.Conflict, HttpStatusCode.Conflict, HttpStatusCode.Conflict);

        var id = (await created.Single(r => r.IsSuccessStatusCode).ReadAsync<ApplicationDetailDto>()).Id;
        var agent = await api.AgentAsync();
        var moved = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => agent.MoveAsync(id, ApplicationStatus.UnderReview)));
        moved.Count(r => r.IsSuccessStatusCode).Should().Be(1);
        (await agent.GetAsync<ApplicationDetailDto>($"/api/v1/applications/{id}")).History.Should().HaveCount(2);
    }

    [Fact]
    public async Task A_customer_can_withdraw_an_application_and_then_apply_again()
    {
        var customer = await api.CustomerAsync();
        var application = await customer.ApplyAsync();
        application.CanWithdraw.Should().BeTrue();

        var withdrawn = await customer.PostAsync<ApplicationDetailDto>(
            $"/api/v1/applications/{application.Id}/withdraw", new WithdrawApplicationRequest("Changed my mind"));

        withdrawn.Status.Should().Be(ApplicationStatus.Withdrawn);
        withdrawn.CanWithdraw.Should().BeFalse();
        withdrawn.History.Last().Remarks.Should().Be("Changed my mind");
        (await customer.SendJsonAsync($"/api/v1/applications/{application.Id}/withdraw", new { }))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await customer.SendJsonAsync("/api/v1/applications", await customer.ApplicationRequestAsync()))
            .StatusCode.Should().Be(HttpStatusCode.Created, "a withdrawn application does not block a new one");
        (await customer.GetAsync<PagedResult<NotificationDto>>("/api/v1/notifications")).Items
            .Should().Contain(n => n.Title == "Application withdrawn");
    }

    [Fact]
    public async Task Only_the_owner_can_withdraw_an_application()
    {
        var application = await (await api.CustomerAsync()).ApplyAsync();
        (await (await api.CustomerAsync(name: "Meera Joshi")).SendJsonAsync($"/api/v1/applications/{application.Id}/withdraw", new { }))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await (await api.AgentAsync()).SendJsonAsync($"/api/v1/applications/{application.Id}/withdraw", new { }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
