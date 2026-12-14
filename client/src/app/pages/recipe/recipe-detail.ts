import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { DecimalPipe, LowerCasePipe } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { Title } from '@angular/platform-browser';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatTooltipModule } from '@angular/material/tooltip';
import { firstValueFrom } from 'rxjs';
import { Api } from '../../api/api';
import {
  apiCollectionsGet, apiCollectionsIdRecipesRecipeIdDelete, apiCollectionsIdRecipesRecipeIdPost, apiCollectionsPost,
  apiRecipesIdCookedPost, apiRecipesIdGet, apiRecipesIdReviewsGet, apiRecipesIdReviewsPost, apiReportsPost
} from '../../api/functions';
import { CollectionDto, RecipeDetailDto, RecipeIngredientDto, ReviewDto } from '../../api/models';
import { AuthStore } from '../../core/auth.store';
import { PantryStore } from '../../core/pantry.store';
import { MetaStore } from '../../core/meta.store';
import { NotificationsStore } from '../../core/notifications.store';
import { ShoppingStore } from '../../core/shopping.store';
import { Ui, DIALOG } from '../../core/ui.service';
import { parseError } from '../../core/errors';
import { minutes, quantity, recipeLink, relativeTime, unitLabel } from '../../core/format';
import { countedIngredients, matchPercent } from '../../core/matching';
import { RewardDialog } from '../../shared/reward';
import { categoryLook } from '../../shared/recipe-card';
import { CookDialog, ReportDialog } from './dialogs';
import { CountPipe } from '../../shared/count.pipe';

/** E3 Detalii rețetă: porții, verificare cămară, listă de cumpărături, „Am gătit-o!”, colecții, evaluări, raportare. */
@Component({
  selector: 'app-recipe-detail',
  imports: [RouterLink, FormsModule, DecimalPipe, LowerCasePipe, MatButtonModule, MatIconModule, MatMenuModule, MatFormFieldModule, MatInputModule, MatTooltipModule, CountPipe],
  templateUrl: './recipe-detail.html',
  styleUrl: './recipe-detail.scss'
})
export class RecipeDetailPage {
  idslug = input.required<string>();
  private api = inject(Api);
  private router = inject(Router);
  private dialog = inject(MatDialog);
  private title = inject(Title);
  meta = inject(MetaStore);
  private notif = inject(NotificationsStore);
  private shopping = inject(ShoppingStore);
  private ui = inject(Ui);
  auth = inject(AuthStore);
  pantry = inject(PantryStore);

  recipe = signal<RecipeDetailDto | null>(null);
  notFound = signal(false);
  reviews = signal<ReviewDto[]>([]);
  collections = signal<CollectionDto[] | null>(null);
  servings = signal(1);
  cooking = signal(false);
  metaReady = signal(false);

  // formularul de evaluare
  stars = signal(0);
  comment = '';
  reviewError = signal<string | null>(null);
  savingReview = signal(false);

  minutes = minutes;
  relativeTime = relativeTime;
  look = categoryLook;

  factor = computed(() => { const r = this.recipe(); return r ? this.servings() / r.servings : 1; });
  have = computed(() => {
    this.metaReady();
    return this.meta.expandPantry(this.pantry.ids());
  });
  hasPantry = computed(() => this.pantry.ids().length > 0);
  mainIngredients = computed(() => (this.recipe()?.ingredients ?? []).filter((i) => !i.isOptional));
  optionalIngredients = computed(() => (this.recipe()?.ingredients ?? []).filter((i) => i.isOptional));
  /** Ce lipsește, numărat ca în căutare: principalele din dicționar, fără cele de bază și fără cele scrise liber. */
  missing = computed(() => countedIngredients(this.mainIngredients()).filter((i) => !this.inPantry(i)));
  matchPercent = computed(() => this.hasPantry() ? matchPercent(this.mainIngredients(), this.have()) : null);
  isAuthor = computed(() => this.recipe()?.author.id === this.auth.user()?.id);
  otherReviews = computed(() => this.reviews().filter((r) => !r.isMine));

  constructor() {
    void Promise.all([this.meta.loadMeta(), this.meta.loadIngredients()]).then(() => this.metaReady.set(true)).catch(() => undefined);
    effect(() => { void this.load(this.idslug()); });
  }

  async load(idslug: string) {
    const id = parseInt(idslug, 10);
    if (!id) { this.notFound.set(true); return; }
    try {
      const r = await this.api.invoke(apiRecipesIdGet, { id });
      this.recipe.set(r);
      this.servings.set(r.servings);
      this.title.setTitle(`${r.title} — TastyHUB`);
      if (r.myReview) { this.stars.set(r.myReview.stars); this.comment = r.myReview.comment ?? ''; }
      const canonical = recipeLink(r);
      if (this.router.url.split('?')[0] !== canonical) void this.router.navigateByUrl(canonical, { replaceUrl: true });
      void this.loadReviews(id);
    } catch (e) {
      if (parseError(e).status === 404) this.notFound.set(true);
      else this.ui.error(e);
    }
  }

  async loadReviews(id: number) {
    try { this.reviews.set(await this.api.invoke(apiRecipesIdReviewsGet, { id })); } catch { /* ignorăm */ }
  }

  inPantry(i: RecipeIngredientDto) {
    if (i.isBasic) return true;
    return i.ingredientId != null && this.have().has(i.ingredientId);
  }

  qty(i: RecipeIngredientDto) {
    const q = i.quantity * this.factor();
    return `${quantity(q, i.unit)} ${unitLabel(i.unit, q)}`.trim();
  }

  changeServings(d: number) { this.servings.update((s) => Math.min(50, Math.max(1, s + d))); }

