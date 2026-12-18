namespace BankAssist.Infrastructure.Assistant;

public sealed class AiOptions
{
    public const string Section = "Ai";
    /// <summary>"Fake" or "Bedrock".</summary>
    public string Provider { get; init; } = "Fake";
    /// <summary>A Bedrock inference profile id.</summary>
    public string ModelId { get; init; } = "global.anthropic.claude-opus-5-5";
    /// <summary>The Bedrock region, if it differs from the region of the other services.</summary>
    public string? Region { get; init; }
    /// <summary>Covers the model's reasoning as well as the answer, so it must not be tight.</summary>
    public int MaxTokens { get; init; } = 8000;
    /// <summary>low, medium or high. Empty leaves it out, for older models without an effort setting.</summary>
    public string? Effort { get; init; } = "low";
    /// <summary>Current Claude models reject this setting. Set a low value only with an older model that accepts it.</summary>
    public float? Temperature { get; init; }
}
