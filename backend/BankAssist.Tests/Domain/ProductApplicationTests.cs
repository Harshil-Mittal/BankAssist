using BankAssist.Domain.Common;
using BankAssist.Domain.Entities;
using BankAssist.Domain.Enums;

namespace BankAssist.Tests.Domain;

public class ProductApplicationTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Agent = Guid.NewGuid();

    private static Customer NewCustomer(bool complete = true)
    {
        var customer = new Customer { UserId = Guid.NewGuid(), FullName = "Ravi Kumar", Email = "ravi@example.com" };
        if (!complete) return customer;
        customer.DateOfBirth = new DateOnly(1990, 1, 1);
        customer.Phone = "9812345678";
        customer.AddressLine = "4 Park Street";
        customer.City = "Kolkata";
        customer.State = "West Bengal";
        customer.PostalCode = "700016";
        customer.SetPan("ABCPK4321L");
        return customer;
    }

    private static ProductApplication Submit(Customer? customer = null, bool productActive = true) => ProductApplication.Submit(
        "APP-1", customer ?? NewCustomer(), new Product { Name = "Loan", Description = "d", Eligibility = "e", IsActive = productActive },
        100_000, 12, 900_000, EmploymentType.Salaried, null, Now);

    private static KycDocument Document(ProductApplication application, KycDocumentType type) => new()
    {
        ApplicationId = application.Id, Type = type, StorageKey = "k", OriginalFileName = "f.pdf", ContentType = "application/pdf"
    };

    /// <summary>Takes a new application to the given status by the normal route.</summary>
    private static ProductApplication InStatus(ApplicationStatus status)
    {
        var application = Submit();
        if (status == ApplicationStatus.Submitted) return application;
        if (status == ApplicationStatus.Withdrawn) { application.Withdraw(Guid.NewGuid(), "Ravi Kumar", null, Now); return application; }
        Move(application, ApplicationStatus.UnderReview);
        if (status == ApplicationStatus.UnderReview) return application;
        if (status == ApplicationStatus.Rejected) { Move(application, status, "No"); return application; }
        VerifyAll(application);
        Move(application, ApplicationStatus.KycVerified);
        if (status == ApplicationStatus.Approved) Move(application, status);
        return application;
    }

    private static void Move(ProductApplication application, ApplicationStatus status, string? remarks = null) =>
        application.ChangeStatus(status, Agent, "Agent", remarks, Now);

    private static void VerifyAll(ProductApplication application)
    {
        foreach (var type in ProductApplication.RequiredDocuments)
        {
            var document = Document(application, type);
            application.AttachDocument(document, Now);
            application.ReviewDocument(document.Id, approve: true, null, Agent, Now);
        }
    }

    public static TheoryData<ApplicationStatus, ApplicationStatus> AllPairs()
    {
        var data = new TheoryData<ApplicationStatus, ApplicationStatus>();
        foreach (var from in Enum.GetValues<ApplicationStatus>())
            foreach (var to in Enum.GetValues<ApplicationStatus>())
                data.Add(from, to);
        return data;
    }

    [Theory, MemberData(nameof(AllPairs))]
    public void Only_the_documented_transitions_are_allowed(ApplicationStatus from, ApplicationStatus to)
    {
        (ApplicationStatus, ApplicationStatus)[] allowed =
        [
            (ApplicationStatus.Submitted, ApplicationStatus.UnderReview),
            (ApplicationStatus.UnderReview, ApplicationStatus.KycVerified),
            (ApplicationStatus.UnderReview, ApplicationStatus.Rejected),
            (ApplicationStatus.KycVerified, ApplicationStatus.Approved),
            (ApplicationStatus.KycVerified, ApplicationStatus.Rejected)
        ];
        var application = InStatus(from);
        if (from == ApplicationStatus.UnderReview) VerifyAll(application);

        var move = () => Move(application, to, "Remarks");

        if (allowed.Contains((from, to)))
        {
            move.Should().NotThrow();
            application.Status.Should().Be(to);
        }
        else
        {
            move.Should().Throw<DomainRuleException>();
            application.Status.Should().Be(from);
        }
    }

    [Fact]
    public void Every_change_is_recorded_with_who_when_and_why()
    {
        var application = InStatus(ApplicationStatus.UnderReview);
        application.ChangeStatus(ApplicationStatus.Rejected, Agent, "Asha Agent", " Income too low ", Now.AddHours(1));

        application.History.Should().HaveCount(3);
        application.History.Last().Should().BeEquivalentTo(new
        {
            FromStatus = ApplicationStatus.UnderReview, ToStatus = ApplicationStatus.Rejected, ChangedByUserId = Agent,
            ChangedByName = "Asha Agent", Remarks = "Income too low", ChangedAt = Now.AddHours(1)
        });
    }

    [Fact]
    public void Rejecting_needs_remarks() =>
        FluentActions.Invoking(() => Move(InStatus(ApplicationStatus.UnderReview), ApplicationStatus.Rejected, " ")).Should().Throw<DomainRuleException>();

    [Fact]
    public void Kyc_cannot_be_verified_while_a_document_is_missing_or_pending()
    {
        var application = InStatus(ApplicationStatus.UnderReview);
        foreach (var type in ProductApplication.RequiredDocuments) application.AttachDocument(Document(application, type), Now);
        application.MissingDocuments.Should().BeEmpty();

        FluentActions.Invoking(() => Move(application, ApplicationStatus.KycVerified)).Should().Throw<DomainRuleException>();
    }

    [Fact]
    public void A_rejected_document_counts_as_missing_and_can_be_replaced()
    {
        var application = InStatus(ApplicationStatus.UnderReview);
        var blurry = Document(application, KycDocumentType.Pan);
        application.AttachDocument(blurry, Now);
        application.ReviewDocument(blurry.Id, approve: false, "Blurry", Agent, Now);
        application.MissingDocuments.Should().Contain(KycDocumentType.Pan);

        application.AttachDocument(Document(application, KycDocumentType.Pan), Now).Should().BeSameAs(blurry);

        application.Documents.Should().ContainSingle().Which.Status.Should().Be(VerificationStatus.Pending);
    }

    [Fact]
    public void A_verified_document_cannot_be_replaced()
    {
        var application = InStatus(ApplicationStatus.UnderReview);
        VerifyAll(application);
        FluentActions.Invoking(() => application.AttachDocument(Document(application, KycDocumentType.Pan), Now)).Should().Throw<DomainRuleException>();
    }

    [Fact]
    public void Applying_needs_a_complete_profile_and_an_active_product()
    {
        FluentActions.Invoking(() => Submit(NewCustomer(complete: false))).Should().Throw<DomainRuleException>();
        FluentActions.Invoking(() => Submit(productActive: false)).Should().Throw<DomainRuleException>();
    }

    [Fact]
    public void Only_the_masked_pan_is_kept() => NewCustomer().PanMasked.Should().Be("XXXXX4321X");

    [Theory]
    [InlineData(ApplicationStatus.Submitted)]
    [InlineData(ApplicationStatus.UnderReview)]
    [InlineData(ApplicationStatus.KycVerified)]
    public void An_undecided_application_can_be_withdrawn(ApplicationStatus status)
    {
        var application = InStatus(status);
        application.Withdraw(Guid.NewGuid(), "Ravi Kumar", "  Found a better rate  ", Now.AddHours(1));

        application.Status.Should().Be(ApplicationStatus.Withdrawn);
        application.IsClosed.Should().BeTrue();
        application.AllowedTransitions.Should().BeEmpty();
        application.History.Last().Should().BeEquivalentTo(new { FromStatus = status, ToStatus = ApplicationStatus.Withdrawn, Remarks = "Found a better rate" });
    }

    [Theory]
    [InlineData(ApplicationStatus.Approved)]
    [InlineData(ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.Withdrawn)]
    public void A_decided_or_withdrawn_application_cannot_be_withdrawn(ApplicationStatus status) =>
        FluentActions.Invoking(() => InStatus(status).Withdraw(Guid.NewGuid(), "Ravi Kumar", null, Now)).Should().Throw<DomainRuleException>();

    [Fact]
    public void Staff_cannot_move_an_application_to_withdrawn() =>
        FluentActions.Invoking(() => Move(InStatus(ApplicationStatus.Submitted), ApplicationStatus.Withdrawn)).Should().Throw<DomainRuleException>();
}
