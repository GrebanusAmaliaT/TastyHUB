import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

/**
 * Validatori care oglindesc regulile FluentValidation de pe server (aceleași mesaje în română).
 * Fiecare validator întoarce { msg: '...' } — componenta <app-field-error> afișează mesajul lângă câmp.
 */
const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

function err(msg: string): ValidationErrors {
  return { msg };
}

export const V = {
  required: (msg: string): ValidatorFn => (c) =>
    c.value === null || c.value === undefined || (typeof c.value === 'string' && !c.value.trim()) ? err(msg) : null,

  email: (): ValidatorFn => (c) => {
    const v = (c.value ?? '').trim();
    if (!v) return err('Emailul este obligatoriu.');
    if (!EMAIL_RE.test(v)) return err('Introdu o adresă de email validă.');
    if (v.length > 120) return err('Emailul poate avea cel mult 120 de caractere.');
    return null;
  },

  password: (): ValidatorFn => (c) => {
    const v: string = c.value ?? '';
    return v.length >= 8 && /\p{L}/u.test(v) && /\d/.test(v)
      ? null
      : err('Parola trebuie să aibă cel puțin 8 caractere, dintre care cel puțin o literă și o cifră.');
  },

  length: (min: number, max: number, minMsg: string, maxMsg: string): ValidatorFn => (c) => {
    const v = (c.value ?? '').toString().trim();
    if (v.length && v.length < min) return err(minMsg);
    if (v.length > max) return err(maxMsg);
    return null;
  },

  maxLength: (max: number, msg: string): ValidatorFn => (c) => ((c.value ?? '').toString().length > max ? err(msg) : null),

  range: (min: number, max: number, msg: string): ValidatorFn => (c) => {
    const v = Number(c.value);
    return c.value === null || c.value === '' || isNaN(v) || v < min || v > max ? err(msg) : null;
  },

  positive: (msg: string, max = 10000, maxMsg = 'Cantitatea este prea mare.'): ValidatorFn => (c) => {
    const v = Number(c.value);
    if (c.value === null || c.value === '' || isNaN(v) || v <= 0) return err(msg);
    if (v > max) return err(maxMsg);
    return null;
  },

  mustBeTrue: (msg: string): ValidatorFn => (c) => (c.value === true ? null : err(msg)),

  url: (msg = 'Linkul trebuie să înceapă cu http:// sau https://.'): ValidatorFn => (c) => {
    const v = (c.value ?? '').trim();
    return !v || /^https?:\/\/\S+$/i.test(v) ? null : err(msg);
  },

  sameAs: (other: string, msg: string): ValidatorFn => (c: AbstractControl) => {
    const o = c.parent?.get(other)?.value;
    return c.value === o ? null : err(msg);
  }
};

export const RecipeLimits = { maxIngredients: 40, maxSteps: 30 };
