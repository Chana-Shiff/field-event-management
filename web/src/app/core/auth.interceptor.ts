import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { AuthService, loginUrl } from './auth.service';

/**
 * Adds the token, and returns to the login screen when the server rejects it (expired after 60 minutes,
 * or signed with a previous key). The server decides: the client does not compare clocks.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const token = auth.session()?.accessToken;
  if (!token || request.url === loginUrl) {
    return next(request);
  }

  return next(request.clone({ setHeaders: { Authorization: `Bearer ${token}` } })).pipe(
    catchError((error: unknown) => {
      // A late answer to a request of an older session must not end the current one.
      if (error instanceof HttpErrorResponse && error.status === 401 && auth.session()?.accessToken === token) {
        auth.logout();
        void router.navigate(['/login'], { queryParams: { reason: 'expired', returnUrl: router.url } });
      }

      return throwError(() => error);
    }),
  );
};
