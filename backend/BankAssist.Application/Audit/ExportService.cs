using System.Globalization;
using System.Text;
using BankAssist.Application.Abstractions;
using BankAssist.Application.Common;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace BankAssist.Application.Audit;

public sealed record ExportQuery
{
    public DateTime? From { get; init; }
    /// <summary>Exclusive.</summary>
    public DateTime? To { get; init; }
}

public sealed class ExportQueryValidator : AbstractValidator<ExportQuery>
{
    public ExportQueryValidator() =>
        RuleFor(x => x.To).GreaterThan(x => x.From).When(x => x.From is not null && x.To is not null);
}

public sealed record CsvFile(string FileName, byte[] Content);

/// <summary>CSV downloads for admins. Each download is itself recorded in the audit log.</summary>
public sealed class ExportService(IAppDbContext db, AuditQueries auditQueries, AuditLog audit, TimeProvider time)
{
    public const int MaxRows = 50_000;

    public async Task<CsvFile> ApplicationsAsync(ExportQuery query, CancellationToken ct)
    {
        var applications = db.Applications.AsNoTracking();
        if (query.From is { } from) applications = applications.Where(a => a.CreatedAt >= from.AsUtc());
        if (query.To is { } to) applications = applications.Where(a => a.CreatedAt < to.AsUtc());

        var rows = await applications.OrderBy(a => a.CreatedAt).Take(MaxRows)
            .Select(a => new object?[]
            {
                a.Reference, a.Customer.FullName, a.Customer.Email, a.Product.Name, a.Product.Type, a.Status,
                a.RequestedAmount, a.TenureMonths, a.AnnualIncome, a.EmploymentType, a.CreatedAt, a.UpdatedAt
            }).ToListAsync(ct);

        return await SaveAsync("applications", query, rows,
            ["Reference", "Customer", "Email", "Product", "Product type", "Status", "Amount (INR)", "Tenure (months)",
             "Annual income (INR)", "Employment", "Submitted (UTC)", "Updated (UTC)"], ct);
    }

    public async Task<CsvFile> TicketsAsync(ExportQuery query, CancellationToken ct)
    {
        var tickets = db.Tickets.AsNoTracking();
        if (query.From is { } from) tickets = tickets.Where(t => t.CreatedAt >= from.AsUtc());
        if (query.To is { } to) tickets = tickets.Where(t => t.CreatedAt < to.AsUtc());

        var rows = await tickets.OrderBy(t => t.CreatedAt).Take(MaxRows)
            .Select(t => new object?[]
            {
                t.Reference, t.Subject, t.Customer.FullName, t.Status, t.Priority, t.AssignedAgentName,
                t.Application != null ? t.Application.Reference : null, t.Messages.Count(), t.CreatedAt, t.UpdatedAt
            }).ToListAsync(ct);

        return await SaveAsync("tickets", query, rows,
            ["Reference", "Subject", "Customer", "Status", "Priority", "Agent", "Application", "Messages",
             "Opened (UTC)", "Updated (UTC)"], ct);
    }

    public async Task<CsvFile> AuditLogAsync(AuditQuery query, CancellationToken ct)
    {
        var rows = await auditQueries.Filter(query).OrderBy(a => a.At).Take(MaxRows)
            .Select(a => new object?[] { a.At, a.ActorName, a.Action, a.EntityType, a.EntityId, a.Summary, a.IpAddress })
            .ToListAsync(ct);

        return await SaveAsync("audit-log", new ExportQuery { From = query.From, To = query.To }, rows,
            ["Time (UTC)", "User", "Action", "Record type", "Record id", "Details", "IP address"], ct);
    }

    private async Task<CsvFile> SaveAsync(string name, ExportQuery query, IReadOnlyList<object?[]> rows, string[] header, CancellationToken ct)
    {
        var range = (query.From, query.To) switch
        {
            (null, null) => "all dates",
            ({ } f, null) => $"from {f:yyyy-MM-dd}",
            (null, { } t) => $"before {t:yyyy-MM-dd}",
            ({ } f, { } t) => $"{f:yyyy-MM-dd} to {t:yyyy-MM-dd}"
        };
        audit.Record(AuditActions.DataExported, $"Downloaded {rows.Count} {name.Replace('-', ' ')} rows ({range})");
        await db.SaveChangesAsync(ct);
        return new CsvFile($"bankassist-{name}-{time.UtcNow():yyyyMMdd-HHmm}.csv", Csv.Write(header, rows));
    }
}

public static class Csv
{
    /// <summary>UTF-8 with a byte order mark, so that Excel shows non-English names correctly.</summary>
    public static byte[] Write(IEnumerable<string> header, IEnumerable<object?[]> rows)
    {
        var text = new StringBuilder();
        text.AppendJoin(',', header.Select(Cell)).Append("\r\n");
        foreach (var row in rows) text.AppendJoin(',', row.Select(Format).Select(Cell)).Append("\r\n");
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text.ToString())];
    }

    private static string Format(object? value) => value switch
    {
        null => "",
        DateTime d => d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? ""
    };

    /// <summary>
    /// Quotes a cell when needed. A cell that a spreadsheet would read as a formula gets a leading
    /// apostrophe, so text that a customer typed cannot run as a formula when an admin opens the file.
    /// </summary>
    public static string Cell(string value)
    {
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0]) && !double.TryParse(value, CultureInfo.InvariantCulture, out _))
            value = "'" + value;
        return value.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }
}
