using BankAssist.Application.Abstractions;
using BankAssist.Application.Common;
using BankAssist.Domain.Enums;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace BankAssist.Application.Analytics;

public sealed record AnalyticsQuery
{
    /// <summary>How many days back the period goes, today included.</summary>
    public int Days { get; init; } = 30;
}

public sealed class AnalyticsQueryValidator : AbstractValidator<AnalyticsQuery>
{
    public AnalyticsQueryValidator() => RuleFor(x => x.Days).Must(d => d is 7 or 30 or 90).WithMessage("Choose 7, 30 or 90 days.");
}

/// <param name="ApprovalRate">Share of the period's decisions that were approvals, from 0 to 1. Null without decisions.</param>
public sealed record AnalyticsKpis(
    int ApplicationsReceived, int Decisions, double? ApprovalRate, double? AverageDecisionDays, int PendingApplications,
    int TicketsOpened, int OpenTickets, double? AverageFirstResponseHours, int NewCustomers,
    double? AverageRating, int Ratings);

public sealed record DayCount(DateOnly Date, int Received, int Decided);
public sealed record StatusCount(string Status, int Count);
public sealed record ProductBreakdown(string Product, int Received, int Approved, int Rejected, int Withdrawn);
public sealed record SentimentBreakdown(int Positive, int Neutral, int Negative);

public sealed record AnalyticsDto(
    int Days, DateTime From, DateTime GeneratedAt, AnalyticsKpis Kpis,
    IReadOnlyList<DayCount> ApplicationsByDay,
    IReadOnlyList<StatusCount> ApplicationPipeline,
    IReadOnlyList<ProductBreakdown> ApplicationsByProduct,
    IReadOnlyList<StatusCount> TicketsByStatus,
    IReadOnlyList<StatusCount> OpenTicketsByPriority,
    SentimentBreakdown Sentiment);

/// <summary>Figures for the staff dashboard. "Now" figures cover everything; the rest cover the chosen period.</summary>
public sealed class AnalyticsService(IAppDbContext db, TimeProvider time)
{
    private static readonly ApplicationStatus[] Decided = [ApplicationStatus.Approved, ApplicationStatus.Rejected];

    public async Task<AnalyticsDto> GetAsync(AnalyticsQuery query, CancellationToken ct)
    {
        var now = time.UtcNow();
        var firstDay = DateOnly.FromDateTime(now).AddDays(1 - query.Days);
        var from = firstDay.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        var applications = db.Applications.AsNoTracking();
        var tickets = db.Tickets.AsNoTracking();

        var received = await applications.Where(a => a.CreatedAt >= from)
            .Select(a => new { a.CreatedAt, a.Status, Product = a.Product.Name }).ToListAsync(ct);

        // The decision is the last change into Approved or Rejected; an application is decided once.
        var decisions = await applications
            .SelectMany(a => a.History.Where(h => Decided.Contains(h.ToStatus) && h.ChangedAt >= from)
                .Select(h => new { h.ToStatus, h.ChangedAt, Submitted = a.CreatedAt, Product = a.Product.Name }))
            .ToListAsync(ct);

        var pipeline = await applications.GroupBy(a => a.Status)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);

        var ticketRows = await tickets.Where(t => t.CreatedAt >= from)
            .Select(t => new
            {
                t.CreatedAt,
                FirstReply = t.Messages.Where(m => m.IsFromAgent).Min(m => (DateTime?)m.CreatedAt)
            }).ToListAsync(ct);

        var ticketStatus = await tickets.GroupBy(t => t.Status)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var openPriority = await tickets.Where(t => t.Status != TicketStatus.Resolved).GroupBy(t => t.Priority)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);

        // Only the latest analysis of each ticket counts, so that analysing one ticket twice does not count twice.
        var insights = await db.AiInsights.AsNoTracking().Where(i => i.CreatedAt >= from)
            .Select(i => new { i.TicketId, i.CreatedAt, i.Sentiment }).ToListAsync(ct);
        var latest = insights.GroupBy(i => i.TicketId).Select(g => g.MaxBy(i => i.CreatedAt)!.Sentiment).ToList();

        var ratings = await tickets.Where(t => t.RatedAt >= from && t.Rating != null)
            .Select(t => t.Rating!.Value).ToListAsync(ct);

        var newCustomers = await db.Customers.CountAsync(c => c.CreatedAt >= from, ct);

        var approvals = decisions.Count(d => d.ToStatus == ApplicationStatus.Approved);
        var responseHours = ticketRows.Where(t => t.FirstReply is not null)
            .Select(t => (t.FirstReply!.Value - t.CreatedAt).TotalHours).ToList();

        var kpis = new AnalyticsKpis(
            ApplicationsReceived: received.Count,
            Decisions: decisions.Count,
            ApprovalRate: decisions.Count == 0 ? null : (double)approvals / decisions.Count,
            AverageDecisionDays: decisions.Count == 0 ? null : Math.Round(decisions.Average(d => (d.ChangedAt - d.Submitted).TotalDays), 4),
            PendingApplications: pipeline.Where(p => !Decided.Contains(p.Key) && p.Key != ApplicationStatus.Withdrawn).Sum(p => p.Count),
            TicketsOpened: ticketRows.Count,
            OpenTickets: ticketStatus.Where(s => s.Key != TicketStatus.Resolved).Sum(s => s.Count),
            AverageFirstResponseHours: responseHours.Count == 0 ? null : Math.Round(responseHours.Average(), 3),
            NewCustomers: newCustomers,
            AverageRating: ratings.Count == 0 ? null : Math.Round(ratings.Average(), 1),
            Ratings: ratings.Count);

        var byDay = Enumerable.Range(0, query.Days).Select(firstDay.AddDays).Select(day => new DayCount(day,
            received.Count(a => DateOnly.FromDateTime(a.CreatedAt) == day),
            decisions.Count(d => DateOnly.FromDateTime(d.ChangedAt) == day))).ToList();

        var byProduct = received.Select(a => a.Product).Concat(decisions.Select(d => d.Product)).Distinct()
            .Select(product => new ProductBreakdown(product,
                received.Count(a => a.Product == product),
                decisions.Count(d => d.Product == product && d.ToStatus == ApplicationStatus.Approved),
                decisions.Count(d => d.Product == product && d.ToStatus == ApplicationStatus.Rejected),
                received.Count(a => a.Product == product && a.Status == ApplicationStatus.Withdrawn)))
            .OrderByDescending(p => p.Received).ThenBy(p => p.Product).ToList();

        return new AnalyticsDto(query.Days, from, now, kpis, byDay,
            [.. Enum.GetValues<ApplicationStatus>().Select(s => new StatusCount(s.ToString(), pipeline.FirstOrDefault(p => p.Key == s)?.Count ?? 0))],
            byProduct,
            [.. Enum.GetValues<TicketStatus>().Select(s => new StatusCount(s.ToString(), ticketStatus.FirstOrDefault(p => p.Key == s)?.Count ?? 0))],
            [.. Enum.GetValues<TicketPriority>().Reverse().Select(p => new StatusCount(p.ToString(), openPriority.FirstOrDefault(o => o.Key == p)?.Count ?? 0))],
            new SentimentBreakdown(latest.Count(s => s == Sentiment.Positive), latest.Count(s => s == Sentiment.Neutral), latest.Count(s => s == Sentiment.Negative)));
    }
}
