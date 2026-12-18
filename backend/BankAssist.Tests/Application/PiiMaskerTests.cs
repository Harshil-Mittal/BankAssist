using BankAssist.Application.Assistant;

namespace BankAssist.Tests.Application;

public class PiiMaskerTests
{
    [Theory]
    [InlineData("My PAN is ABCDE1234F.", "My PAN is [PAN].")]
    [InlineData("pan abcde1234f ok", "pan [PAN] ok")]
    [InlineData("Aadhaar 2345 6789 0123", "Aadhaar [AADHAAR]")]
    [InlineData("Aadhaar 234567890123", "Aadhaar [AADHAAR]")]
    [InlineData("Aadhaar 2345-6789-0123", "Aadhaar [AADHAAR]")]
    [InlineData("Call 9876543210", "Call [PHONE]")]
    [InlineData("Call +91 98765 43210 now", "Call [PHONE] now")]
    [InlineData("Mail ravi.k+bank@mail.example.co.in please", "Mail [EMAIL] please")]
    [InlineData("Card 4111 1111 1111 1111", "Card [CARD_OR_ACCOUNT]")]
    [InlineData("Account 123456789", "Account [CARD_OR_ACCOUNT]")]
    public void Identifiers_are_masked(string text, string expected) => PiiMasker.Mask(text).Should().Be(expected);

    [Theory]
    [InlineData("I applied for 5,00,000 on 12 Dec 2026")]
    [InlineData("Application APP-261213-YK3TY2 is 14 days late")]
    [InlineData("My PIN code is 560001")]
    public void Ordinary_text_is_left_alone(string text) => PiiMasker.Mask(text).Should().Be(text);

    [Fact]
    public void The_customer_name_is_masked() =>
        PiiMasker.Mask("This is ravi kumar again.", "Ravi Kumar").Should().Be("This is [CUSTOMER] again.");
}
