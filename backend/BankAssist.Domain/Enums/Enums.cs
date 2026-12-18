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
