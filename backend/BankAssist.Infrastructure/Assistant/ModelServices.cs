using BankAssist.Application.Assistant;

namespace BankAssist.Infrastructure.Assistant;

// The three AI features, answered by a language model. Which model depends on the client they are given.

internal sealed class ModelTicketAssistant(IModelClient model) : IAiAssistantService
{
    public async Task<AiAnalysisResult> AnalyzeAsync(AiTicketContext context, CancellationToken ct)
    {
        var answer = await model.AskAsync<AiAnalysis>(AnalysisPrompt.System, AnalysisPrompt.User(context),
            "ticket_analysis", AnalysisPrompt.OutputSchema, AiResponseParser.TryParse,
            "The AI assistant is unavailable right now. You can still reply to the ticket yourself.", ct);
        return new AiAnalysisResult(answer.Value, answer.ModelId, answer.InputTokens, answer.OutputTokens);
    }
}

internal sealed class ModelHelpChat(IModelClient model) : IAiHelpChat
{
    public async Task<HelpChatResult> AnswerAsync(HelpChatContext context, CancellationToken ct)
    {
        var answer = await model.AskAsync<HelpAnswer>(HelpChatPrompt.System, HelpChatPrompt.User(context),
            "help_answer", HelpChatPrompt.OutputSchema, HelpAnswerParser.TryParse,
            "The assistant is unavailable right now. You can still open a support request and our team will help.", ct);
        return new HelpChatResult(answer.Value, answer.ModelId, answer.InputTokens, answer.OutputTokens);
    }
}

internal sealed class ModelApplicationReviewer(IModelClient model) : IAiApplicationReviewer
{
    public async Task<AssessmentResult> AssessAsync(AiApplicationContext context, CancellationToken ct)
    {
        var answer = await model.AskAsync<AiAssessment>(AssessmentPrompt.System, AssessmentPrompt.User(context),
            "application_assessment", AssessmentPrompt.OutputSchema, AssessmentParser.TryParse,
            "The AI assessment is unavailable right now. You can still review the application yourself.", ct);
        return new AssessmentResult(answer.Value, answer.ModelId, answer.InputTokens, answer.OutputTokens);
    }
}
