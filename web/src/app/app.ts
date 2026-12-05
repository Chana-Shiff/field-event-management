import { Component, inject } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { AuthService } from './core/auth.service';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  template: `
    <header>
      <h1>ניהול אירועי שטח</h1>
      @if (auth.session(); as session) {
        <div class="user">
          <span>{{ session.displayName }}</span>
          <button type="button" class="secondary" (click)="logout()">יציאה</button>
        </div>
      }
    </header>
    <main><router-outlet /></main>
  `,
  styles: `
    header { display: flex; justify-content: space-between; align-items: center; gap: 1rem; padding: 0.75rem 1.5rem; background: #1f2a37; color: #fff; }
    h1 { font-size: 1.15rem; margin: 0; }
    .user { display: flex; align-items: center; gap: 0.75rem; }
    main { padding: 1.5rem; }
  `,
})
export class App {
  readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  logout(): void {
    this.auth.logout();
    void this.router.navigate(['/login']);
  }
}
