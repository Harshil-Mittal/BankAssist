using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using BankAssist.Domain.Entities;
using BankAssist.Domain.Enums;

namespace BankAssist.Application.Assistant;

/// <summary>Turns model output into an <see cref="AiAnalysis"/>. Model output is untrusted, so every field is checked.</summary>
public static class AiResponseParser
{
    private const int MaxActions = 5;
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static bool TryParse(string? text, [NotNullWhen(true)] out AiAnalysis? analysis, out string error)
    {
        analysis = null;
        error = "";

        // Tolerate code fences or a sentence around the object.
        var start = text?.IndexOf('{') ?? -1;
        var end = text?.LastIndexOf('}') ?? -1;
        if (start < 0 || end <= start) { error = "No JSON object was found."; return false; }

        Payload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<Payload>(text![start..(end + 1)], Options);
        }
        catch (JsonException ex)
        {
            error = $"The JSON is invalid at {ex.Path ?? "$"}.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(payload?.Summary)) { error = "summary is missing."; return false; }
        if (string.IsNullOrWhiteSpace(payload.SuggestedReply)) { error = "suggestedReply is missing."; return false; }
        if (!TryParseName<Sentiment>(payload.Sentiment, out var sentiment))
        {
            error = "sentiment must be positive, neutral or negative.";
            return false;
        }
        if (payload.SentimentScore is not (>= -1 and <= 1)) { error = "sentimentScore must be between -1 and 1."; return false; }

        var actions = (payload.NextBestActions ?? [])
            .Where(a => !string.IsNullOrWhiteSpace(a?.Action) && !string.IsNullOrWhiteSpace(a.Reason))
            .Take(MaxActions)
            .Select(a => new NextBestAction
            {
                Action = Limit(a!.Action!, 200),
                Reason = Limit(a.Reason!, 500),
                Priority = TryParseName<TicketPriority>(a.Priority, out var priority) ? priority : TicketPriority.Medium
            })
            .ToList();
        if (actions.Count == 0) { error = "nextBestActions needs at least one item."; return false; }

        analysis = new AiAnalysis(
            Limit(payload.Summary, 2000), sentiment, Math.Round(payload.SentimentScore.Value, 2),
            Limit(payload.SuggestedReply, 4000), actions);
        return true;
    }

    // Enum.TryParse alone would also accept numbers such as "7".
    private static bool TryParseName<T>(string? value, out T result) where T : struct, Enum
    {
        result = default;
        return value is not null && !value.Any(char.IsDigit) && Enum.TryParse(value.Trim(), ignoreCase: true, out result)
            && Enum.IsDefined(result);
    }

    private static string Limit(string value, int max)
    {
        value = value.Trim();
        return value.Length <= max ? value : value[..max];
    }

    private sealed record Payload(
        string? Summary, string? Sentiment, double? SentimentScore, string? SuggestedReply, List<ActionPayload?>? NextBestActions);

    private sealed record ActionPayload(string? Action, string? Reason, string? Priority);
}
