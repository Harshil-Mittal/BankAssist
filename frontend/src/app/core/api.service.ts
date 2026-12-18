import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  AiInsight, AiProvider, AiSettings, AiTestResult, DemoSignIn, ApplicationAssessment, ChatMessage, ChatReply, NotificationPreferences, SecuritySettings, ApplicationDetail, ApplicationStatus, CreateApplication, KycDocument, KycDocumentType, Product, Profile, Role, SaveProduct,
  TicketDetail, TicketPriority, TicketStatus, UpdateProfile, UserListItem,
} from './models';

/** Every call that changes something. Pages read data with httpResource, which reloads when its inputs change. */
@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  private get = <T>(url: string) => firstValueFrom(this.http.get<T>(`/api/v1/${url}`));
  private post = <T>(url: string, body: unknown = null) => firstValueFrom(this.http.post<T>(`/api/v1/${url}`, body));
  private put = <T>(url: string, body: unknown) => firstValueFrom(this.http.put<T>(`/api/v1/${url}`, body));

  updateProfile = (profile: UpdateProfile) => this.put<Profile>('profile/me', profile);

  createProduct = (product: SaveProduct) => this.post<Product>('products', product);
  updateProduct = (id: string, product: SaveProduct) => this.put<Product>(`products/${id}`, product);
  deleteProduct = (id: string) => firstValueFrom(this.http.delete<void>(`/api/v1/products/${id}`));

  createApplication = (request: CreateApplication) => this.post<ApplicationDetail>('applications', request);
  changeStatus = (id: string, status: ApplicationStatus, remarks: string | null) =>
    this.post<ApplicationDetail>(`applications/${id}/status`, { status, remarks });

  withdrawApplication = (id: string, reason: string | null) => this.post<ApplicationDetail>(`applications/${id}/withdraw`, { reason });

  uploadDocument(applicationId: string, type: KycDocumentType, file: File): Promise<KycDocument> {
    const form = new FormData();
    form.append('type', type);
    form.append('file', file);
    return this.post<KycDocument>(`applications/${applicationId}/documents`, form);
  }
  reviewDocument = (applicationId: string, documentId: string, approve: boolean, reason: string | null) =>
    this.post<KycDocument>(`applications/${applicationId}/documents/${documentId}/review`, { approve, reason });

  /** Opens a document in a new tab through a link that soon expires. */
  async openDocument(applicationId: string, documentId: string): Promise<void> {
    // Opened before the call, because browsers block windows that are not a direct result of a click.
    const tab = window.open('', '_blank');
    try {
      const link = await this.get<{ url: string }>(`applications/${applicationId}/documents/${documentId}/download-link`);
      if (!tab) return window.location.assign(link.url);
      tab.opener = null;
      tab.location.replace(link.url);
    } catch (error) {
      tab?.close();
      throw error;
    }
  }

  createTicket = (subject: string, description: string, applicationId: string | null) =>
    this.post<TicketDetail>('tickets', { subject, description, applicationId });
  reply = (ticketId: string, body: string) => this.post<TicketDetail>(`tickets/${ticketId}/replies`, { body });
  updateTicket = (ticketId: string, status: TicketStatus, priority: TicketPriority) =>
    this.put<TicketDetail>(`tickets/${ticketId}`, { status, priority });
  rateTicket = (ticketId: string, rating: number, comment: string | null) =>
    this.post<TicketDetail>(`tickets/${ticketId}/rating`, { rating, comment });
  analyzeTicket = (ticketId: string) => this.post<AiInsight>(`ai/tickets/${ticketId}/analyze`);
  assessApplication = (applicationId: string) => this.post<ApplicationAssessment>(`ai/applications/${applicationId}/assess`);
  chat = (messages: ChatMessage[]) => this.post<ChatReply>('ai/chat', { messages });
  setAiProvider = (provider: AiProvider) => this.put<AiSettings>('settings/ai', { provider });
  testAiProvider = (provider: AiProvider) => this.post<AiTestResult>('settings/ai/test', { provider });
  setDemoSignIn = (enabled: boolean) => this.put<DemoSignIn>('settings/demo-sign-in', { enabled });

  createStaff = (staff: { fullName: string; email: string; password: string; role: Role }) => this.post<UserListItem>('users', staff);
  setUserActive = (id: string, isActive: boolean) => this.put<void>(`users/${id}/active`, { isActive });

  forgotPassword = (email: string) => this.post<void>('auth/forgot-password', { email });
  resetPassword = (email: string, token: string, newPassword: string) => this.post<void>('auth/reset-password', { email, token, newPassword });
  setTwoFactor = (enabled: boolean, password: string) => this.put<SecuritySettings>('auth/security/two-factor', { enabled, password });
  saveNotificationPreferences = (preferences: NotificationPreferences) =>
    this.put<NotificationPreferences>('notifications/preferences', preferences);

  /** Downloads a CSV export. A plain link would not send the access token. */
  async download(path: string, params: Record<string, string>): Promise<void> {
    const response = await firstValueFrom(this.http.get(`/api/v1/${path}`, { params, observe: 'response', responseType: 'blob' }));
    const name = /filename="?([^";]+)"?/.exec(response.headers.get('Content-Disposition') ?? '')?.[1] ?? path.split('/').pop()!;
    const url = URL.createObjectURL(response.body!);
    const link = Object.assign(document.createElement('a'), { href: url, download: name });
    link.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }

  markRead = (id: string) => this.post<void>(`notifications/${id}/read`);
  markAllRead = () => this.post<void>('notifications/read-all');
}
