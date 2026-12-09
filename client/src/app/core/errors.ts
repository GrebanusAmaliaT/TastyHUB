import { HttpErrorResponse } from '@angular/common/http';
import { AbstractControl, FormGroup } from '@angular/forms';

export interface ApiError {
  status: number;
  message: string;
  fieldErrors: Record<string, string[]>;
}

/** Transformă un răspuns de eroare (ProblemDetails) într-un mesaj în română și erori pe câmpuri. */
export function parseError(err: unknown): ApiError {
  if (err instanceof HttpErrorResponse) {
    let body: any = err.error;
    if (typeof body === 'string') {
      try { body = JSON.parse(body); } catch { /* text simplu */ }
    }
    const fieldErrors: Record<string, string[]> = body?.errors ?? {};
    let message: string = body?.detail || body?.title || '';
    if (err.status === 0) message = 'Serverul nu răspunde. Verifică conexiunea și încearcă din nou.';
    else if (!message) message = err.status === 403 ? 'Nu ai drepturi pentru această acțiune.'
      : err.status === 404 ? 'Nu am găsit ce căutai.' : 'A apărut o eroare. Încearcă din nou.';
    if (Object.keys(fieldErrors).length && (!body?.detail)) {
      message = body?.title || 'Verifică datele introduse.';
    }
    return { status: err.status, message, fieldErrors };
  }
  return { status: -1, message: 'A apărut o eroare neașteptată.', fieldErrors: {} };
}

/**
 * Pune erorile primite de la server lângă câmpurile corespunzătoare din formular
 * (cheile sunt în camelCase, ex. „email”, „ingredients[0].quantity”).
 * Întoarce erorile care nu au putut fi atașate niciunui câmp.
 */
export function applyServerErrors(form: FormGroup, fieldErrors: Record<string, string[]>): string[] {
  const rest: string[] = [];
  for (const [key, msgs] of Object.entries(fieldErrors)) {
    const path = key.replace(/\[(\d+)\]/g, '.$1');
    const ctrl: AbstractControl | null = form.get(path) ?? form.get(path.split('.')[0]);
    if (ctrl) {
      ctrl.setErrors({ ...(ctrl.errors ?? {}), server: msgs[0] });
      ctrl.markAsTouched();
    } else {
      rest.push(...msgs);
    }
  }
  return rest;
}
