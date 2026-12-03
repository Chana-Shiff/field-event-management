import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';
import { UserRole } from './models';

/** Navigation convenience only. Authorization is enforced on the server. */
export function roleGuard(role: UserRole): CanActivateFn {
  return () => inject(AuthService).session()?.role === role || inject(Router).parseUrl('/login');
}
