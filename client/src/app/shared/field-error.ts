import { Component, input } from '@angular/core';
import { AbstractControl } from '@angular/forms';

/** Afișează mesajul de validare (client sau server) lângă câmp. */
@Component({
  selector: 'app-field-error',
  template: `@if (message(); as m) { <div class="field-error" role="alert">{{ m }}</div> }`
})
export class FieldError {
  control = input<AbstractControl | null>(null);
  always = input(false);
  message() {
    const c = this.control();
    if (!c || !c.errors || (!c.touched && !c.dirty && !this.always())) return null;
    return c.errors['server'] ?? c.errors['msg'] ?? null;
  }
}

/** Mesajul primei erori a unui control (pentru <mat-error>). */
export function errorOf(c: AbstractControl | null | undefined): string | null {
  if (!c?.errors) return null;
  return c.errors['server'] ?? c.errors['msg'] ?? null;
}
