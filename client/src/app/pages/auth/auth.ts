import { Component, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatTabsModule } from '@angular/material/tabs';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatIconModule } from '@angular/material/icon';
import { Api } from '../../api/api';
import { apiAuthForgotPasswordPost } from '../../api/functions';
import { AuthStore } from '../../core/auth.store';
import { PantryStore } from '../../core/pantry.store';
import { Ui } from '../../core/ui.service';
import { applyServerErrors, parseError } from '../../core/errors';
import { V } from '../../core/validators';
import { errorOf } from '../../shared/field-error';
import { CountPipe } from '../../shared/count.pipe';

/** E9 Autentificare / Înregistrare (cu acord GDPR) / Am uitat parola. */
@Component({
  selector: 'app-auth',
  imports: [RouterLink, ReactiveFormsModule, MatTabsModule, MatFormFieldModule, MatInputModule, MatButtonModule, MatCheckboxModule, MatIconModule, CountPipe],
  template: `
    <div class="page narrow">
      <div class="panel box">
        <h1 class="center">Bine ai venit în TastyHUB</h1>
        @if (expirat()) { <div class="info-box">Sesiunea a expirat. Te rugăm să te conectezi din nou.</div> }
        <mat-tab-group [selectedIndex]="tabIndex()" (selectedIndexChange)="tabIndex.set($event); formError.set(null)" mat-stretch-tabs>
          <mat-tab label="Intră în cont">
            @if (!forgotMode()) {
              <form [formGroup]="login" (ngSubmit)="doLogin()" class="stack form" novalidate>
                @if (formError()) { <div class="form-error" role="alert" data-test="auth-error">{{ formError() }}</div> }
                <mat-form-field>
                  <mat-label>Email</mat-label>
                  <input matInput type="email" formControlName="email" autocomplete="email" data-test="login-email">
                  <mat-error>{{ err(login.controls.email) }}</mat-error>
                </mat-form-field>
                <mat-form-field>
                  <mat-label>Parolă</mat-label>
                  <input matInput [type]="showPass() ? 'text' : 'password'" formControlName="password" autocomplete="current-password" data-test="login-password">
                  <button mat-icon-button matSuffix type="button" (click)="showPass.set(!showPass())" [attr.aria-label]="showPass() ? 'Ascunde parola' : 'Arată parola'">
                    <mat-icon>{{ showPass() ? 'visibility_off' : 'visibility' }}</mat-icon></button>
                  <mat-error>{{ err(login.controls.password) }}</mat-error>
                </mat-form-field>
                <button mat-flat-button class="big" type="submit" [disabled]="busy()" data-test="login-submit">Intră în cont</button>
                <button mat-button type="button" (click)="forgotMode.set(true); formError.set(null)" data-test="forgot-link">Am uitat parola</button>
              </form>
            } @else {
              <form [formGroup]="forgot" (ngSubmit)="doForgot()" class="stack form" novalidate>
                <p>Introdu emailul contului. Îți trimitem un link pentru resetarea parolei.</p>
                @if (formError()) { <div class="form-error" role="alert">{{ formError() }}</div> }
                @if (forgotDone(); as msg) {
                  <div class="info-box" data-test="forgot-done">{{ msg }}
                    @if (devLink()) { <div class="small">Mod dezvoltare (fără server de email): <a [href]="devLink()">deschide linkul de resetare</a></div> }
                  </div>
                }
                <mat-form-field>
                  <mat-label>Email</mat-label>
                  <input matInput type="email" formControlName="email" autocomplete="email">
                  <mat-error>{{ err(forgot.controls.email) }}</mat-error>
                </mat-form-field>
                <button mat-flat-button class="big" type="submit" [disabled]="busy()">Trimite linkul</button>
                <button mat-button type="button" (click)="forgotMode.set(false); forgotDone.set(null)">Înapoi la autentificare</button>
              </form>
            }
          </mat-tab>
          <mat-tab label="Creează cont">
            <form [formGroup]="reg" (ngSubmit)="doRegister()" class="stack form" novalidate>
              @if (formError()) { <div class="form-error" role="alert" data-test="register-error">{{ formError() }}</div> }
              @if (pantry.localIds().length) {
                <div class="info-box small">@if (pantry.localIds().length === 1) { Ingredientul din cămara temporară va fi mutat în contul tău. } @else { Cele {{ pantry.localIds().length | count:'ingredient':'ingrediente' }} din cămara temporară vor fi mutate în contul tău. }</div>
              }
              <mat-form-field>
                <mat-label>Nume afișat</mat-label>
                <input matInput formControlName="displayName" autocomplete="nickname" data-test="register-name">
                <mat-hint>Așa te vor vedea ceilalți bucătari.</mat-hint>
                <mat-error>{{ err(reg.controls.displayName) }}</mat-error>
              </mat-form-field>
              <mat-form-field>
                <mat-label>Email</mat-label>
                <input matInput type="email" formControlName="email" autocomplete="email" data-test="register-email">
                <mat-error>{{ err(reg.controls.email) }}</mat-error>
              </mat-form-field>
              <mat-form-field>
                <mat-label>Parolă</mat-label>
                <input matInput [type]="showPass() ? 'text' : 'password'" formControlName="password" autocomplete="new-password" data-test="register-password">
                <button mat-icon-button matSuffix type="button" (click)="showPass.set(!showPass())" aria-label="Arată parola">
                  <mat-icon>{{ showPass() ? 'visibility_off' : 'visibility' }}</mat-icon></button>
                <mat-hint>Cel puțin 8 caractere, cu cel puțin o literă și o cifră.</mat-hint>
                <mat-error>{{ err(reg.controls.password) }}</mat-error>
              </mat-form-field>
              <mat-checkbox formControlName="gdprConsent" data-test="register-gdpr">
                Sunt de acord cu prelucrarea datelor personale (email, nume afișat, activitate) în scopul funcționării contului.
                Îmi pot șterge oricând contul din Profil → Setări.
              </mat-checkbox>
              @if (reg.controls.gdprConsent.touched && err(reg.controls.gdprConsent)) {
                <div class="field-error gdpr" role="alert">{{ err(reg.controls.gdprConsent) }}</div>
              }
              <button mat-flat-button class="big" type="submit" [disabled]="busy()" data-test="register-submit">Creează cont</button>
            </form>
          </mat-tab>
        </mat-tab-group>
      </div>
      <p class="muted small center">Poți căuta rețete și folosi cămara și fără cont. <a routerLink="/">Înapoi la pagina principală</a></p>
    </div>
  `,
  styles: `
    .box { max-width: 480px; margin: 16px auto; }
    .form { padding-top: 16px; }
    .gdpr { margin-top: 0; }
  `
})
export class AuthPage {
  returnUrl = input<string | undefined>();
  tab = input<string | undefined>();
  private fb = inject(FormBuilder).nonNullable;
  private auth = inject(AuthStore);
  private router = inject(Router);
  private api = inject(Api);
  private ui = inject(Ui);
  pantry = inject(PantryStore);

