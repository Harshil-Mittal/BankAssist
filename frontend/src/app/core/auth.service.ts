import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthResponse, LoginResponse, Role, User } from './models';

// Not a credential: it only records that a refresh cookie probably exists, so that visitors who
// never signed in do not cause a failing refresh call on every page load.
const SESSION_HINT = 'bankassist.session';

/**
 * Holds the session. The access token lives in memory only, where a script injected later cannot read it from
 * storage. The refresh token is an HttpOnly cookie that JavaScript can never see.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private refreshing: Promise<boolean> | null = null;
  private renewAt = 0;

  private readonly session = signal<AuthResponse | null>(null);
  readonly user = computed(() => this.session()?.user ?? null);
  readonly role = computed<Role | null>(() => this.user()?.role ?? null);

  constructor() {
    // Signing out in one tab signs out the others.
    window.addEventListener('storage', (event) => {
      if (event.key === SESSION_HINT && event.newValue === null && this.user()) this.end();
    });
  }

  get accessToken(): string | null {
    return this.session()?.accessToken ?? null;
  }

  /** True shortly before the access token runs out. Public endpoints ignore an expired token instead of answering 401. */
  get needsRefresh(): boolean {
    return this.session() !== null && Date.now() >= this.renewAt;
  }

  /** The landing page for the signed-in role. */
  get home(): string {
    switch (this.role()) {
      case 'Customer': return '/app';
      case 'Agent':
      case 'Admin': return '/agent/applications';
      default: return '/';
    }
  }

  /** Signs in. Resolves to null when the account uses two-step sign-in: a code was emailed, so call again with it. */
  async login(email: string, password: string, code?: string): Promise<User | null> {
    const response = await firstValueFrom(this.http.post<LoginResponse>('/api/v1/auth/login', { email, password, code }));
    return response.session ? this.begin(response.session) : null;
  }

  /** Quick demo sign-in: opens the seeded account for the role with no password, while an admin has it turned on. */
  async demoLogin(role: 'customer' | 'agent' | 'admin'): Promise<User> {
    return this.begin(await firstValueFrom(this.http.post<AuthResponse>(`/api/v1/auth/demo/${role}`, {})));
  }

  /** The API ends every other session and starts a new one here, so the tokens are replaced. */
  async changePassword(currentPassword: string, newPassword: string): Promise<void> {
    this.begin(await firstValueFrom(this.http.post<AuthResponse>('/api/v1/auth/change-password', { currentPassword, newPassword })));
  }

  async register(fullName: string, email: string, password: string): Promise<User> {
    return this.begin(await firstValueFrom(this.http.post<AuthResponse>('/api/v1/auth/register', { fullName, email, password })));
  }

  /** Restores the session after a page reload. */
  async restore(): Promise<void> {
    if (localStorage.getItem(SESSION_HINT)) await this.refresh();
  }

  /** Gets a new access token. Requests that fail together share one call, because a refresh token works only once. */
  refresh(): Promise<boolean> {
    this.refreshing ??= this.refreshAcrossTabs().finally(() => (this.refreshing = null));
    return this.refreshing;
  }

  async logout(): Promise<void> {
    // Signs out here even if the call fails, so that nobody is left looking at a signed-in page.
    await firstValueFrom(this.http.post('/api/v1/auth/logout', null)).catch(() => undefined);
    this.end();
  }

  /** Drops the local session and shows the sign-in page. */
  end(returnUrl?: string): void {
    this.clear();
    void this.router.navigate(['/login'], { queryParams: returnUrl ? { returnUrl } : {} });
  }

  // Tabs share the cookie, so two of them refreshing at once would look like token theft to the API.
  private refreshAcrossTabs(): Promise<boolean> {
    return navigator.locks ? navigator.locks.request('bankassist-refresh', () => this.callRefresh()) : this.callRefresh();
  }

  private async callRefresh(): Promise<boolean> {
    const previous = this.user();
    try {
      const response = await firstValueFrom(this.http.post<AuthResponse>('/api/v1/auth/refresh', null));
      if (previous && previous.id !== response.user.id) {
        // Someone else signed in from another tab. Start afresh, so that no data of the first user stays on screen.
        window.location.assign('/');
        return false;
      }
      this.begin(response);
      return true;
    } catch (error) {
      // Only a refusal ends the session. A network problem or a busy server does not.
      if (error instanceof HttpErrorResponse && error.status === 401) {
        if (previous) this.end(this.router.url);
        else this.clear();
      }
      return false;
    }
  }

  private begin(response: AuthResponse): User {
    this.session.set(response);
    this.renewAt = Date.now() + lifetime(response.accessToken) - 30_000;
    localStorage.setItem(SESSION_HINT, '1');
    return response.user;
  }

  private clear(): void {
    this.session.set(null);
    localStorage.removeItem(SESSION_HINT);
  }
}

/** How long a token lasts, from its own claims, so that a wrong clock on this device does not matter. */
function lifetime(token: string): number {
  try {
    const claims = JSON.parse(atob(token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/'))) as { exp: number; nbf: number };
    return (claims.exp - claims.nbf) * 1000 || Infinity;
  } catch {
    return Infinity; // Then the 401 handling in the interceptor is enough.
  }
}
