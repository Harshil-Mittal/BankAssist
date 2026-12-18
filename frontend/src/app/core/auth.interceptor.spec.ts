import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { vi } from 'vitest';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';
import { AuthResponse } from './models';

@Component({ template: '' })
class Blank {}

const token = (id: string, seconds = 900) => `h.${btoa(JSON.stringify({ id, nbf: 1000, exp: 1000 + seconds }))}.s`;
const session = (accessToken: string): AuthResponse => ({
  accessToken, expiresAt: '', user: { id: 'u1', fullName: 'Asha', email: 'asha@example.com', role: 'Customer' },
});

describe('authInterceptor', () => {
  let http: HttpClient;
  let server: HttpTestingController;
  let auth: AuthService;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideRouter([{ path: '**', component: Blank }]), provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpClient);
    server = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
  });
  afterEach(() => server.verify());

  async function signIn(accessToken: string): Promise<void> {
    const done = auth.login('asha@example.com', 'secret');
    server.expectOne('/api/v1/auth/login').flush({ codeRequired: false, session: session(accessToken) });
    await done;
  }
  const nextRequest = (url: string) => vi.waitFor(() => server.expectOne(url));
  const unauthorized = { status: 401, statusText: 'Unauthorized' };

  it('sends the token to the API and to nobody else', async () => {
    await signIn(token('a'));
    http.get('/api/v1/profile/me').subscribe();
    http.get('https://example.com/data').subscribe();

    expect(server.expectOne('/api/v1/profile/me').request.headers.get('Authorization')).toBe(`Bearer ${token('a')}`);
    expect(server.expectOne('https://example.com/data').request.headers.has('Authorization')).toBe(false);
  });

  it('sends the token to account settings but not to the sign-in endpoints', async () => {
    await signIn(token('a'));
    http.get('/api/v1/auth/security').subscribe();
    http.post('/api/v1/auth/forgot-password', {}).subscribe();

    expect(server.expectOne('/api/v1/auth/security').request.headers.get('Authorization')).toBe(`Bearer ${token('a')}`);
    expect(server.expectOne('/api/v1/auth/forgot-password').request.headers.has('Authorization')).toBe(false);
  });

  it('refreshes once for several refused calls and repeats them', async () => {
    await signIn(token('a'));
    const one = firstValueFrom(http.get('/api/v1/one'));
    const two = firstValueFrom(http.get('/api/v1/two'));
    server.expectOne('/api/v1/one').flush(null, unauthorized);
    server.expectOne('/api/v1/two').flush(null, unauthorized);

    (await nextRequest('/api/v1/auth/refresh')).flush(session(token('b')));

    const repeated = await nextRequest('/api/v1/one');
    expect(repeated.request.headers.get('Authorization')).toBe(`Bearer ${token('b')}`);
    repeated.flush('first');
    (await nextRequest('/api/v1/two')).flush('second');
    expect(await Promise.all([one, two])).toEqual(['first', 'second']);
  });

  it('signs the user out when the refresh is refused', async () => {
    await signIn(token('a'));
    const call = firstValueFrom(http.get('/api/v1/one'));
    server.expectOne('/api/v1/one').flush(null, unauthorized);
    (await nextRequest('/api/v1/auth/refresh')).flush(null, unauthorized);

    await expect(call).rejects.toMatchObject({ status: 401 });
    expect(auth.user()).toBeNull();
    await vi.waitFor(() => expect(TestBed.inject(Router).url).toContain('/login'));
  });

  it('keeps the session when the refresh fails for another reason', async () => {
    await signIn(token('a'));
    const call = firstValueFrom(http.get('/api/v1/one'));
    server.expectOne('/api/v1/one').flush(null, unauthorized);
    (await nextRequest('/api/v1/auth/refresh')).flush(null, { status: 503, statusText: 'Unavailable' });

    await expect(call).rejects.toMatchObject({ status: 401 });
    expect(auth.user()?.id).toBe('u1');
  });

  it('renews a token that has run out before calling', async () => {
    await signIn(token('a', 10));
    http.get('/api/v1/products').subscribe();
    server.expectNone('/api/v1/products');

    (await nextRequest('/api/v1/auth/refresh')).flush(session(token('b')));

    expect((await nextRequest('/api/v1/products')).request.headers.get('Authorization')).toBe(`Bearer ${token('b')}`);
  });
});
