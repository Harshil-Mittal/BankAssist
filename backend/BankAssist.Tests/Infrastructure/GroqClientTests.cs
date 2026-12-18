using System.Net;
using System.Text;
using System.Text.Json;
using BankAssist.Application.Assistant;
using BankAssist.Application.Common;
using BankAssist.Domain.Enums;
using BankAssist.Infrastructure.Assistant;
using BankAssist.Tests.Application;
using Microsoft.Extensions.Logging.Abstractions;

namespace BankAssist.Tests.Infrastructure;

public class GroqClientTests
{
    private static readonly AiTicketContext Context = new("Late card", "Where is it?", TicketPriority.Medium, [], [], ["Loan"]);

    [Fact]
    public async Task A_good_answer_is_returned_with_the_model_and_token_usage()
    {
        var groq = new StubGroq(Answer(AiResponseParserTests.Valid));

        var result = await Service(groq).AnalyzeAsync(Context, default);

        result.ModelId.Should().Be("groq/test-model");
        result.InputTokens.Should().Be(100);
        result.OutputTokens.Should().Be(50);
        groq.Requests.Should().ContainSingle();
        groq.Authorization.Should().Be("Bearer test-key");
        using var body = JsonDocument.Parse(groq.Requests[0]);
        body.RootElement.GetProperty("model").GetString().Should().Be("test-model");
        body.RootElement.GetProperty("response_format").GetProperty("type").GetString().Should().Be("json_object");
        body.RootElement.GetProperty("messages")[0].GetProperty("content").GetString().Should().Contain("\"suggestedReply\"");
    }

    [Fact]
    public async Task An_unusable_answer_is_sent_back_once_with_the_reason()
    {
        var groq = new StubGroq(Answer("not json"), Answer(AiResponseParserTests.Valid));

        var result = await Service(groq).AnalyzeAsync(Context, default);

        result.InputTokens.Should().Be(200);
        using var retry = JsonDocument.Parse(groq.Requests[1]);
        var messages = retry.RootElement.GetProperty("messages");
        messages.GetArrayLength().Should().Be(4);
        messages[3].GetProperty("content").GetString().Should().StartWith("That answer could not be used");
    }

    [Fact]
    public async Task A_rate_limit_becomes_a_service_error_that_explains_itself()
    {
        var groq = new StubGroq(new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Content = new StringContent("""{"error":{"message":"Rate limit reached for model test-model"}}""", Encoding.UTF8, "application/json")
        });

        var call = () => Service(groq).AnalyzeAsync(Context, default);

        var error = await call.Should().ThrowAsync<ExternalServiceException>();
        error.Which.InnerException!.Message.Should().Contain("rate limit was reached").And.Contain("Rate limit reached for model");
    }

    [Fact]
    public async Task Without_a_key_nothing_is_sent()
    {
        var groq = new StubGroq();

        var call = () => Service(groq, apiKey: null).AnalyzeAsync(Context, default);

        await call.Should().ThrowAsync<ExternalServiceException>();
        groq.Requests.Should().BeEmpty();
    }

    private static ModelTicketAssistant Service(StubGroq groq, string? apiKey = "test-key") =>
        new(new GroqClient(new HttpClient(groq) { BaseAddress = new Uri("https://groq.test/v1/") },
            new GroqOptions { ApiKey = apiKey, Model = "test-model" }, NullLogger<GroqClient>.Instance));

    private static HttpResponseMessage Answer(string content) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(new
        {
            choices = new[] { new { message = new { role = "assistant", content }, finish_reason = "stop" } },
            usage = new { prompt_tokens = 100, completion_tokens = 50 }
        }), Encoding.UTF8, "application/json")
    };

    /// <summary>Gives the prepared responses in order and keeps each request body.</summary>
    private sealed class StubGroq(params HttpResponseMessage[] responses) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];
        public string? Authorization { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            request.RequestUri!.ToString().Should().Be("https://groq.test/v1/chat/completions");
            Authorization = request.Headers.Authorization?.ToString();
            Requests.Add(await request.Content!.ReadAsStringAsync(ct));
            return responses[Requests.Count - 1];
        }
    }
}
