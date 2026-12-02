import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, tap } from 'rxjs';
import { ApiService } from './api.service';
import { AuthResult, User } from './models';

const TOKEN_KEY = 'adliran.token';
const USER_KEY = 'adliran.user';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);

  readonly token = signal<string | null>(localStorage.getItem(TOKEN_KEY));
  readonly user = signal<User | null>(this.readStoredUser());
  readonly isLoggedIn = computed(() => !!this.token());
  readonly isManager = computed(() => this.user()?.role === 'OfficeManager');
  readonly isAdmin = computed(() => this.user()?.role === 'Admin');

  requestCode(mobile: string) {
    return this.api.requestCode(mobile);
  }

  verifyCode(mobile: string, code: string): Observable<AuthResult> {
    return this.api.verifyCode(mobile, code).pipe(tap((result) => this.setSession(result)));
  }

  passwordLogin(mobile: string, password: string): Observable<AuthResult> {
    return this.api.passwordLogin(mobile, password).pipe(tap((result) => this.setSession(result)));
  }

  loadMe(): Observable<User> {
    return this.api.me().pipe(
      tap((user) => {
        this.user.set(user);
        localStorage.setItem(USER_KEY, JSON.stringify(user));
      }),
    );
  }

  updateUser(user: User) {
    this.user.set(user);
    localStorage.setItem(USER_KEY, JSON.stringify(user));
  }

  setSession(result: AuthResult) {
    this.token.set(result.token);
    this.user.set(result.user);
    localStorage.setItem(TOKEN_KEY, result.token);
    localStorage.setItem(USER_KEY, JSON.stringify(result.user));
  }

  logout(redirect = true) {
    this.token.set(null);
    this.user.set(null);
    localStorage.removeItem(TOKEN_KEY);
    localStorage.removeItem(USER_KEY);
    if (redirect) {
      void this.router.navigate(['/login']);
    }
  }

  private readStoredUser(): User | null {
    try {
      const value = localStorage.getItem(USER_KEY);
      return value ? (JSON.parse(value) as User) : null;
    } catch {
      return null;
    }
  }
}
