namespace BankAssist.Domain.Enums;

public enum ProductType { SavingsAccount, CreditCard, PersonalLoan, FixedDeposit }

public enum ApplicationStatus { Submitted, UnderReview, KycVerified, Approved, Rejected, Withdrawn }

public enum EmploymentType { Salaried, SelfEmployed, Student, Retired, Other }

public enum KycDocumentType { Pan, Aadhaar, AddressProof }

public enum VerificationStatus { Pending, Verified, Rejected }

public enum TicketStatus { Open, InProgress, AwaitingCustomer, Resolved }

public enum TicketPriority { Low, Medium, High, Urgent }

public enum Sentiment { Positive, Neutral, Negative }

public enum EmailStatus { Pending, Sent, Failed }

/// <summary>Groups of notifications a user can choose to receive by email.</summary>
public enum NotificationTopic { Applications, Documents, Tickets }

/// <summary>How risky the AI judges an application to be. Advisory only.</summary>
public enum RiskLevel { Low, Medium, High }

/// <summary>What the AI suggests the agent does with an application. The agent decides.</summary>
public enum AiRecommendation { Approve, NeedsInformation, Reject }

/// <summary>Whether one finding about an application speaks for it, needs a look, or speaks against it.</summary>
public enum SignalKind { Positive, Caution, Concern }

/// <summary>Which service answers AI requests. Sample is the built-in rule-based engine, which needs no AI model.</summary>
public enum AiProvider { Sample, Groq, Bedrock }
