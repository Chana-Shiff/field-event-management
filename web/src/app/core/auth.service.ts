import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { LoginResponse } from './models';

export const loginUrl = '/api/auth/login';
const storageKey = 'field-events.session';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  readonly session = signal<LoginResponse | null>(readSession());

  login(userName: string, password: string): Observable<LoginResponse> {
    return this.http.post<LoginResponse>(loginUrl, { userName, password }).pipe(
      tap((session) => {
        sessionStorage.setItem(storageKey, JSON.stringify(session));
        this.session.set(session);
      }),
    );
  }

  logout(): void {
    sessionStorage.removeItem(storageKey);
    this.session.set(null);
  }
}

function readSession(): LoginResponse | null {
  const raw = sessionStorage.getItem(storageKey);
  return raw ? (JSON.parse(raw) as LoginResponse) : null;
}
