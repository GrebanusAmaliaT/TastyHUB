import { Component, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { Api } from '../../api/api';
import { apiAuthResetPasswordPost } from '../../api/functions';
import { Ui } from '../../core/ui.service';
import { applyServerErrors, parseError } from '../../core/errors';
import { V } from '../../core/validators';
import { errorOf } from '../../shared/field-error';

/** Resetarea parolei din linkul primit pe email (/resetare-parola?email=...&token=...). */
@Component({
  selector: 'app-reset-password',
  imports: [RouterLink, ReactiveFormsModule, MatFormFieldModule, MatInputModule, MatButtonModule],
  template: `
    <div class="page narrow">
      <div class="panel box">
        <h1>Alege o parolă nouă</h1>
        @if (!email() || !token()) {
          <div class="form-error">Linkul de resetare este invalid sau incomplet. <a routerLink="/autentificare">Cere un link nou</a>.</div>
        } @else {
          <p class="muted">Cont: <strong>{{ email() }}</strong></p>
          <form [formGroup]="form" (ngSubmit)="submit()" class="stack" novalidate>
            @if (formError()) { <div class="form-error" role="alert">{{ formError() }}</div> }
            <mat-form-field>
              <mat-label>Parola nouă</mat-label>
              <input matInput type="password" formControlName="newPassword" autocomplete="new-password">
              <mat-hint>Cel puțin 8 caractere, cu cel puțin o literă și o cifră.</mat-hint>
              <mat-error>{{ err(form.controls.newPassword) }}</mat-error>
            </mat-form-field>
            <mat-form-field>
              <mat-label>Confirmă parola</mat-label>
              <input matInput type="password" formControlName="confirm" autocomplete="new-password">
              <mat-error>{{ err(form.controls.confirm) }}</mat-error>
            </mat-form-field>
            <button mat-flat-button class="big" type="submit" [disabled]="busy()">Salvează parola</button>
          </form>
        }
      </div>
    </div>
  `,
  styles: `.box { max-width: 480px; margin: 16px auto; }`
})
export class ResetPasswordPage {
  email = input<string | undefined>();
  token = input<string | undefined>();
  private api = inject(Api);
  private router = inject(Router);
  private ui = inject(Ui);
  busy = signal(false);
  formError = signal<string | null>(null);
  err = errorOf;
  form = inject(FormBuilder).nonNullable.group({
    newPassword: ['', V.password()],
    confirm: ['', V.sameAs('newPassword', 'Parolele nu coincid.')]
  });

  async submit() {
    this.formError.set(null);
    this.form.controls.confirm.updateValueAndValidity();
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    this.busy.set(true);
    try {
      await this.api.invoke(apiAuthResetPasswordPost, { body: { email: this.email()!, token: this.token()!, newPassword: this.form.getRawValue().newPassword } });
      this.ui.ok('Parola a fost schimbată. Te poți conecta cu parola nouă.');
      void this.router.navigateByUrl('/autentificare');
    } catch (e) {
      const er = parseError(e);
      const rest = applyServerErrors(this.form, er.fieldErrors);
      this.formError.set(rest[0] ?? er.message);
    } finally {
      this.busy.set(false);
    }
  }
}
