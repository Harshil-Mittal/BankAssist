using BankAssist.Application.Assistant;
using BankAssist.Domain.Enums;

namespace BankAssist.Tests.Application;

public class AiResponseParserTests
{
    public const string Valid = """
        {"summary":"Card is late.","sentiment":"negative","sentimentScore":-0.654,"suggestedReply":"Dear {{CUSTOMER_NAME}}, sorry.",
         "nextBestActions":[{"action":"Request missing KYC","reason":"PAN is missing.","priority":"high"}]}
        """;

    [Fact]
    public void A_valid_answer_is_parsed()
    {
        AiResponseParser.TryParse(Valid, out var analysis, out _).Should().BeTrue();

        analysis!.Sentiment.Should().Be(Sentiment.Negative);
        analysis.SentimentScore.Should().Be(-0.65);
        analysis.NextBestActions.Should().ContainSingle().Which.Priority.Should().Be(TicketPriority.High);
    }

    [Fact]
    public void Code_fences_and_surrounding_text_are_tolerated() =>
        AiResponseParser.TryParse($"Here you go:\n```json\n{Valid}\n```", out _, out _).Should().BeTrue();

    [Theory]
    [InlineData(null, "No JSON")]
    [InlineData("", "No JSON")]
    [InlineData("Sorry, I cannot help.", "No JSON")]
    [InlineData("{\"summary\": }", "invalid")]
    [InlineData("{}", "summary")]
    public void An_unusable_answer_is_refused_with_a_reason(string? text, string reason)
    {
        AiResponseParser.TryParse(text, out _, out var error).Should().BeFalse();
        error.Should().Contain(reason);
    }

    [Theory]
    [InlineData("\"negative\"", "\"furious\"", "sentiment")]
    [InlineData("\"negative\"", "\"2\"", "sentiment")]
    [InlineData("-0.654", "-3", "sentimentScore")]
    [InlineData("-0.654", "null", "sentimentScore")]
    [InlineData("\"PAN is missing.\"", "\"\"", "nextBestActions")]
    public void Fields_outside_the_contract_are_refused(string from, string to, string reason)
    {
        AiResponseParser.TryParse(Valid.Replace(from, to), out _, out var error).Should().BeFalse();
        error.Should().Contain(reason);
    }

    [Fact]
    public void An_unknown_priority_becomes_medium()
    {
        AiResponseParser.TryParse(Valid.Replace("\"high\"", "\"asap\""), out var analysis, out _).Should().BeTrue();
        analysis!.NextBestActions[0].Priority.Should().Be(TicketPriority.Medium);
    }
}
