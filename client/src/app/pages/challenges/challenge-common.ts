import { DestroyRef, inject, signal } from '@angular/core';

/** Semnal cu ora curentă, actualizat periodic (pentru numărătoarea inversă). */
export function injectNow(intervalMs = 1000) {
  const now = signal(Date.now());
  const t = setInterval(() => now.set(Date.now()), intervalMs);
  inject(DestroyRef).onDestroy(() => clearInterval(t));
  return now;
}

export const PHASE_CLASS: Record<string, string> = {
  Active: 'green', Scheduled: 'gold', Judging: 'gold', Closed: '', Cancelled: 'red', Draft: ''
};

export const RULE_TYPES = [
  { value: 'MaxMinutes', label: 'Timp maxim de preparare', icon: 'timer' },
  { value: 'MaxMainIngredients', label: 'Număr maxim de ingrediente principale', icon: 'format_list_numbered' },
  { value: 'Category', label: 'O anumită categorie', icon: 'category' },
  { value: 'Fasting', label: 'Doar rețete de post', icon: 'spa' },
  { value: 'NewRecipesOnly', label: 'Doar rețete publicate în timpul provocării', icon: 'fiber_new' }
];

export const RULE_ICON: Record<string, string> = Object.fromEntries(RULE_TYPES.map((r) => [r.value, r.icon]));

export function formatDate(iso: string): string {
  return new Date(iso).toLocaleString('ro-RO', { day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit' });
}
