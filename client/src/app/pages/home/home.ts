import { Component, OnDestroy, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatChipsModule } from '@angular/material/chips';
import { Api } from '../../api/api';
import { apiHomeGet } from '../../api/functions';
import { HomeDto, IngredientDto } from '../../api/models';
import { AuthStore } from '../../core/auth.store';
import { PantryStore } from '../../core/pantry.store';
import { MetaStore } from '../../core/meta.store';
import { countdown } from '../../core/format';
import { RecipeCard } from '../../shared/recipe-card';
import { IngredientPicker } from '../../shared/ingredient-picker';
import { CountPipe } from '../../shared/count.pipe';

/** E1 Acasă: căutarea „Ce pot găti?”, provocarea activă, rețeta săptămânii, rețete populare. */
@Component({
  selector: 'app-home',
  imports: [RouterLink, MatButtonModule, MatIconModule, MatChipsModule, RecipeCard, IngredientPicker, CountPipe],
  template: `
    <section class="hero">
      <div class="page">
        <h1>Ce pot găti din ce am în cămară?</h1>
        <p class="lead">Adaugă ingredientele pe care le ai și îți arătăm rețetele pe care le poți face acum — fără drumuri la magazin, fără risipă.</p>
        <div class="search-box panel">
          <app-ingredient-picker label="Ce ingrediente ai? (ex.: ouă, roșii, ceapă)" [exclude]="pantry.ids()"
                                 (picked)="add($event)" testId="home-ingredient-input" />
          @if (pantry.ids().length) {
            <mat-chip-set aria-label="Ingredientele tale">
              @for (id of pantry.ids(); track id) {
                <mat-chip (removed)="pantry.remove(id)" [attr.data-test]="'chip-' + name(id)">
                  {{ name(id) }}
                  <button matChipRemove [attr.aria-label]="'Scoate ' + name(id)"><mat-icon>cancel</mat-icon></button>
                </mat-chip>
              }
            </mat-chip-set>
          } @else {
            <p class="muted small">Sfat: ingredientele de bază (sare, piper, ulei, apă, zahăr) sunt considerate mereu disponibile.</p>
          }
          <div class="row actions">
            <button mat-flat-button class="big" (click)="search()" [disabled]="!pantry.ids().length" data-test="home-search">
              <mat-icon>restaurant_menu</mat-icon> Ce pot găti?
            </button>
            <a mat-button routerLink="/cauta" [queryParams]="{ sort: 'cooked', toate: 1 }">Răsfoiește toate rețetele</a>
          </div>
        </div>
      </div>
    </section>

    <div class="page">
      @if (home(); as h) {
        <div class="highlights">
          @if (!auth.simpleMode() && h.activeChallenge; as c) {
            <section class="col">
              <div class="label"><mat-icon>emoji_events</mat-icon> Provocarea săptămânii</div>
              <p class="muted small sub">organizată de {{ c.influencer.displayName }}</p>
              <a class="challenge" [routerLink]="['/provocari', c.id]" data-test="home-challenge">
                <div class="banner">
                  <span class="tag gold when"><mat-icon>schedule</mat-icon> Se încheie în {{ left(c.endsAt) }}</span>
                  <mat-icon class="trophy">emoji_events</mat-icon>
                </div>
                <div class="body">
                  <h3>{{ c.title }}</h3>
                  <p class="rule"><mat-icon>rule</mat-icon> {{ c.ruleText }}</p>
                  <div class="row small"><span class="tag">{{ c.participants | count:'rețetă înscrisă':'rețete înscrise' }}</span></div>
                  <span class="go">Vezi provocarea <mat-icon>arrow_forward</mat-icon></span>
                </div>
              </a>
            </section>
          }
          @if (h.weeklyRecipe; as w) {
            <section class="col weekly" data-test="home-weekly">
              <div class="label"><mat-icon>workspace_premium</mat-icon> Rețeta săptămânii</div>
              <p class="muted small sub">
                @if (h.weeklyRecipeChallenge && !auth.simpleMode()) { Câștigătoarea provocării „{{ h.weeklyRecipeChallenge }}” }
                @else { Aleasă de comunitate }
              </p>
              <app-recipe-card [recipe]="w" badge="Rețeta săptămânii" />
            </section>
          }
        </div>

        <div class="stats muted small">
          {{ h.recipeCount | count:'rețetă':'rețete' }} · {{ h.ingredientCount | count:'ingredient':'ingrediente' }} în dicționar · {{ h.cookedTotal | count:'preparare raportată':'preparări raportate' }}
        </div>

        <h2>Cele mai gătite rețete</h2>
        <div class="card-grid">
          @for (r of h.popular; track r.id) { <app-recipe-card [recipe]="r" /> }
        </div>
        @if (!auth.isLoggedIn()) {
          <div class="panel cta">
            <h2>Gătește, strânge puncte, câștigă insigne</h2>
            <p>Cu un cont gratuit îți salvezi cămara, marchezi rețetele gătite, participi la provocări și urci de la {{ meta.firstLevel()?.name }} la {{ meta.topLevel()?.name }}.</p>
            <a mat-flat-button routerLink="/autentificare" [queryParams]="{ tab: 'inregistrare' }">Creează cont</a>
          </div>
        }
      } @else if (error()) {
        <div class="empty"><mat-icon>cloud_off</mat-icon><p>{{ error() }}</p>
          <button mat-stroked-button (click)="load()">Reîncearcă</button></div>
      } @else {
        <p class="muted center">Se încarcă…</p>
      }
    </div>
  `,
  styles: `
    @use 'breakpoints' as bp;
    .hero { background: linear-gradient(180deg, var(--th-primary-softer) 0%, var(--th-bg) 100%); }
    .hero .page { padding-bottom: 16px; }
    .hero h1 { font-size: 1.8rem; margin-top: 12px; }
    .lead { font-size: 1.05rem; max-width: 640px; }
    .search-box { max-width: 720px; }
    .actions { margin-top: 12px; }
    mat-chip-set { display: block; margin-top: 8px; }
    .highlights { display: grid; gap: 16px; grid-template-columns: 1fr; margin-top: 16px; }
    @include bp.tablet-up {
      .highlights { grid-template-columns: 1fr 1fr; gap: 24px; }
      .highlights > .col:only-child { grid-column: 1 / -1; width: 50%; }
    }
    @include bp.desktop { .hero h1 { font-size: 2.2rem; } }
    .col { display: flex; flex-direction: column; min-width: 0; }
    .col > :last-child { flex: 1; }
    .label { display: flex; align-items: center; gap: 6px; font-weight: 600; color: var(--th-primary); }
    .sub { margin: 2px 0 8px; }
    .challenge { display: flex; flex-direction: column; text-decoration: none; color: inherit; background: var(--th-surface);
                 border-radius: var(--th-radius); box-shadow: var(--th-shadow-1); overflow: hidden; transition: box-shadow .15s; }
    .challenge:hover { box-shadow: var(--th-shadow-2); }
    .banner { position: relative; flex: 1; min-height: 120px; display: flex; align-items: center; justify-content: center;
              background: linear-gradient(135deg, var(--th-accent-soft), var(--th-accent)); }
    .trophy { font-size: 64px; width: 64px; height: 64px; color: var(--th-primary-strong); }
    .when { position: absolute; top: 10px; left: 10px; background: var(--th-surface); display: inline-flex; align-items: center; gap: 4px; }
    .when mat-icon { font-size: 16px; width: 16px; height: 16px; }
    .body { padding: 12px 16px 14px; display: flex; flex-direction: column; gap: 6px; }
    .body h3 { margin: 0; font-size: 1.15rem; }
    .rule { display: flex; gap: 6px; margin: 0; color: var(--th-muted); }
    .rule mat-icon { font-size: 18px; width: 18px; height: 18px; flex: none; margin-top: 1px; }
    .go { display: inline-flex; align-items: center; gap: 4px; margin-top: 4px; font-weight: 600; color: var(--th-primary); }
    .go mat-icon { font-size: 18px; width: 18px; height: 18px; }
    .stats { margin: 16px 0 0; }
    .cta { margin-top: 24px; text-align: center; }
  `
})
export class HomePage implements OnDestroy {
  private api = inject(Api);
  private router = inject(Router);
  meta = inject(MetaStore);
  auth = inject(AuthStore);
  pantry = inject(PantryStore);
  home = signal<HomeDto | null>(null);
  error = signal<string | null>(null);
  now = signal(Date.now());
  private names = signal<Record<number, string>>({});
  private timer = setInterval(() => this.now.set(Date.now()), 30000);

  constructor() {
    void this.load();
    void this.meta.loadIngredients().then((list) =>
      this.names.set(Object.fromEntries(list.map((i) => [i.id, i.name]))));
  }

  ngOnDestroy() { clearInterval(this.timer); }

  async load() {
    this.error.set(null);
    try { this.home.set(await this.api.invoke(apiHomeGet)); }
    catch { this.error.set('Nu am putut încărca pagina. Verifică dacă serverul rulează.'); }
  }

  name(id: number) { return this.names()[id] ?? '…'; }
  left = (iso: string) => { this.now(); return countdown(iso); };

  add(i: IngredientDto) {
    this.names.update((n) => ({ ...n, [i.id]: i.name }));
    void this.pantry.add(i.id);
  }

  search() { void this.router.navigate(['/cauta'], { queryParams: { din: 'camara' } }); }
}
