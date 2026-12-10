import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { MetaStore } from '../../core/meta.store';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Api } from '../../api/api';
import { apiCollectionsIdGet, apiCollectionsIdRecipesRecipeIdDelete } from '../../api/functions';
import { CollectionDetailDto, RecipeCardDto } from '../../api/models';
import { AuthStore } from '../../core/auth.store';
import { Ui, DIALOG } from '../../core/ui.service';
import { parseError } from '../../core/errors';
import { plural } from '../../core/format';
import { RecipeCard } from '../../shared/recipe-card';
import { CollectionDialog } from './collection-dialog';

@Component({
  selector: 'app-collection-detail-page',
  imports: [RouterLink, MatIconModule, MatButtonModule, MatProgressSpinnerModule, RecipeCard],
  template: `
    <div class="page">
      @if (loading()) {
        <div class="center"><mat-spinner diameter="40"></mat-spinner></div>
      } @else if (error()) {
        <div class="empty"><mat-icon>lock</mat-icon><p>{{ error() }}</p><a mat-flat-button routerLink="/">Înapoi acasă</a></div>
      } @else if (c(); as c) {
        @if (c.isMine) { <a mat-button routerLink="/colectii" class="back"><mat-icon>arrow_back</mat-icon> Colecțiile mele</a> }
        <div class="row head">
          <div>
            <h1 data-test="collection-title">{{ c.name }}</h1>
            <div class="muted small">
              {{ count() }} ·
              @if (c.isPublic) { <span class="tag green">publică</span> } @else { <span class="tag">privată</span> }
              @if (!c.isMine) { · de <a [routerLink]="['/utilizator', c.ownerId]">{{ c.ownerName }}</a> }
            </div>
          </div>
          <span class="spacer"></span>
          @if (c.isMine) {
            <button mat-stroked-button (click)="edit()" data-test="collection-edit"><mat-icon>edit</mat-icon> Editează</button>
          }
        </div>
        @if (c.recipes.length === 0) {
          <div class="empty">
            <mat-icon>bookmark_border</mat-icon>
            <p>Colecția este goală.@if (c.isMine) { Deschide o rețetă și apasă „Salvează” ca s-o adaugi aici. }</p>
            <a mat-flat-button routerLink="/cauta">Caută rețete</a>
          </div>
        } @else {
          <div class="card-grid">
            @for (r of c.recipes; track r.id) {
              <div class="item">
                <app-recipe-card [recipe]="r"></app-recipe-card>
                @if (c.isMine) {
                  <button mat-button class="rm" (click)="remove(r)" [attr.data-test]="'collection-remove-' + r.id">
                    <mat-icon>bookmark_remove</mat-icon> Scoate din colecție
                  </button>
                }
              </div>
            }
          </div>
        }
      }
    </div>
  `,
  styles: `
    .back { margin-bottom: 8px; }
    .head { margin-bottom: 16px; align-items: flex-start; }
    .head h1 { margin: 0 0 4px; }
    .item { display: flex; flex-direction: column; }
    .rm { align-self: flex-start; }
  `
})
export class CollectionDetailPage {
  meta = inject(MetaStore);
  private metaLoad = this.meta.loadMeta().catch(() => undefined);
  id = input.required<string>();
  private api = inject(Api);
  private ui = inject(Ui);
  private dialog = inject(MatDialog);
  private auth = inject(AuthStore);

  c = signal<CollectionDetailDto | null>(null);
  loading = signal(true);
  error = signal<string | null>(null);
  count = computed(() => plural(this.c()?.recipes.length ?? 0, 'rețetă', 'rețete'));

  constructor() {
    effect(() => void this.load(Number(this.id())));
  }

  async load(id: number) {
    this.loading.set(true);
    this.error.set(null);
    try {
      const c = await this.api.invoke(apiCollectionsIdGet, { id });
      this.c.set(c);
      document.title = `${c.name} — Colecție TastyHUB`;
    } catch (e) {
      this.error.set(parseError(e).message);
    } finally {
      this.loading.set(false);
    }
  }

  async edit() {
    const c = this.c();
    if (!c) return;
    const r = await firstValueFrom(this.dialog.open(CollectionDialog, {
      data: { canPublic: this.meta.canMakePublicCollections(this.auth.user()?.level), collection: c }, ...DIALOG.md
    }).afterClosed());
    if (r) {
      this.c.set({ ...c, name: r.name, isPublic: r.isPublic });
      this.ui.ok('Colecția a fost salvată.');
    }
  }

  async remove(r: RecipeCardDto) {
    const c = this.c();
    if (!c) return;
    try {
      await this.api.invoke(apiCollectionsIdRecipesRecipeIdDelete, { id: c.id, recipeId: r.id });
      this.c.set({ ...c, recipes: c.recipes.filter((x) => x.id !== r.id) });
      this.ui.ok(`„${r.title}” a fost scoasă din colecție.`);
    } catch (e) {
      this.ui.error(e);
    }
  }
}
