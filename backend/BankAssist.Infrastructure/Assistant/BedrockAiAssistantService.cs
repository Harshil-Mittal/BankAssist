using Amazon.BedrockRuntime;
using Amazon.BedrockRuntime.Model;
using Amazon.Runtime;
using BankAssist.Application.Assistant;
using BankAssist.Application.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BankAssist.Infrastructure.Assistant;

internal sealed class BedrockAiAssistantService(
    IAmazonBedrockRuntime bedrock, IOptions<AiOptions> options, ILogger<BedrockAiAssistantService> logger) : IAiAssistantService
{
    private const int MaxAttempts = 2;
    private const string Unavailable = "The AI assistant is unavailable right now. You can still reply to the ticket yourself.";

    public async Task<AiAnalysisResult> AnalyzeAsync(AiTicketContext context, CancellationToken ct)
    {
        var request = BuildRequest(context);
        int inputTokens = 0, outputTokens = 0;

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var response = await SendAsync(request, ct);
            inputTokens += response.Usage?.InputTokens ?? 0;
            outputTokens += response.Usage?.OutputTokens ?? 0;

            // The message may hold reasoning blocks as well. Only text blocks carry the answer.
            var text = string.Concat(response.Output?.Message?.Content?.Select(block => block.Text) ?? []);
            logger.LogInformation("Bedrock {ModelId} attempt {Attempt}: {InputTokens} input, {OutputTokens} output tokens, stop reason {StopReason}",
                request.ModelId, attempt, response.Usage?.InputTokens, response.Usage?.OutputTokens, response.StopReason);

            string error;
            if (response.StopReason != StopReason.End_turn) error = $"it stopped early ({response.StopReason}).";
            else if (AiResponseParser.TryParse(text, out var analysis, out error))
                return new AiAnalysisResult(analysis, request.ModelId, inputTokens, outputTokens);

            // The text itself is not logged, because it is derived from a customer's ticket.
            logger.LogWarning("Bedrock answer {Attempt} was not usable: {Error}", attempt, error);

            // The answer goes back as plain text, and only if there is any, because Bedrock rejects blank text blocks.
            if (!string.IsNullOrWhiteSpace(text))
            {
                request.Messages.Add(new Message { Role = ConversationRole.Assistant, Content = [new ContentBlock { Text = text }] });
                request.Messages.Add(new Message { Role = ConversationRole.User, Content = [new ContentBlock { Text = AnalysisPrompt.Retry(error) }] });
            }
        }
        throw new ExternalServiceException("The AI assistant did not return a usable answer. Please try again.");
    }

    private ConverseRequest BuildRequest(AiTicketContext context)
    {
        var settings = options.Value;
        var request = new ConverseRequest
        {
            ModelId = settings.ModelId,
            System = [new SystemContentBlock { Text = AnalysisPrompt.System }],
            Messages = [new Message { Role = ConversationRole.User, Content = [new ContentBlock { Text = AnalysisPrompt.User(context) }] }],
            InferenceConfig = new InferenceConfiguration { MaxTokens = settings.MaxTokens },
            OutputConfig = new OutputConfig
            {
                TextFormat = new OutputFormat
                {
                    Type = OutputFormatType.Json_schema,
                    Structure = new OutputFormatStructure
                    {
                        JsonSchema = new JsonSchemaDefinition { Name = "ticket_analysis", Schema = AnalysisPrompt.OutputSchema }
                    }
                }
            }
        };
        if (settings.Temperature is { } temperature) request.InferenceConfig.Temperature = temperature;
        if (!string.IsNullOrEmpty(settings.Effort)) request.OutputConfig.Effort = settings.Effort;
        return request;
    }

    private async Task<ConverseResponse> SendAsync(ConverseRequest request, CancellationToken ct)
    {
        try
        {
            return await bedrock.ConverseAsync(request, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested &&
            ex is AmazonServiceException or AmazonClientException or HttpRequestException or OperationCanceledException)
        {
            logger.LogError(ex, "Bedrock call failed");
            throw new ExternalServiceException(Unavailable, ex);
        }
    }
}
