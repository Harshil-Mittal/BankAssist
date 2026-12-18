using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BankAssist.Application.Common;
using Microsoft.Extensions.Logging;

namespace BankAssist.Infrastructure.Assistant;

/// <summary>
/// One structured request to Groq, through its OpenAI-compatible chat completions API. JSON mode makes the
/// model answer with a JSON object; the schema goes in the system prompt, and the parser checks the result.
/// </summary>
internal sealed class GroqClient(HttpClient http, GroqOptions settings, ILogger<GroqClient> logger) : IModelClient
{
    public const string HttpClientName = "groq";
    public const string ModelPrefix = "groq/";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public async Task<ConverseAnswer<T>> AskAsync<T>(
        string system, string user, string schemaName, string schema, AnswerParser<T> parse, string unavailable, CancellationToken ct)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
            throw new ExternalServiceException(unavailable, new InvalidOperationException("No Groq API key is set (Ai:Groq:ApiKey)."));

        List<ChatMessage> messages =
        [
            new("system", $"{system}\n\nReply with a single JSON object that matches this JSON schema, named {schemaName}:\n{schema}"),
            new("user", user)
        ];
        int inputTokens = 0, outputTokens = 0;

        for (var attempt = 1; attempt <= BedrockConverse.MaxAttempts; attempt++)
        {
            var response = await SendAsync(messages, unavailable, ct);
            inputTokens += response.Usage?.PromptTokens ?? 0;
            outputTokens += response.Usage?.CompletionTokens ?? 0;

            var choice = response.Choices?.FirstOrDefault();
            var text = choice?.Message?.Content;
            logger.LogInformation("Groq {Model} {Schema} attempt {Attempt}: {InputTokens} input, {OutputTokens} output tokens, finish reason {FinishReason}",
                settings.Model, schemaName, attempt, response.Usage?.PromptTokens, response.Usage?.CompletionTokens, choice?.FinishReason);

            string error;
            if (choice?.FinishReason != "stop") error = $"it stopped early ({choice?.FinishReason ?? "no answer"}).";
            else if (parse(text, out var value, out error))
                return new ConverseAnswer<T>(value, ModelPrefix + settings.Model, inputTokens, outputTokens);

            // The text itself is not logged, because it is derived from customer data.
            logger.LogWarning("Groq answer {Attempt} was not usable: {Error}", attempt, error);
            if (!string.IsNullOrWhiteSpace(text))
            {
                messages.Add(new ChatMessage("assistant", text));
                messages.Add(new ChatMessage("user", BedrockConverse.Retry(error)));
            }
        }
        throw new ExternalServiceException("The AI assistant did not return a usable answer. Please try again.");
    }

    private async Task<ChatResponse> SendAsync(List<ChatMessage> messages, string unavailable, CancellationToken ct)
    {
        var request = new ChatRequest(settings.Model, messages, new ResponseFormat("json_object"), settings.Temperature, settings.MaxTokens,
            string.IsNullOrEmpty(settings.ReasoningEffort) ? null : settings.ReasoningEffort);
        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, "chat/completions") { Content = JsonContent.Create(request, options: Json) };
            message.Headers.Authorization = new("Bearer", settings.ApiKey);
            using var response = await http.SendAsync(message, ct);
            if (!response.IsSuccessStatusCode)
            {
                var detail = await ErrorDetailAsync(response, ct);
                logger.LogError("Groq returned {Status}: {Detail}", (int)response.StatusCode, detail);
                throw new ExternalServiceException(unavailable, new HttpRequestException(detail, null, response.StatusCode));
            }
            return await response.Content.ReadFromJsonAsync<ChatResponse>(Json, ct)
                ?? throw new ExternalServiceException(unavailable, new InvalidOperationException("Groq sent an empty response."));
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or OperationCanceledException or JsonException)
        {
            logger.LogError(ex, "Groq call failed");
            throw new ExternalServiceException(unavailable, ex);
        }
    }

    /// <summary>Groq explains errors in JSON. The explanation is shown to administrators when they test the provider.</summary>
    private static async Task<string> ErrorDetailAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var prefix = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "The Groq API key was not accepted.",
            HttpStatusCode.TooManyRequests => "Groq's rate limit was reached.",
            _ => $"Groq returned {(int)response.StatusCode}."
        };
        try
        {
            var body = await response.Content.ReadFromJsonAsync<ErrorResponse>(Json, ct);
            return string.IsNullOrWhiteSpace(body?.Error?.Message) ? prefix : $"{prefix} {body.Error.Message}";
        }
        catch (JsonException)
        {
            return prefix;
        }
    }

    private sealed record ChatMessage(string Role, string Content);
    private sealed record ResponseFormat(string Type);
    private sealed record ChatRequest(string Model, List<ChatMessage> Messages, ResponseFormat ResponseFormat, float Temperature, int MaxCompletionTokens, string? ReasoningEffort);
    private sealed record ChatResponse(List<Choice>? Choices, Usage? Usage);
    private sealed record Choice(ChatMessage? Message, string? FinishReason);
    private sealed record Usage(int PromptTokens, int CompletionTokens);
    private sealed record ErrorResponse(ErrorBody? Error);
    private sealed record ErrorBody(string? Message);
}
