import { Component, computed, inject, input } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { RecipeCardDto } from '../api/models';
import { AuthStore } from '../core/auth.store';
import { minutes, recipeLink } from '../core/format';
import { MetaStore } from '../core/meta.store';

@Component({
  selector: 'app-recipe-card',
  imports: [RouterLink, DecimalPipe, MatIconModule],
  template: `
    @let r = recipe();
    <a class="card" [routerLink]="link()" [attr.data-test]="'recipe-card-' + r.id">
      <div class="photo" [class.placeholder]="!r.photoUrl" [style.background]="r.photoUrl ? null : look().bg">
        @if (r.photoUrl) { <img [src]="r.photoUrl" [alt]="r.title" loading="lazy"> }
        @else { <mat-icon [style.color]="look().fg">{{ look().icon }}</mat-icon> }
        @if (r.matchPercent != null) {
          <span class="match" [class.complete]="r.missingCount === 0" data-test="match-percent">{{ r.matchPercent }}%</span>
        }
        @if (badge()) { <span class="ribbon">{{ badge() }}</span> }
      </div>
      <div class="body">
        <div class="title">{{ r.title }}</div>
        <div class="meta">
          <span><mat-icon inline>schedule</mat-icon> {{ time() }}</span>
          <span>{{ diff() }}</span>
          <span>{{ cost() }}</span>
          @if (r.ratingCount > 0) { <span><mat-icon inline class="star">star</mat-icon> {{ r.avgRating | number:'1.1-1' }}</span> }
        </div>
        @if (r.missing != null) {
          @if (r.missing.length === 0) {
            <div class="have ok">Ai toate ingredientele principale</div>
          } @else {
            <div class="missing" data-test="missing">
              Îți {{ r.missing.length === 1 ? 'lipsește' : 'lipsesc' }}: <strong>{{ r.missing.join(', ') }}</strong>
            </div>
          }
        }
        <div class="author muted small">
          de {{ r.author.displayName }}
          @if (!simple()) { · {{ r.author.levelName }} }
          @if (r.author.isInfluencer) { <mat-icon inline class="verified" title="Influencer">verified</mat-icon> }
        </div>
      </div>
    </a>
  `,
  styles: `
    :host { display: block; }
    .card { display: flex; flex-direction: column; height: 100%; background: var(--th-surface); border-radius: var(--th-radius);
      overflow: hidden; text-decoration: none; color: inherit; box-shadow: var(--th-shadow-1); transition: box-shadow .15s; }
    .card:hover { box-shadow: var(--th-shadow-2); }
    .photo { position: relative; aspect-ratio: 16 / 10; background: var(--th-surface-3); display: flex; align-items: center; justify-content: center; }
    .photo img { width: 100%; height: 100%; object-fit: cover; }
    .photo.placeholder { aspect-ratio: 16 / 7; }
    .photo mat-icon { font-size: 44px; width: 44px; height: 44px; color: var(--th-placeholder-icon); }
    .match { position: absolute; top: 8px; right: 8px; background: var(--th-warning); color: var(--th-on-primary); font-weight: 700; border-radius: 999px; padding: 4px 10px; white-space: nowrap; }
    /* nu „.full”: clasa globală .full din styles.scss pune width: 100% și ascundea „10” din „100%” */
    .match.complete { background: var(--th-success); }
    .ribbon { position: absolute; top: 8px; left: 8px; background: var(--th-accent); color: var(--th-on-accent); border-radius: 6px; padding: 2px 8px; font-size: .75rem; font-weight: 700; }
    .body { padding: 12px 14px; display: flex; flex-direction: column; gap: 6px; flex: 1; }
    .title { font-weight: 600; font-size: 1.05rem; }
    .meta { display: flex; flex-wrap: wrap; gap: 10px; font-size: .85rem; color: var(--th-muted); }
    .star { color: var(--th-star); }
    .missing { font-size: .85rem; color: var(--th-danger); }
    .have { font-size: .85rem; }
    .author { margin-top: auto; }
    .verified { color: var(--th-info); }
  `
})
export class RecipeCard {
  recipe = input.required<RecipeCardDto>();
  badge = input<string | null>(null);
  private auth = inject(AuthStore);
  simple = this.auth.simpleMode;
  link = computed(() => recipeLink(this.recipe()));
  time = computed(() => minutes(this.recipe().prepMinutes));
  private meta = inject(MetaStore);
  diff = computed(() => this.meta.difficultyLabel(this.recipe().difficulty));
  cost = computed(() => this.meta.costLabel(this.recipe().costLevel));
  look = computed(() => categoryLook(this.recipe().categoryName));
}

const LOOKS: [RegExp, string, string, string][] = [
  [/mic dejun/i, 'egg_alt', 'var(--th-cat-breakfast-bg)', 'var(--th-cat-breakfast-fg)'],
  [/sup|ciorb/i, 'soup_kitchen', 'var(--th-cat-soup-bg)', 'var(--th-cat-soup-fg)'],
  [/carne/i, 'kebab_dining', 'var(--th-cat-meat-bg)', 'var(--th-cat-meat-fg)'],
  [/pește|peste|fructe de mare/i, 'set_meal', 'var(--th-cat-fish-bg)', 'var(--th-cat-fish-fg)'],
  [/vegetarian|post/i, 'spa', 'var(--th-cat-veggie-bg)', 'var(--th-cat-veggie-fg)'],
  [/paste|orez|cereale/i, 'ramen_dining', 'var(--th-cat-grains-bg)', 'var(--th-cat-grains-fg)'],
  [/salat/i, 'grass', 'var(--th-cat-salad-bg)', 'var(--th-cat-salad-fg)'],
  [/aperitiv|gustări|gustari/i, 'tapas', 'var(--th-cat-appetizer-bg)', 'var(--th-cat-appetizer-fg)'],
  [/desert/i, 'cake', 'var(--th-cat-dessert-bg)', 'var(--th-cat-dessert-fg)']
];

/** Ilustrație simplă (iconiță + culoare) pentru rețetele fără fotografie, după categorie. */
export function categoryLook(category: string | null | undefined) {
  const m = LOOKS.find(([re]) => re.test(category ?? ''));
  return m ? { icon: m[1], bg: m[2], fg: m[3] } : { icon: 'restaurant', bg: 'var(--th-cat-default-bg)', fg: 'var(--th-cat-default-fg)' };
}
