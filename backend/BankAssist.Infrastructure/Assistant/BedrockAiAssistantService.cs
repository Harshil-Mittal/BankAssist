using Amazon.BedrockRuntime;
using BankAssist.Application.Assistant;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BankAssist.Infrastructure.Assistant;

internal sealed class BedrockAiAssistantService(
    IAmazonBedrockRuntime bedrock, IOptions<AiOptions> options, ILogger<BedrockAiAssistantService> logger) : IAiAssistantService
{
    private readonly BedrockConverse converse = new(bedrock, options.Value, logger);

    public async Task<AiAnalysisResult> AnalyzeAsync(AiTicketContext context, CancellationToken ct)
    {
        var answer = await converse.AskAsync<AiAnalysis>(AnalysisPrompt.System, AnalysisPrompt.User(context),
            "ticket_analysis", AnalysisPrompt.OutputSchema, AiResponseParser.TryParse,
            "The AI assistant is unavailable right now. You can still reply to the ticket yourself.", ct);
        return new AiAnalysisResult(answer.Value, answer.ModelId, answer.InputTokens, answer.OutputTokens);
    }
}

internal sealed class BedrockHelpChat(
    IAmazonBedrockRuntime bedrock, IOptions<AiOptions> options, ILogger<BedrockHelpChat> logger) : IAiHelpChat
{
    private readonly BedrockConverse converse = new(bedrock, options.Value, logger);

    public async Task<HelpChatResult> AnswerAsync(HelpChatContext context, CancellationToken ct)
    {
        var answer = await converse.AskAsync<HelpAnswer>(HelpChatPrompt.System, HelpChatPrompt.User(context),
            "help_answer", HelpChatPrompt.OutputSchema, HelpAnswerParser.TryParse,
            "The assistant is unavailable right now. You can still open a support request and our team will help.", ct);
        return new HelpChatResult(answer.Value, answer.ModelId, answer.InputTokens, answer.OutputTokens);
    }
}

internal sealed class BedrockApplicationReviewer(
    IAmazonBedrockRuntime bedrock, IOptions<AiOptions> options, ILogger<BedrockApplicationReviewer> logger) : IAiApplicationReviewer
{
    private readonly BedrockConverse converse = new(bedrock, options.Value, logger);

    public async Task<AssessmentResult> AssessAsync(AiApplicationContext context, CancellationToken ct)
    {
        var answer = await converse.AskAsync<AiAssessment>(AssessmentPrompt.System, AssessmentPrompt.User(context),
            "application_assessment", AssessmentPrompt.OutputSchema, AssessmentParser.TryParse,
            "The AI assessment is unavailable right now. You can still review the application yourself.", ct);
        return new AssessmentResult(answer.Value, answer.ModelId, answer.InputTokens, answer.OutputTokens);
    }
}
