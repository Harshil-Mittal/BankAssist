namespace BankAssist.Infrastructure.Assistant;

public sealed class AiOptions
{
    public const string Section = "Ai";
    /// <summary>
    /// The provider used until an administrator picks one in Settings: Sample (or Fake), Groq or Bedrock.
    /// The administrator's choice is kept in the database and wins over this.
    /// </summary>
    public string Provider { get; init; } = "Fake";
    /// <summary>A Bedrock inference profile id. The other settings here, apart from Groq, are for Bedrock too.</summary>
    public string ModelId { get; init; } = "global.anthropic.claude-opus-5-5";
    /// <summary>The Bedrock region, if it differs from the region of the other services.</summary>
    public string? Region { get; init; }
    /// <summary>Covers the model's reasoning as well as the answer, so it must not be tight.</summary>
    public int MaxTokens { get; init; } = 8000;
    /// <summary>low, medium or high. Empty leaves it out, for older models without an effort setting.</summary>
    public string? Effort { get; init; } = "low";
    /// <summary>Current Claude models reject this setting. Set a low value only with an older model that accepts it.</summary>
    public float? Temperature { get; init; }
    public GroqOptions Groq { get; init; } = new();
}

public sealed class GroqOptions
{
    /// <summary>Kept out of source control: user-secrets locally, the Ai__Groq__ApiKey variable on the server.</summary>
    public string? ApiKey { get; init; }
    public string Model { get; init; } = "openai/gpt-oss-120b";
    public string BaseUrl { get; init; } = "https://api.groq.com/openai/v1/";
    /// <summary>Covers the model's reasoning as well as the answer.</summary>
    public int MaxTokens { get; init; } = 4000;
    /// <summary>low, medium or high, for reasoning models such as gpt-oss. Empty leaves it out.</summary>
    public string? ReasoningEffort { get; init; } = "low";
    public float Temperature { get; init; } = 0.2f;
}
