import { Injectable, signal } from '@angular/core';

export interface ShoppingItem {
  key: string;
  name: string;
  amount: string;
  ingredientId?: number | null;
  recipe: string;
  done: boolean;
}

const KEY = 'tastyhub.shopping';

/** Lista de cumpărături (locală, pe dispozitiv), generată din ingredientele lipsă ale unei rețete. */
@Injectable({ providedIn: 'root' })
export class ShoppingStore {
  readonly items = signal<ShoppingItem[]>(read());

  addMany(items: Omit<ShoppingItem, 'done' | 'key'>[]) {
    const cur = this.items();
    const next = [...cur];
    let added = 0;
    for (const i of items) {
      const key = `${i.ingredientId ?? i.name}|${i.recipe}`;
      if (next.some((x) => x.key === key)) continue;
      next.push({ ...i, key, done: false });
      added++;
    }
    this.save(next);
    return added;
  }

  toggle(key: string) { this.save(this.items().map((i) => (i.key === key ? { ...i, done: !i.done } : i))); }
  remove(key: string) { this.save(this.items().filter((i) => i.key !== key)); }
  clearDone() { this.save(this.items().filter((i) => !i.done)); }
  clear() { this.save([]); }

  asText() {
    return this.items().filter((i) => !i.done).map((i) => `• ${i.name}${i.amount ? ' — ' + i.amount : ''}`).join('\n');
  }

  private save(list: ShoppingItem[]) {
    this.items.set(list);
    localStorage.setItem(KEY, JSON.stringify(list));
  }
}

function read(): ShoppingItem[] {
  try { return JSON.parse(localStorage.getItem(KEY) ?? '[]'); } catch { return []; }
}
