namespace BankAssist.Domain.Common;

/// <summary>Thrown when an operation would break a business rule.</summary>
public sealed class DomainRuleException(string message) : Exception(message);
