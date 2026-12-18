using BankAssist.Application.Assistant;
using BankAssist.Application.Common;
using BankAssist.Domain.Enums;
using FluentValidation;

namespace BankAssist.Application.Tickets;

public sealed record CreateTicketRequest(string Subject, string Description, Guid? ApplicationId);
public sealed record ReplyRequest(string Body);
public sealed record UpdateTicketRequest(TicketStatus Status, TicketPriority Priority);
public sealed record RateTicketRequest(int Rating, string? Comment);

public sealed record TicketQuery : PageQuery
{
    public TicketStatus? Status { get; init; }
    public TicketPriority? Priority { get; init; }
    /// <summary>Only tickets assigned to the caller.</summary>
    public bool AssignedToMe { get; init; }
    public string? Search { get; init; }
}

public sealed record TicketListItemDto(
    Guid Id, string Reference, string Subject, string CustomerName, TicketStatus Status, TicketPriority Priority,
    string? AssignedAgentName, DateTime CreatedAt, DateTime UpdatedAt);

public sealed record TicketMessageDto(Guid Id, string AuthorName, bool IsFromAgent, string Body, DateTime CreatedAt);

/// <param name="LatestInsight">Staff only. Always null for customers.</param>
public sealed record TicketDetailDto(
    Guid Id, string Reference, string Subject, string Description, string CustomerName,
    TicketStatus Status, TicketPriority Priority, string? AssignedAgentName,
    Guid? ApplicationId, string? ApplicationReference, DateTime CreatedAt, DateTime UpdatedAt,
    IReadOnlyList<TicketMessageDto> Messages, AiInsightDto? LatestInsight, int? Rating, string? RatingComment);

public sealed class CreateTicketRequestValidator : AbstractValidator<CreateTicketRequest>
{
    public CreateTicketRequestValidator()
    {
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(4000);
    }
}

public sealed class ReplyRequestValidator : AbstractValidator<ReplyRequest>
{
    public ReplyRequestValidator() => RuleFor(x => x.Body).NotEmpty().MaximumLength(4000);
}

public sealed class UpdateTicketRequestValidator : AbstractValidator<UpdateTicketRequest>
{
    public UpdateTicketRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Priority).IsInEnum();
    }
}

public sealed class RateTicketRequestValidator : AbstractValidator<RateTicketRequest>
{
    public RateTicketRequestValidator()
    {
        RuleFor(x => x.Rating).InclusiveBetween(1, 5);
        RuleFor(x => x.Comment).MaximumLength(1000);
    }
}

public sealed class TicketQueryValidator : PageQueryValidator<TicketQuery>
{
    public TicketQueryValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.Search).MaximumLength(100);
    }
}
