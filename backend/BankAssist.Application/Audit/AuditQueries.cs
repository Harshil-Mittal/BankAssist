using BankAssist.Application.Abstractions;
using BankAssist.Application.Common;
using BankAssist.Domain.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace BankAssist.Application.Audit;

public sealed record AuditEntryDto(
    Guid Id, DateTime At, Guid? ActorId, string ActorName, string Action, string? EntityType, Guid? EntityId,
    string Summary, string? IpAddress);

public sealed record AuditQuery : PageQuery
{
    public string? Search { get; init; }
    public string? Action { get; init; }
    public DateTime? From { get; init; }
    /// <summary>Exclusive.</summary>
    public DateTime? To { get; init; }
}

public sealed class AuditQueryValidator : PageQueryValidator<AuditQuery>
{
    public AuditQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Action).Must(a => AuditActions.All.Contains(a)).When(x => !string.IsNullOrEmpty(x.Action))
            .WithMessage("Unknown action.");
        RuleFor(x => x.To).GreaterThan(x => x.From).When(x => x.From is not null && x.To is not null);
    }
}

public sealed class AuditQueries(IAppDbContext db)
{
    public Task<PagedResult<AuditEntryDto>> ListAsync(AuditQuery query, CancellationToken ct) =>
        Filter(query).OrderByDescending(a => a.At).ThenByDescending(a => a.Id)
            .Select(a => new AuditEntryDto(a.Id, a.At, a.ActorId, a.ActorName, a.Action, a.EntityType, a.EntityId, a.Summary, a.IpAddress))
            .ToPagedResultAsync(query, ct);

    internal IQueryable<AuditEntry> Filter(AuditQuery query)
    {
        var entries = db.AuditEntries.AsNoTracking();
        if (!string.IsNullOrEmpty(query.Action)) entries = entries.Where(a => a.Action == query.Action);
        if (query.From is { } from) entries = entries.Where(a => a.At >= from.AsUtc());
        if (query.To is { } to) entries = entries.Where(a => a.At < to.AsUtc());
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            entries = entries.Where(a => a.ActorName.ToLower().Contains(term) || a.Summary.ToLower().Contains(term));
        }
        return entries;
    }
}