  tabIndex = signal(0);
  expirat = signal(false);
  forgotMode = signal(false);
  forgotDone = signal<string | null>(null);
  devLink = signal<string | null>(null);
  busy = signal(false);
  showPass = signal(false);
  formError = signal<string | null>(null);
  err = errorOf;

  login = this.fb.group({
    email: ['', V.email()],
    password: ['', V.required('Parola este obligatorie.')]
  });

  forgot = this.fb.group({ email: ['', V.email()] });

  reg = this.fb.group({
    displayName: ['', [V.required('Numele afișat este obligatoriu.'),
      V.length(2, 40, 'Numele afișat trebuie să aibă cel puțin 2 caractere.', 'Numele afișat poate avea cel mult 40 de caractere.')]],
    email: ['', V.email()],
    password: ['', V.password()],
    gdprConsent: [false, V.mustBeTrue('Trebuie să fii de acord cu prelucrarea datelor personale pentru a-ți crea un cont.')]
  });

  ngOnInit() {
    if (this.tab() === 'inregistrare') this.tabIndex.set(1);
    this.expirat.set(new URLSearchParams(location.search).has('expirat'));
    if (this.auth.isLoggedIn()) this.go();
  }

  private go() {
    const url = this.returnUrl();
    const safe = url && url.startsWith('/') && !url.startsWith('//') && !url.startsWith('/autentificare') ? url : '/';
    void this.router.navigateByUrl(safe);
  }

  async doLogin() {
    this.formError.set(null);
    this.login.markAllAsTouched();
    if (this.login.invalid) return;
    this.busy.set(true);
    try {
      const v = this.login.getRawValue();
      const r = await this.auth.login(v.email.trim(), v.password);
      this.ui.ok(`Bine ai revenit, ${r.user.displayName}!`);
      this.go();
    } catch (e) {
      const er = parseError(e);
      const rest = applyServerErrors(this.login, er.fieldErrors);
      this.formError.set(rest[0] ?? er.message);
    } finally {
      this.busy.set(false);
    }
  }

  async doRegister() {
    this.formError.set(null);
    this.reg.markAllAsTouched();
    if (this.reg.invalid) return;
    this.busy.set(true);
    try {
      const v = this.reg.getRawValue();
      const r = await this.auth.register(v.email.trim(), v.password, v.displayName.trim(), v.gdprConsent, this.pantry.localIds());
      localStorage.removeItem('tastyhub.pantry');
      this.ui.ok(`Bun venit în TastyHUB, ${r.user.displayName}!`);
      this.go();
    } catch (e) {
      const er = parseError(e);
      const rest = applyServerErrors(this.reg, er.fieldErrors);
      this.formError.set(Object.keys(er.fieldErrors).length && !rest.length ? null : rest[0] ?? er.message);
    } finally {
      this.busy.set(false);
    }
  }

  async doForgot() {
    this.formError.set(null);
    this.forgot.markAllAsTouched();
    if (this.forgot.invalid) return;
    this.busy.set(true);
    try {
      const r = await this.api.invoke(apiAuthForgotPasswordPost, { body: { email: this.forgot.getRawValue().email.trim() } });
      this.forgotDone.set(r.message);
      if (r.devResetLink) {
        try { const u = new URL(r.devResetLink); this.devLink.set(u.pathname + u.search); } catch { this.devLink.set(r.devResetLink); }
      }
    } catch (e) {
      this.formError.set(parseError(e).message);
    } finally {
      this.busy.set(false);
    }
  }
}
