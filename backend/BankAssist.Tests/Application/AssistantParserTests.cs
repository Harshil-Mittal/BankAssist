using BankAssist.Application.Assistant;
using BankAssist.Application.Common;
using BankAssist.Domain.Enums;

namespace BankAssist.Tests.Application;

public class AssistantParserTests
{
    private const string Assessment = """
        {"summary":"Loan of ₹5,00,000.","riskLevel":"medium","recommendation":"needs_information","reasoning":"PAN is pending.",
         "signals":[{"label":"KYC pending","detail":"PAN is not verified.","kind":"caution"},{"label":"Odd","detail":"Unknown kind.","kind":"bad"},
                    {"label":"","detail":"Dropped.","kind":"positive"}]}
        """;

    [Fact]
    public void An_assessment_is_parsed_and_unknown_signal_kinds_become_cautions()
    {
        AssessmentParser.TryParse(Assessment, out var result, out _).Should().BeTrue();

        (result!.RiskLevel, result.Recommendation).Should().Be((RiskLevel.Medium, AiRecommendation.NeedsInformation));
        result.Signals.Should().HaveCount(2, "a signal without a label is dropped");
        result.Signals[1].Kind.Should().Be(SignalKind.Caution);
    }

    [Theory]
    [InlineData("""{"summary":"S","riskLevel":"extreme","recommendation":"approve","reasoning":"R","signals":[{"label":"L","detail":"D","kind":"positive"}]}""", "riskLevel")]
    [InlineData("""{"summary":"S","riskLevel":"low","recommendation":"maybe","reasoning":"R","signals":[{"label":"L","detail":"D","kind":"positive"}]}""", "recommendation")]
    [InlineData("""{"summary":"S","riskLevel":"low","recommendation":"approve","reasoning":"R","signals":[]}""", "signals")]
    [InlineData("""{"summary":"","riskLevel":"low","recommendation":"approve","reasoning":"R","signals":[]}""", "summary")]
    public void An_unusable_assessment_is_refused_with_a_reason(string text, string field)
    {
        AssessmentParser.TryParse(text, out _, out var error).Should().BeFalse();
        error.Should().Contain(field);
    }

    [Fact]
    public void A_help_answer_keeps_its_ticket_subject_only_when_a_ticket_is_suggested()
    {
        HelpAnswerParser.TryParse("""{"reply":"Hello","suggestTicket":false,"ticketSubject":"Ignored"}""", out var plain, out _).Should().BeTrue();
        plain!.TicketSubject.Should().BeNull();

        HelpAnswerParser.TryParse("""{"reply":"Please open a request.","suggestTicket":true,"ticketSubject":"Card blocked"}""", out var ticket, out _).Should().BeTrue();
        (ticket!.SuggestTicket, ticket.TicketSubject).Should().Be((true, "Card blocked"));

        HelpAnswerParser.TryParse("""{"reply":" ","suggestTicket":false}""", out _, out var error).Should().BeFalse();
        error.Should().Contain("reply");
    }

    [Theory]
    [InlineData(0, "₹0")]
    [InlineData(999, "₹999")]
    [InlineData(1000, "₹1,000")]
    [InlineData(125000, "₹1,25,000")]
    [InlineData(12500000.4, "₹1,25,00,000")]
    public void Rupees_use_indian_grouping(decimal amount, string expected) => Money.Rupees(amount).Should().Be(expected);

    [Fact]
    public void The_instalment_uses_the_reducing_balance_formula() =>
        Money.MonthlyInstalment(100000, 12, 12).Should().Be(8884.88m);
}
