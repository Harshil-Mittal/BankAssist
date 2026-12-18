using System.Linq.Expressions;
using BankAssist.Application.Abstractions;
using BankAssist.Application.Assistant;
using BankAssist.Application.Audit;
using BankAssist.Application.Common;
using BankAssist.Application.Kyc;
using BankAssist.Application.Notifications;
using BankAssist.Domain.Entities;
using BankAssist.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BankAssist.Application.Applications;

public sealed class ApplicationService(
    IAppDbContext db, ICurrentUser user, NotificationPublisher notifications, AuditLog audit, TimeProvider time)
{
    private static readonly Expression<Func<ProductApplication, ApplicationListItemDto>> ListProjection = a =>
        new ApplicationListItemDto(a.Id, a.Reference, a.Customer.FullName, a.Product.Name, a.Product.Type,
            a.Status, a.RequestedAmount, a.CreatedAt, a.UpdatedAt);

    public async Task<ApplicationDetailDto> CreateAsync(CreateApplicationRequest request, CancellationToken ct)
    {
        var customer = await db.Customers.SingleOrDefaultAsync(c => c.UserId == user.Id, ct)
            ?? throw new NotFoundException("Profile");
        var product = await db.Products.SingleOrDefaultAsync(p => p.Id == request.ProductId && p.IsActive, ct)
            ?? throw new NotFoundException("Product");

        ValidateAgainstProduct(request, product);

        // A filtered unique index enforces the same rule if two requests arrive together.
        var hasOpen = await db.Applications.AnyAsync(a =>
            a.CustomerId == customer.Id && a.ProductId == product.Id &&
            a.Status != ApplicationStatus.Approved && a.Status != ApplicationStatus.Rejected && a.Status != ApplicationStatus.Withdrawn, ct);
        if (hasOpen) throw new ConflictException("You already have an application in progress for this product.");

        var now = time.UtcNow();
        var application = ProductApplication.Submit(
            ReferenceNumber.Create("APP", now), customer, product, request.RequestedAmount, request.TenureMonths,
            request.AnnualIncome, request.EmploymentType, request.Purpose?.Trim(), now);
        db.Applications.Add(application);
        await notifications.InAppAndEmailAsync(customer, NotificationTopic.Applications, "Application received",
            $"We have received your application {application.Reference} for {product.Name}.", LinkTo(application), ct);
        audit.Record(AuditActions.ApplicationSubmitted, $"Submitted {application.Reference} for {product.Name}", "Application", application.Id);
        await db.SaveChangesAsync(ct);
        return ToDetail(application);
    }

    public Task<PagedResult<ApplicationListItemDto>> ListMineAsync(PageQuery page, CancellationToken ct) =>
        db.Applications.AsNoTracking()
            .Where(a => a.Customer.UserId == user.Id)
            .OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id)
            .Select(ListProjection).ToPagedResultAsync(page, ct);

    /// <summary>Staff queue, oldest first so that nobody waits behind newer applications.</summary>
    public Task<PagedResult<ApplicationListItemDto>> QueueAsync(ApplicationQuery query, CancellationToken ct) =>
        Filter(query).OrderBy(a => a.CreatedAt).ThenBy(a => a.Id).Select(ListProjection).ToPagedResultAsync(query, ct);

    /// <summary>How many applications are in each status, for the same filters as the queue apart from the status itself.</summary>
    public Task<Dictionary<ApplicationStatus, int>> CountByStatusAsync(ApplicationQuery query, CancellationToken ct) =>
        Filter(query with { Status = null }).GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Status, g => g.Count, ct);

    private IQueryable<ProductApplication> Filter(ApplicationQuery query)
    {
        var applications = db.Applications.AsNoTracking();
        if (query.Status is { } status) applications = applications.Where(a => a.Status == status);
        if (query.ProductType is { } type) applications = applications.Where(a => a.Product.Type == type);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            applications = applications.Where(a =>
                a.Reference.ToLower().Contains(term) || a.Customer.FullName.ToLower().Contains(term));
        }
        return applications;
    }

    public async Task<ApplicationDetailDto> GetAsync(Guid id, CancellationToken ct) =>
        ToDetail(await db.Applications.AsNoTracking().FindVisibleAsync(id, user, ct));

    public async Task<ApplicationDetailDto> ChangeStatusAsync(Guid id, ChangeStatusRequest request, CancellationToken ct)
    {
        var application = await db.Applications.FindVisibleAsync(id, user, ct);
        application.ChangeStatus(request.Status, user.Id, user.Name, request.Remarks, time.UtcNow());

        var (title, message) = Describe(application, request.Remarks);
        await notifications.InAppAndEmailAsync(application.Customer, NotificationTopic.Applications, title, message, LinkTo(application), ct);
        audit.Record(AuditActions.ApplicationStatusChanged,
            $"Moved {application.Reference} to {application.Status}" + (string.IsNullOrWhiteSpace(request.Remarks) ? "" : $": {request.Remarks.Trim()}")
                + await AiSuggestionAsync(application, ct),
            "Application", application.Id);
        await db.SaveChangesAsync(ct);
        return ToDetail(application);
    }

    public async Task<ApplicationDetailDto> WithdrawAsync(Guid id, WithdrawApplicationRequest request, CancellationToken ct)
    {
        var application = await db.Applications.FindVisibleAsync(id, user, ct);
        application.Withdraw(user.Id, user.Name, request.Reason, time.UtcNow());

        await notifications.InAppAndEmailAsync(application.Customer, NotificationTopic.Applications, "Application withdrawn",
            $"You withdrew your {application.Product.Name} application ({application.Reference}). You can apply again at any time.",
            LinkTo(application), ct);
        audit.Record(AuditActions.ApplicationWithdrawn,
            $"Withdrew {application.Reference}" + (string.IsNullOrWhiteSpace(request.Reason) ? "" : $": {request.Reason.Trim()}"),
            "Application", application.Id);
        await db.SaveChangesAsync(ct);
        return ToDetail(application);
    }

    /// <summary>For a final decision, what the latest AI assessment suggested, so the audit log shows whether the agent followed it.</summary>
    private async Task<string> AiSuggestionAsync(ProductApplication application, CancellationToken ct)
    {
        if (application.Status is not (ApplicationStatus.Approved or ApplicationStatus.Rejected)) return "";
        var suggested = await db.ApplicationAssessments.Where(a => a.ApplicationId == application.Id)
            .OrderByDescending(a => a.CreatedAt).Select(a => (AiRecommendation?)a.Recommendation).FirstOrDefaultAsync(ct);
        return suggested is { } recommendation ? $" (AI suggested: {ApplicationAssessmentService.Describe(recommendation)})" : "";
    }

    internal static string LinkTo(ProductApplication application) => $"/app/applications/{application.Id}";

    private static (string Title, string Message) Describe(ProductApplication a, string? remarks)
    {
        var name = $"{a.Product.Name} application ({a.Reference})";
        var note = string.IsNullOrWhiteSpace(remarks) ? "" : $" Remarks: {remarks.Trim()}";
        return a.Status switch
        {
            ApplicationStatus.UnderReview => ("Application under review", $"We are now reviewing your {name}.{note}"),
            ApplicationStatus.KycVerified => ("KYC verified", $"Your documents are verified for your {name}. A final decision comes next.{note}"),
            ApplicationStatus.Approved => ("Application approved", $"Congratulations! Your {name} has been approved.{note}"),
            ApplicationStatus.Rejected => ("Application not approved", $"We are unable to approve your {name}.{note}"),
            _ => ("Application updated", $"Your {name} is now {a.Status}.{note}")
        };
    }

    private static void ValidateAgainstProduct(CreateApplicationRequest request, Product product)
    {
        var errors = new Dictionary<string, string[]>();
        var isTermProduct = product.Type is ProductType.PersonalLoan or ProductType.FixedDeposit;

        if (isTermProduct && request.TenureMonths is null) errors["tenureMonths"] = ["Tenure is required for this product."];
        if (isTermProduct && request.RequestedAmount is null) errors["requestedAmount"] = ["Amount is required for this product."];
        if (request.RequestedAmount < product.MinAmount)
            errors["requestedAmount"] = [$"The minimum amount is {product.MinAmount:0.##}."];
        if (request.RequestedAmount > product.MaxAmount)
            errors["requestedAmount"] = [$"The maximum amount is {product.MaxAmount:0.##}."];

        if (errors.Count > 0) throw new InvalidInputException(errors);
    }

    private ApplicationDetailDto ToDetail(ProductApplication a)
    {
        var c = a.Customer;
        return new ApplicationDetailDto(
            a.Id, a.Reference, a.ProductId, a.Product.Name, a.Product.Type, a.Status,
            a.RequestedAmount, a.TenureMonths, a.AnnualIncome, a.EmploymentType, a.Purpose,
            a.CreatedAt, a.UpdatedAt, a.AcceptsDocuments, !user.IsStaff && a.CanWithdraw,
            [.. a.MissingDocuments],
            user.IsStaff ? a.AllowedTransitions : [],
            [.. a.Documents.OrderBy(d => d.Type).Select(KycDocumentDto.From)],
            [.. a.History.OrderBy(h => h.ChangedAt).ThenBy(h => h.Id).Select(h => new StatusChangeDto(
                h.FromStatus, h.ToStatus,
                // Customers see that staff acted, not which employee it was.
                user.IsStaff || h.ChangedByUserId == c.UserId ? h.ChangedByName : "BankAssist team",
                h.Remarks, h.ChangedAt))],
            user.IsStaff
                ? new ApplicantDto(c.Id, c.FullName, c.Email, c.Phone, c.DateOfBirth, c.AddressLine, c.City, c.State, c.PostalCode, c.PanMasked)
                : null);
    }
}
