using BankAssist.Application.Assistant;
using BankAssist.Application.Common;
using BankAssist.Application.Settings;
using BankAssist.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BankAssist.Infrastructure.Assistant;

/// <summary>
/// Sends each AI request to the provider an administrator chose in Settings. If that provider fails, for
/// example because its quota is used up, the sample engine answers instead, and the answer says so.
/// </summary>
internal sealed class AiRouter(AiSettingsService settings, IServiceProvider services, ILogger<AiRouter> logger)
    : IAiAssistantService, IAiHelpChat, IAiApplicationReviewer
{
    public Task<AiAnalysisResult> AnalyzeAsync(AiTicketContext context, CancellationToken ct) =>
        RouteAsync<IAiAssistantService, AiAnalysisResult>((ai, c) => ai.AnalyzeAsync(context, c), ct);

    public Task<HelpChatResult> AnswerAsync(HelpChatContext context, CancellationToken ct) =>
        RouteAsync<IAiHelpChat, HelpChatResult>((ai, c) => ai.AnswerAsync(context, c), ct);

    public Task<AssessmentResult> AssessAsync(AiApplicationContext context, CancellationToken ct) =>
        RouteAsync<IAiApplicationReviewer, AssessmentResult>((ai, c) => ai.AssessAsync(context, c), ct);

    private async Task<TResult> RouteAsync<TService, TResult>(Func<TService, CancellationToken, Task<TResult>> call, CancellationToken ct)
        where TService : notnull
    {
        var provider = await settings.CurrentAsync(ct);
        if (provider != AiProvider.Sample)
        {
            try
            {
                return await call(services.GetRequiredKeyedService<TService>(provider), ct);
            }
            catch (ExternalServiceException ex)
            {
                logger.LogWarning(ex, "{Provider} could not answer, so the sample engine answered instead", provider);
            }
        }
        return await call(services.GetRequiredKeyedService<TService>(AiProvider.Sample), ct);
    }
}
