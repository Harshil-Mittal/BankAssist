using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace BankAssist.Application.Assistant;

/// <summary>Helpers for reading model output. Model output is untrusted, so callers check every field.</summary>
internal static class AiJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>Reads the JSON object in the text, tolerating code fences or a sentence around it.</summary>
    public static bool TryRead<T>(string? text, [NotNullWhen(true)] out T? payload, out string error) where T : class
    {
        payload = null;
        error = "";
        var start = text?.IndexOf('{') ?? -1;
        var end = text?.LastIndexOf('}') ?? -1;
        if (start < 0 || end <= start) { error = "No JSON object was found."; return false; }
        try
        {
            payload = JsonSerializer.Deserialize<T>(text![start..(end + 1)], Options);
        }
        catch (JsonException ex)
        {
            error = $"The JSON is invalid at {ex.Path ?? "$"}.";
            return false;
        }
        if (payload is null) { error = "The JSON object is empty."; return false; }
        return true;
    }

    // Enum.TryParse alone would also accept numbers such as "7".
    public static bool TryParseName<T>(string? value, out T result) where T : struct, Enum
    {
        result = default;
        var name = value?.Trim().Replace("_", "").Replace(" ", "");
        return name is not null && !name.Any(char.IsDigit) && Enum.TryParse(name, ignoreCase: true, out result) && Enum.IsDefined(result);
    }

    public static string Limit(string value, int max)
    {
        value = value.Trim();
        return value.Length <= max ? value : value[..max];
    }
}
