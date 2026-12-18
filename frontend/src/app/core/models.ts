// These mirror the API's response and request types (backend/BankAssist.Application/**/*Contracts.cs).

export type Role = 'Customer' | 'Agent' | 'Admin';
export type ProductType = 'SavingsAccount' | 'CreditCard' | 'PersonalLoan' | 'FixedDeposit';
export type ApplicationStatus = 'Submitted' | 'UnderReview' | 'KycVerified' | 'Approved' | 'Rejected' | 'Withdrawn';
export type EmploymentType = 'Salaried' | 'SelfEmployed' | 'Student' | 'Retired' | 'Other';
export type KycDocumentType = 'Pan' | 'Aadhaar' | 'AddressProof';
export type VerificationStatus = 'Pending' | 'Verified' | 'Rejected';
export type TicketStatus = 'Open' | 'InProgress' | 'AwaitingCustomer' | 'Resolved';
export type TicketPriority = 'Low' | 'Medium' | 'High' | 'Urgent';
export type Sentiment = 'Positive' | 'Neutral' | 'Negative';

export const PRODUCT_TYPES: ProductType[] = ['SavingsAccount', 'CreditCard', 'PersonalLoan', 'FixedDeposit'];
export const APPLICATION_STATUSES: ApplicationStatus[] = ['Submitted', 'UnderReview', 'KycVerified', 'Approved', 'Rejected', 'Withdrawn'];
export const EMPLOYMENT_TYPES: EmploymentType[] = ['Salaried', 'SelfEmployed', 'Student', 'Retired', 'Other'];
export const KYC_TYPES: KycDocumentType[] = ['Pan', 'Aadhaar', 'AddressProof'];
export const TICKET_STATUSES: TicketStatus[] = ['Open', 'InProgress', 'AwaitingCustomer', 'Resolved'];
export const TICKET_PRIORITIES: TicketPriority[] = ['Low', 'Medium', 'High', 'Urgent'];

export interface Paged<T> { items: T[]; page: number; pageSize: number; totalCount: number; }

export interface User { id: string; fullName: string; email: string; role: Role; }
export interface AuthResponse { accessToken: string; expiresAt: string; user: User; }
/** With two-step sign-in, the first answer has codeRequired and no session: a code was emailed. */
export interface LoginResponse { codeRequired: boolean; session: AuthResponse | null; }
export interface SecuritySettings { twoFactorEnabled: boolean; }
export interface NotificationPreferences { applications: boolean; documents: boolean; tickets: boolean; }

export interface Profile {
  id: string; fullName: string; email: string; dateOfBirth: string | null; phone: string | null; addressLine: string | null;
  city: string | null; state: string | null; postalCode: string | null; panMasked: string | null; isComplete: boolean;
}
export interface UpdateProfile {
  fullName: string; dateOfBirth: string; phone: string; addressLine: string; city: string; state: string; postalCode: string; pan: string | null;
}

export interface SaveProduct {
  name: string; type: ProductType; description: string; eligibility: string;
  interestRate: number; minAmount: number | null; maxAmount: number | null; isActive: boolean;
}
export interface Product extends SaveProduct { id: string; }

export interface ApplicationListItem {
  id: string; reference: string; customerName: string; productName: string; productType: ProductType;
  status: ApplicationStatus; requestedAmount: number | null; createdAt: string; updatedAt: string;
}
export interface StatusChange {
  fromStatus: ApplicationStatus | null; toStatus: ApplicationStatus; changedBy: string; remarks: string | null; changedAt: string;
}
export interface KycDocument {
  id: string; type: KycDocumentType; fileName: string; contentType: string; sizeBytes: number;
  status: VerificationStatus; rejectionReason: string | null; uploadedAt: string; reviewedAt: string | null;
}
export interface Applicant {
  id: string; fullName: string; email: string; phone: string | null; dateOfBirth: string | null;
  addressLine: string | null; city: string | null; state: string | null; postalCode: string | null; panMasked: string | null;
}
export interface ApplicationDetail {
  id: string; reference: string; productId: string; productName: string; productType: ProductType; status: ApplicationStatus;
  requestedAmount: number | null; tenureMonths: number | null; annualIncome: number; employmentType: EmploymentType; purpose: string | null;
  createdAt: string; updatedAt: string; acceptsDocuments: boolean; canWithdraw: boolean;
  missingDocuments: KycDocumentType[]; allowedTransitions: ApplicationStatus[];
  documents: KycDocument[]; history: StatusChange[]; applicant: Applicant | null;
}
export interface CreateApplication {
  productId: string; requestedAmount: number | null; tenureMonths: number | null;
  annualIncome: number; employmentType: EmploymentType; purpose: string | null;
}

