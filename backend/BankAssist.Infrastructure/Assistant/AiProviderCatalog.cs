using System.Diagnostics;
using BankAssist.Application.Assistant;
using BankAssist.Application.Common;
using BankAssist.Application.Settings;
using BankAssist.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BankAssist.Infrastructure.Assistant;

internal sealed class AiProviderCatalog(IOptions<AiOptions> options, IServiceProvider services) : IAiProviderCatalog
{
    private readonly AiOptions settings = options.Value;

    public AiProvider Default => Parse(settings.Provider)
        ?? throw new InvalidOperationException($"{AiOptions.Section}:Provider has the unknown value '{settings.Provider}'.");

    /// <summary>Fake is the provider's earlier name, kept so existing configuration still works.</summary>
    public static AiProvider? Parse(string? value) =>
        string.Equals(value, "Fake", StringComparison.OrdinalIgnoreCase) ? AiProvider.Sample
        : Enum.TryParse<AiProvider>(value, ignoreCase: true, out var provider) && Enum.IsDefined(provider) ? provider
        : null;

    public IReadOnlyList<AiProviderInfo> Describe() =>
    [
        new(AiProvider.Groq, !string.IsNullOrWhiteSpace(settings.Groq.ApiKey), settings.Groq.Model),
        // Bedrock signs in with the server's AWS role, so it counts as set up. A test shows whether the quota allows calls.
        new(AiProvider.Bedrock, true, string.IsNullOrEmpty(settings.Region) ? settings.ModelId : $"{settings.ModelId} in {settings.Region}"),
        new(AiProvider.Sample, true, "Built-in rules, no AI model")
    ];

    public async Task<AiTestResult> TestAsync(AiProvider provider, CancellationToken ct)
    {
        var context = new HelpChatContext([], [], [], [new ChatTurn(true, "Hello, what can you help me with?")]);
        var clock = Stopwatch.StartNew();
        try
        {
            var result = await services.GetRequiredKeyedService<IAiHelpChat>(provider).AnswerAsync(context, ct);
            return new AiTestResult(provider, true, result.Answer.Reply, result.ModelId, (int)clock.ElapsedMilliseconds);
        }
        catch (ExternalServiceException ex)
        {
            // The inner error carries the provider's own explanation, such as a quota or key problem.
            var reason = ex.InnerException?.Message is { Length: > 0 } inner ? $"{ex.Message} {inner}" : ex.Message;
            return new AiTestResult(provider, false, reason, null, (int)clock.ElapsedMilliseconds);
        }
    }
}
