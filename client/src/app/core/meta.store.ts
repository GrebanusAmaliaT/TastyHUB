import { Injectable, computed, inject, signal } from '@angular/core';
import { Api } from '../api/api';
import { apiIngredientsGet, apiMetaGet } from '../api/functions';
import { IngredientDto, LevelDto, MetaDto, OptionDto } from '../api/models';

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

  // ---- Reguli și etichete venite de la server (nimic duplicat în client) ----
  readonly difficulties = computed<OptionDto[]>(() => this.meta()?.difficulties ?? []);
  readonly costs = computed<OptionDto[]>(() => this.meta()?.costs ?? []);
  readonly levels = computed<LevelDto[]>(() => this.meta()?.levels ?? []);
  /** Pragul de potrivire (%) pentru bonusul anti-risipă; null până se încarcă meta. */
  readonly antiWastePercent = computed(() => this.meta()?.antiWasteMinPercent ?? null);

  difficultyLabel(v: number | null | undefined) { return this.difficulties().find((o) => o.value === v)?.label ?? ''; }
  costLabel(v: number | null | undefined) { return this.costs().find((o) => o.value === v)?.label ?? ''; }
  level(index: number | null | undefined): LevelDto | undefined { return this.levels().find((l) => l.index === index); }
  firstLevel() { return this.levels()[0]; }
  topLevel() { const l = this.levels(); return l[l.length - 1]; }
  publicCollectionsLevel() { return this.level(this.meta()?.publicCollectionsMinLevel); }
  themeProposalLevel() { return this.level(this.meta()?.themeProposalMinLevel); }
  canMakePublicCollections(userLevel: number | null | undefined) {
    const min = this.meta()?.publicCollectionsMinLevel;
    return min != null && (userLevel ?? -1) >= min;
  }
  isAntiWaste(matchPercent: number | null | undefined) {
    const min = this.antiWastePercent();
    return min != null && matchPercent != null && matchPercent >= min;
  }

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
