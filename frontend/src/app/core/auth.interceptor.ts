import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { AuthService } from './auth.service';

/** Adds the access token to API calls. Renews it when it has run out, and repeats a call refused with 401 once. */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);

  // The token must never go to another host, and the auth endpoints work from the cookie instead.
  if (!request.url.startsWith('/api/') || request.url.startsWith('/api/v1/auth/')) return next(request);

  const send = () => {
    const sentToken = auth.accessToken;
    return next(withToken(request, sentToken)).pipe(
      catchError((error: unknown) => {
        if (!(error instanceof HttpErrorResponse) || error.status !== 401 || !sentToken) return throwError(() => error);

        // Another request may already have renewed the token while this one was in flight.
        const renewed = auth.accessToken && auth.accessToken !== sentToken ? Promise.resolve(true) : auth.refresh();
        return from(renewed).pipe(
          switchMap((ok) => (ok ? next(withToken(request, auth.accessToken)) : throwError(() => error))),
        );
      }),
    );
  };

  return auth.needsRefresh ? from(auth.refresh()).pipe(switchMap(send)) : send();
};

function withToken(request: HttpRequest<unknown>, token: string | null): HttpRequest<unknown> {
  return token ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : request;
}