  cookLink() { const r = this.recipe()!; return [recipeLink(r), 'gatire']; }

  requireLogin(): boolean {
    if (this.auth.isLoggedIn()) return true;
    void this.router.navigate(['/autentificare'], { queryParams: { returnUrl: this.router.url } });
    return false;
  }

  addMissingToShopping() {
    const r = this.recipe()!;
    // în listă intră și ingredientele scrise liber (nu se pot verifica în cămară), dar nu și cele de bază
    const freeText = this.mainIngredients().filter((i) => i.isFreeText);
    const list = this.missing().length ? [...this.missing(), ...freeText] : this.mainIngredients().filter((i) => !i.isBasic);
    const added = this.shopping.addMany(list.map((i) => ({ name: i.name, amount: this.qty(i), ingredientId: i.ingredientId, recipe: r.title })));
    this.ui.ok(added ? `Am adăugat ${added} ${added === 1 ? 'ingredient' : 'ingrediente'} în lista de cumpărături.` : 'Ingredientele sunt deja în lista de cumpărături.');
  }

  async markCooked() {
    if (!this.requireLogin()) return;
    const r = this.recipe()!;
    const res = await firstValueFrom(this.dialog.open(CookDialog, {
      data: { title: r.title, fromPantry: this.hasPantry() && this.meta.isAntiWaste(this.matchPercent()), matchPercent: this.matchPercent(), minPercent: this.meta.antiWastePercent(), simple: this.auth.simpleMode() },
      ...DIALOG.md
    }).afterClosed());
    if (!res) return;
    this.cooking.set(true);
    try {
      const result = await this.api.invoke(apiRecipesIdCookedPost, { id: r.id, body: { fromPantry: !!res.fromPantry } });
      this.recipe.update((x) => (x ? { ...x, hasCooked: true, cookedCount: x.cookedCount + 1 } : x));
      this.dialog.open(RewardDialog, { data: { result, simple: this.auth.simpleMode() }, ...DIALOG.sm });
      void this.auth.refresh();
      void this.notif.refresh();
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.cooking.set(false);
    }
  }

  async loadCollections() {
    if (!this.auth.isLoggedIn() || this.collections()) return;
    try { this.collections.set(await this.api.invoke(apiCollectionsGet)); } catch { this.collections.set([]); }
  }

  inCollection(c: CollectionDto) { return this.recipe()?.myCollectionIds.includes(c.id) ?? false; }

  async toggleCollection(c: CollectionDto) {
    const r = this.recipe()!;
    try {
      if (this.inCollection(c)) {
        await this.api.invoke(apiCollectionsIdRecipesRecipeIdDelete, { id: c.id, recipeId: r.id });
        this.recipe.set({ ...r, myCollectionIds: r.myCollectionIds.filter((x) => x !== c.id) });
        this.ui.ok(`Scoasă din „${c.name}”.`);
      } else {
        await this.api.invoke(apiCollectionsIdRecipesRecipeIdPost, { id: c.id, recipeId: r.id });
        this.recipe.set({ ...r, myCollectionIds: [...r.myCollectionIds, c.id] });
        this.ui.ok(`Salvată în „${c.name}”.`);
      }
    } catch (e) { this.ui.error(e); }
  }

  async newCollection() {
    const name = prompt('Numele colecției noi (ex.: Cine rapide):')?.trim();
    if (!name) return;
    if (name.length > 60) { this.ui.error('Numele poate avea cel mult 60 de caractere.'); return; }
    try {
      const c = await this.api.invoke(apiCollectionsPost, { body: { name, isPublic: false } });
      this.collections.update((l) => [...(l ?? []), c]);
      await this.toggleCollection(c);
    } catch (e) { this.ui.error(e); }
  }

  async report(targetType: 'recipe' | 'review', targetId: number) {
    if (!this.requireLogin()) return;
    const reason = await firstValueFrom(this.dialog.open(ReportDialog, {
      data: { what: targetType === 'recipe' ? 'rețeta' : 'evaluarea' }, ...DIALOG.md
    }).afterClosed());
    if (!reason) return;
    try {
      await this.api.invoke(apiReportsPost, { body: { targetType, targetId, reason } });
      this.ui.ok('Mulțumim! Raportarea a fost trimisă administratorului.');
    } catch (e) { this.ui.error(e); }
  }

  async saveReview() {
    if (!this.requireLogin()) return;
    this.reviewError.set(null);
    if (this.stars() < 1) { this.reviewError.set('Alege între 1 și 5 stele.'); return; }
    if (this.comment.length > 1000) { this.reviewError.set('Comentariul poate avea cel mult 1000 de caractere.'); return; }
    const r = this.recipe()!;
    this.savingReview.set(true);
    try {
      const saved = await this.api.invoke(apiRecipesIdReviewsPost, { id: r.id, body: { stars: this.stars(), comment: this.comment.trim() || null } });
      this.recipe.update((x) => (x ? { ...x, myReview: saved } : x));
      await this.loadReviews(r.id);
      const fresh = await this.api.invoke(apiRecipesIdGet, { id: r.id });
      this.recipe.update((x) => (x ? { ...x, avgRating: fresh.avgRating, ratingCount: fresh.ratingCount } : x));
      this.ui.ok('Mulțumim pentru evaluare!');
      void this.auth.refresh();
    } catch (e) {
      const err = parseError(e);
      this.reviewError.set(Object.values(err.fieldErrors)[0]?.[0] ?? err.message);
    } finally {
      this.savingReview.set(false);
    }
  }

  starsArr(n: number) { return [1, 2, 3, 4, 5].map((i) => i <= Math.round(n)); }
}
