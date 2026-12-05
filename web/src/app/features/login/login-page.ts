import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { UserRole } from '../../core/models';

const homeByRole: Record<UserRole, string> = { Dispatcher: '/dispatcher', Technician: '/technician' };

@Component({
  selector: 'app-login-page',
  template: `
    <section class="card">
      <h2>התחברות</h2>

      @if (reason() === 'expired') {
        <p class="notice" role="status">תוקף ההתחברות פג. יש להתחבר שוב.</p>
      }

      <form (submit)="$event.preventDefault(); submit(userName.value, password.value)">
        <label for="userName">שם משתמש</label>
        <input #userName id="userName" name="userName" autocomplete="username" dir="ltr" required />

        <label for="password">סיסמה</label>
        <input #password id="password" name="password" type="password" autocomplete="current-password" dir="ltr" required />

        @if (error()) {
          <p class="error" role="alert">{{ error() }}</p>
        }

        <button type="submit" [disabled]="busy()">{{ busy() ? 'מתחבר…' : 'כניסה' }}</button>
      </form>
    </section>
  `,
  styles: `
    .card { max-width: 22rem; margin: 2rem auto; padding: 1.5rem; background: #fff; border: 1px solid #d9dee5; border-radius: 8px; }
    h2 { margin-top: 0; }
    form { display: flex; flex-direction: column; gap: 0.4rem; }
    input { padding: 0.5rem; margin-bottom: 0.6rem; border: 1px solid #b8c0cc; border-radius: 4px; font: inherit; }
    .error { color: #a4161a; margin: 0 0 0.5rem; }
    .notice { background: #fff4d6; padding: 0.5rem 0.75rem; border-radius: 4px; }
  `,
})
export class LoginPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  /** Query parameters, bound by the router. */
  readonly reason = input<string>();
  readonly returnUrl = input<string>();

  readonly busy = signal(false);
  readonly error = signal('');

  submit(userName: string, password: string): void {
    if (this.busy()) {
      return;
    }

    if (!userName.trim() || !password) {
      this.error.set('יש למלא שם משתמש וסיסמה.');
      return;
    }

    this.busy.set(true);
    this.error.set('');
    this.auth.login(userName.trim(), password).subscribe({
      next: (session) => void this.router.navigateByUrl(this.target(session.role)),
      error: (error: HttpErrorResponse) => {
        this.busy.set(false);
        this.error.set(error.status === 401 ? 'שם משתמש או סיסמה שגויים.' : 'השרת אינו זמין. נסו שוב בעוד רגע.');
      },
    });
  }

  /** Only a screen of the user's own role is honored; anything else goes to that role's home. */
  private target(role: UserRole): string {
    const home = homeByRole[role];
    const requested = this.returnUrl();
    return requested === home || requested?.startsWith(`${home}?`) ? requested : home;
  }
}
