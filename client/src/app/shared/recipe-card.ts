import { Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { RecipeCardDto } from '../api/models';
import { AuthStore } from '../core/auth.store';
import { COST, DIFFICULTY, minutes, recipeLink } from '../core/format';

@Component({
  selector: 'app-recipe-card',
  imports: [RouterLink, MatIconModule],
  template: `
    @let r = recipe();
    <a class="card" [routerLink]="link()" [attr.data-test]="'recipe-card-' + r.id">
      <div class="photo" [class.placeholder]="!r.photoUrl" [style.background]="r.photoUrl ? null : look().bg">
        @if (r.photoUrl) { <img [src]="r.photoUrl" [alt]="r.title" loading="lazy"> }
        @else { <mat-icon [style.color]="look().fg">{{ look().icon }}</mat-icon> }
        @if (r.matchPercent != null) {
          <span class="match" [class.full]="r.missingCount === 0" data-test="match-percent">{{ r.matchPercent }}%</span>
        }
        @if (badge()) { <span class="ribbon">{{ badge() }}</span> }
      </div>
      <div class="body">
        <div class="title">{{ r.title }}</div>
        <div class="meta">
          <span><mat-icon inline>schedule</mat-icon> {{ time() }}</span>
          <span>{{ diff() }}</span>
          <span>{{ cost() }}</span>
          @if (r.ratingCount > 0) { <span><mat-icon inline class="star">star</mat-icon> {{ r.avgRating.toFixed(1) }}</span> }
        </div>
        @if (r.missing != null) {
          @if (r.missing.length === 0) {
            <div class="have ok">Ai toate ingredientele principale</div>
          } @else {
            <div class="missing" data-test="missing">
              Îți lipsește: <strong>{{ r.missing.join(', ') }}</strong>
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
    .card { display: flex; flex-direction: column; height: 100%; background: #fff; border-radius: var(--th-card-radius);
      overflow: hidden; text-decoration: none; color: inherit; box-shadow: 0 1px 3px rgba(0,0,0,.1); transition: box-shadow .15s; }
    .card:hover { box-shadow: 0 4px 14px rgba(0,0,0,.14); }
    .photo { position: relative; aspect-ratio: 16 / 10; background: #f3e5dc; display: flex; align-items: center; justify-content: center; }
    .photo img { width: 100%; height: 100%; object-fit: cover; }
    .photo.placeholder { aspect-ratio: 16 / 7; }
    .photo mat-icon { font-size: 44px; width: 44px; height: 44px; color: #c79a85; }
    .match { position: absolute; top: 8px; right: 8px; background: #ff9800; color: #fff; font-weight: 700; border-radius: 999px; padding: 4px 10px; }
    .match.full { background: #2e7d32; }
    .ribbon { position: absolute; top: 8px; left: 8px; background: #6d5200; color: #fff; border-radius: 6px; padding: 2px 8px; font-size: .75rem; }
    .body { padding: 12px 14px; display: flex; flex-direction: column; gap: 6px; flex: 1; }
    .title { font-weight: 600; font-size: 1.05rem; }
    .meta { display: flex; flex-wrap: wrap; gap: 10px; font-size: .85rem; color: var(--th-muted); }
    .star { color: #f9a825; }
    .missing { font-size: .85rem; color: #8a1c1c; }
    .have { font-size: .85rem; }
    .author { margin-top: auto; }
    .verified { color: #1976d2; }
  `
})
export class RecipeCard {
  recipe = input.required<RecipeCardDto>();
  badge = input<string | null>(null);
  private auth = inject(AuthStore);
  simple = this.auth.simpleMode;
  link = computed(() => recipeLink(this.recipe()));
  time = computed(() => minutes(this.recipe().prepMinutes));
  diff = computed(() => DIFFICULTY[this.recipe().difficulty] ?? '');
  cost = computed(() => COST[this.recipe().costLevel] ?? '');
  look = computed(() => categoryLook(this.recipe().categoryName));
}

const LOOKS: [RegExp, string, string, string][] = [
  [/mic dejun/i, 'egg_alt', '#fff1cc', '#c58b00'],
  [/sup|ciorb/i, 'soup_kitchen', '#fde3d3', '#c4572a'],
  [/carne/i, 'kebab_dining', '#f9d9d4', '#a53a2a'],
  [/pește|peste|fructe de mare/i, 'set_meal', '#d8ecf6', '#2f6f95'],
  [/vegetarian|post/i, 'spa', '#dff1dc', '#3c7d32'],
  [/paste|orez|cereale/i, 'ramen_dining', '#f6ead2', '#9a6a1c'],
  [/salat/i, 'grass', '#e3f4d7', '#4d8a2a'],
  [/aperitiv|gustări|gustari/i, 'tapas', '#efe2f5', '#7a4a91'],
  [/desert/i, 'cake', '#fbe0ea', '#b04a72']
];

/** Ilustrație simplă (iconiță + culoare) pentru rețetele fără fotografie, după categorie. */
export function categoryLook(category: string | null | undefined) {
  const m = LOOKS.find(([re]) => re.test(category ?? ''));
  return m ? { icon: m[1], bg: m[2], fg: m[3] } : { icon: 'restaurant', bg: '#f3e5dc', fg: '#c79a85' };
}
