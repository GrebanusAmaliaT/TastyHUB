import { Injectable, inject, signal } from '@angular/core';
import { Api } from '../api/api';
import { apiIngredientsGet, apiMetaGet } from '../api/functions';
import { IngredientDto, MetaDto } from '../api/models';

/** Date de referință încărcate o singură dată: categorii, alergeni, unități, niveluri, dicționar de ingrediente. */
@Injectable({ providedIn: 'root' })
export class MetaStore {
  private api = inject(Api);
  readonly meta = signal<MetaDto | null>(null);
  readonly ingredients = signal<IngredientDto[]>([]);
  private metaP?: Promise<MetaDto>;
  private ingP?: Promise<IngredientDto[]>;
  private byId = new Map<number, IngredientDto>();

  loadMeta(): Promise<MetaDto> {
    this.metaP ??= this.api.invoke(apiMetaGet).then((m) => { this.meta.set(m); return m; })
      .catch((e) => { this.metaP = undefined; throw e; });
    return this.metaP;
  }

  loadIngredients(): Promise<IngredientDto[]> {
    this.ingP ??= this.api.invoke(apiIngredientsGet).then((list) => {
      this.ingredients.set(list);
      this.byId = new Map(list.map((i) => [i.id, i]));
      return list;
    }).catch((e) => { this.ingP = undefined; throw e; });
    return this.ingP;
  }

  ingredient(id: number) { return this.byId.get(id); }

  /** H' = H ∪ strămoșii lui H ∪ ingredientele de bază (secțiunea 3.6). */
  expandPantry(ids: number[]): Set<number> {
    const set = new Set<number>();
    for (const id of ids) {
      let cur: number | null | undefined = id;
      let guard = 0;
      while (cur != null && !set.has(cur) && guard++ < 20) {
        set.add(cur);
        cur = this.byId.get(cur)?.parentId;
      }
    }
    for (const b of this.meta()?.basicIngredientIds ?? []) set.add(b);
    return set;
  }

  invalidateIngredients() { this.ingP = undefined; }
}
