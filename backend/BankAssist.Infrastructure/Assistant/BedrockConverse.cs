using System.Diagnostics.CodeAnalysis;
using Amazon.BedrockRuntime;
using Amazon.BedrockRuntime.Model;
using Amazon.Runtime;
using BankAssist.Application.Common;
using Microsoft.Extensions.Logging;

namespace BankAssist.Infrastructure.Assistant;

internal delegate bool AnswerParser<T>(string? text, [NotNullWhen(true)] out T? value, out string error) where T : class;

internal sealed record ConverseAnswer<T>(T Value, string ModelId, int InputTokens, int OutputTokens);

/// <summary>A language model that answers one structured request. Bedrock and Groq each have one.</summary>
internal interface IModelClient
{
    Task<ConverseAnswer<T>> AskAsync<T>(
        string system, string user, string schemaName, string schema, AnswerParser<T> parse, string unavailable, CancellationToken ct)
        where T : class;
}

/// <summary>
/// One structured request to Bedrock: the answer must match a JSON schema and pass a parser. An unusable
/// answer is sent back once with the reason, so the model can correct it.
/// </summary>
internal sealed class BedrockConverse(IAmazonBedrockRuntime bedrock, AiOptions settings, ILogger logger) : IModelClient
{
    public async Task<ConverseAnswer<T>> AskAsync<T>(
        string system, string user, string schemaName, string schema, AnswerParser<T> parse, string unavailable, CancellationToken ct)
        where T : class
    {
        var request = BuildRequest(system, user, schemaName, schema);
        int inputTokens = 0, outputTokens = 0;

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var response = await SendAsync(request, unavailable, ct);
            inputTokens += response.Usage?.InputTokens ?? 0;
            outputTokens += response.Usage?.OutputTokens ?? 0;

            // The message may hold reasoning blocks as well. Only text blocks carry the answer.
            var text = string.Concat(response.Output?.Message?.Content?.Select(block => block.Text) ?? []);
            logger.LogInformation("Bedrock {ModelId} {Schema} attempt {Attempt}: {InputTokens} input, {OutputTokens} output tokens, stop reason {StopReason}",
                request.ModelId, schemaName, attempt, response.Usage?.InputTokens, response.Usage?.OutputTokens, response.StopReason);

            string error;
            if (response.StopReason != StopReason.End_turn) error = $"it stopped early ({response.StopReason}).";
            else if (parse(text, out var value, out error))
                return new ConverseAnswer<T>(value, request.ModelId, inputTokens, outputTokens);

            // The text itself is not logged, because it is derived from customer data.
            logger.LogWarning("Bedrock answer {Attempt} was not usable: {Error}", attempt, error);

            // The answer goes back as plain text, and only if there is any, because Bedrock rejects blank text blocks.
            if (!string.IsNullOrWhiteSpace(text))
            {
                request.Messages.Add(new Message { Role = ConversationRole.Assistant, Content = [new ContentBlock { Text = text }] });
                request.Messages.Add(new Message { Role = ConversationRole.User, Content = [new ContentBlock { Text = Retry(error) }] });
            }
        }
        throw new ExternalServiceException("The AI assistant did not return a usable answer. Please try again.");
    }

    internal const int MaxAttempts = 2;

    public static string Retry(string error) =>
        $"That answer could not be used: {error} Send the complete JSON object again, and nothing else.";

    private ConverseRequest BuildRequest(string system, string user, string schemaName, string schema)
    {
        var request = new ConverseRequest
        {
            ModelId = settings.ModelId,
            System = [new SystemContentBlock { Text = system }],
            Messages = [new Message { Role = ConversationRole.User, Content = [new ContentBlock { Text = user }] }],
            InferenceConfig = new InferenceConfiguration { MaxTokens = settings.MaxTokens },
            OutputConfig = new OutputConfig
            {
                TextFormat = new OutputFormat
                {
                    Type = OutputFormatType.Json_schema,
                    Structure = new OutputFormatStructure
                    {
                        JsonSchema = new JsonSchemaDefinition { Name = schemaName, Schema = schema }
                    }
                }
            }
        };
        if (settings.Temperature is { } temperature) request.InferenceConfig.Temperature = temperature;
        if (!string.IsNullOrEmpty(settings.Effort)) request.OutputConfig.Effort = settings.Effort;
        return request;
    }

    private async Task<ConverseResponse> SendAsync(ConverseRequest request, string unavailable, CancellationToken ct)
    {
        try
        {
            return await bedrock.ConverseAsync(request, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested &&
            ex is AmazonServiceException or AmazonClientException or HttpRequestException or OperationCanceledException)
        {
            logger.LogError(ex, "Bedrock call failed");
            throw new ExternalServiceException(unavailable, ex);
        }
    }
}
