import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { AuthService } from './auth.service';
import { requireRole } from './guards';
import { Role } from './models';

describe('requireRole', () => {
  const role = signal<Role | null>(null);
  const run = (...roles: Role[]) =>
    TestBed.runInInjectionContext(() => requireRole(...roles)({} as ActivatedRouteSnapshot, { url: '/admin/users' } as RouterStateSnapshot));

  beforeEach(() =>
    TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: AuthService, useValue: { role, home: '/app' } }] }));

  it('sends visitors to sign in and remembers the page', () => {
    role.set(null);
    expect((run('Admin') as UrlTree).toString()).toBe('/login?returnUrl=%2Fadmin%2Fusers');
  });

  it('sends users with another role to their own home page', () => {
    role.set('Customer');
    expect((run('Admin') as UrlTree).toString()).toBe('/app');
  });

  it('lets the right role in', () => {
    role.set('Admin');
    expect(run('Agent', 'Admin')).toBe(true);
  });
});
