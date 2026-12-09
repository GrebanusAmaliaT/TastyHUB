import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Api } from '../api/api';
import { apiAuthLoginPost, apiAuthMeGet, apiAuthRegisterPost } from '../api/functions';
import { AuthResponse, MeDto } from '../api/models';

const TOKEN_KEY = 'tastyhub.token';
const USER_KEY = 'tastyhub.user';

/** Starea sesiunii: token JWT (localStorage) + utilizatorul curent. */
@Injectable({ providedIn: 'root' })
export class AuthStore {
  private api = inject(Api);
  private router = inject(Router);

  readonly token = signal<string | null>(localStorage.getItem(TOKEN_KEY));
  readonly user = signal<MeDto | null>(readUser());

  readonly isLoggedIn = computed(() => !!this.token() && !!this.user());
  readonly roles = computed(() => this.user()?.roles ?? []);
  readonly isInfluencer = computed(() => this.roles().includes('Influencer'));
  readonly isAdmin = computed(() => this.roles().includes('Admin'));
  readonly isOrganizer = computed(() => this.isInfluencer() || this.isAdmin());
  readonly simpleMode = computed(() => this.user()?.simpleMode ?? false);

  async login(email: string, password: string) {
    const r = await this.api.invoke(apiAuthLoginPost, { body: { email, password } });
    this.apply(r);
    return r;
  }

  async register(email: string, password: string, displayName: string, gdprConsent: boolean, pantryIngredientIds: number[]) {
    const r = await this.api.invoke(apiAuthRegisterPost, {
      body: { email, password, displayName, gdprConsent, pantryIngredientIds }
    });
    this.apply(r);
    return r;
  }

  /** Reîmprospătează profilul (puncte, nivel, roluri) și, dacă rolurile s-au schimbat, token-ul. */
  async refresh() {
    if (!this.token()) return;
    try {
      const r = await this.api.invoke(apiAuthMeGet);
      this.apply(r);
    } catch {
      /* interceptorul tratează 401 */
    }
  }

  patchUser(p: Partial<MeDto>) {
    const u = this.user();
    if (!u) return;
    const next = { ...u, ...p };
    this.user.set(next);
    localStorage.setItem(USER_KEY, JSON.stringify(next));
  }

  logout(redirect = true) {
    localStorage.removeItem(TOKEN_KEY);
    localStorage.removeItem(USER_KEY);
    this.token.set(null);
    this.user.set(null);
    if (redirect) this.router.navigateByUrl('/');
  }

  private apply(r: AuthResponse) {
    localStorage.setItem(TOKEN_KEY, r.token);
    localStorage.setItem(USER_KEY, JSON.stringify(r.user));
    this.token.set(r.token);
    this.user.set(r.user);
  }
}

function readUser(): MeDto | null {
  try {
    const raw = localStorage.getItem(USER_KEY);
    return raw ? (JSON.parse(raw) as MeDto) : null;
  } catch {
    return null;
  }
}