export interface AppNotification { id: string; title: string; message: string; link: string | null; isRead: boolean; createdAt: string; }

export interface TicketListItem {
  id: string; reference: string; subject: string; customerName: string; status: TicketStatus; priority: TicketPriority;
  assignedAgentName: string | null; createdAt: string; updatedAt: string;
}
export interface TicketMessage { id: string; authorName: string; isFromAgent: boolean; body: string; createdAt: string; }
export interface NextBestAction { action: string; reason: string; priority: TicketPriority; }
export interface AiInsight {
  id: string; summary: string; sentiment: Sentiment; sentimentScore: number; suggestedReply: string;
  nextBestActions: NextBestAction[]; modelId: string; createdAt: string; isStale: boolean;
}
export type RiskLevel = 'Low' | 'Medium' | 'High';
export type AiRecommendation = 'Approve' | 'NeedsInformation' | 'Reject';
export interface RiskSignal { label: string; detail: string; kind: 'Positive' | 'Caution' | 'Concern'; }
export interface ApplicationAssessment {
  id: string; summary: string; riskLevel: RiskLevel; recommendation: AiRecommendation; reasoning: string;
  signals: RiskSignal[]; modelId: string; createdAt: string; isStale: boolean;
}
export interface ChatMessage { fromCustomer: boolean; text: string; }
export interface ChatReply { reply: string; suggestTicket: boolean; ticketSubject: string | null; modelId: string; }
export interface TicketDetail {
  id: string; reference: string; subject: string; description: string; customerName: string;
  status: TicketStatus; priority: TicketPriority; assignedAgentName: string | null;
  applicationId: string | null; applicationReference: string | null; createdAt: string; updatedAt: string;
  messages: TicketMessage[]; latestInsight: AiInsight | null; rating: number | null; ratingComment: string | null;
}

export interface UserListItem { id: string; fullName: string; email: string; role: Role; isActive: boolean; createdAt: string; }

export type AnalyticsDays = 7 | 30 | 90;
export interface AnalyticsKpis {
  applicationsReceived: number; decisions: number; approvalRate: number | null; averageDecisionDays: number | null;
  pendingApplications: number; ticketsOpened: number; openTickets: number; averageFirstResponseHours: number | null; newCustomers: number;
  averageRating: number | null; ratings: number;
}
export interface DayCount { date: string; received: number; decided: number; }
export interface StatusCount { status: string; count: number; }
export interface ProductBreakdown { product: string; received: number; approved: number; rejected: number; withdrawn: number; }
export interface Analytics {
  days: AnalyticsDays; from: string; generatedAt: string; kpis: AnalyticsKpis;
  applicationsByDay: DayCount[]; applicationPipeline: StatusCount[]; applicationsByProduct: ProductBreakdown[];
  ticketsByStatus: StatusCount[]; openTicketsByPriority: StatusCount[];
  sentiment: { positive: number; neutral: number; negative: number };
}

export interface AuditEntry {
  id: string; at: string; actorId: string | null; actorName: string; action: string;
  entityType: string | null; entityId: string | null; summary: string; ipAddress: string | null;
}

export type AiProvider = 'Sample' | 'Groq' | 'Bedrock';
export interface AiProviderInfo { provider: AiProvider; configured: boolean; model: string; }
export interface AiSettings { provider: AiProvider; changedAt: string | null; changedBy: string | null; providers: AiProviderInfo[]; }
export interface DemoSignIn { enabled: boolean; changedAt: string | null; changedBy: string | null; }
export interface AiTestResult { provider: AiProvider; succeeded: boolean; message: string; modelId: string | null; milliseconds: number; }
