import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';
import { UserRole } from './models';

/** Navigation convenience only. Authorization is enforced on the server. */
export function roleGuard(role: UserRole): CanActivateFn {
  return (_route, state) =>
    inject(AuthService).session()?.role === role ||
    // The requested screen is kept, so a notification link survives the login.
    inject(Router).createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
}
