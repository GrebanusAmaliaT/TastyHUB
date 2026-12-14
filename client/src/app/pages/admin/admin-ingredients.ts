import { Component, OnInit, inject, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { firstValueFrom } from 'rxjs';
import { Api } from '../../api/api';
import { apiAdminIngredientsGet, apiAdminIngredientsIdDelete } from '../../api/functions';
import { IngredientDto } from '../../api/models';
import { MetaStore } from '../../core/meta.store';
import { Ui, DIALOG } from '../../core/ui.service';
import { IngredientDialog, IngredientDialogData } from './ingredient-dialog';
import { CountPipe } from '../../shared/count.pipe';

@Component({
  selector: 'app-admin-ingredients',
  imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressSpinnerModule, CountPipe],
  styleUrl: './admin.scss',
  template: `
    <div class="toolbar">
      <mat-form-field subscriptSizing="dynamic">
        <mat-label>Caută în dicționar (nume sau sinonim)</mat-label>
        <mat-icon matPrefix>search</mat-icon>
        <input matInput [(ngModel)]="q" (ngModelChange)="search()" data-test="admin-ing-search">
      </mat-form-field>
      <button mat-flat-button class="big" (click)="edit(null)" data-test="admin-ing-new"><mat-icon>add</mat-icon> Ingredient nou</button>
    </div>
    <p class="muted small">{{ total() | count:'ingredient':'ingrediente' }}</p>
    @if (loading()) {
      <div class="center"><mat-spinner diameter="36"></mat-spinner></div>
    } @else {
      <div class="list">
        @for (i of items(); track i.id) {
          <div class="item" [attr.data-test]="'admin-ing-' + i.id">
            <div class="item-head">
              <div class="item-title">{{ i.name }}</div>
              <span class="tag">{{ i.category }}</span>
              @if (i.isBasic) { <span class="tag green">de bază</span> }
              @if (i.containsMeat) { <span class="tag red">carne/pește</span> }
              @else if (i.isAnimalOrigin) { <span class="tag gold">origine animală</span> }
            </div>
            <div class="small muted">
              @if (i.parentId) { Părinte: {{ nameOf(i.parentId) }} · }
              @if (i.synonyms.length) { Sinonime: {{ i.synonyms.join(', ') }} · }
              @if (i.allergenIds.length) { Alergeni: {{ allergenNames(i.allergenIds) }} }
            </div>
            <div class="item-actions">
              <button mat-stroked-button (click)="edit(i)"><mat-icon>edit</mat-icon> Editează</button>
              <button mat-button class="danger" (click)="remove(i)"><mat-icon>delete</mat-icon> Șterge</button>
            </div>
          </div>
        } @empty {
          <div class="empty"><mat-icon>search_off</mat-icon><p>Niciun ingredient găsit.</p></div>
        }
      </div>
      @if (pages() > 1) {
        <div class="pager">
          <button mat-icon-button [disabled]="page() <= 1" (click)="go(page() - 1)" aria-label="Pagina anterioară"><mat-icon>chevron_left</mat-icon></button>
          <span>Pagina {{ page() }} din {{ pages() }}</span>
          <button mat-icon-button [disabled]="page() >= pages()" (click)="go(page() + 1)" aria-label="Pagina următoare"><mat-icon>chevron_right</mat-icon></button>
        </div>
      }
    }
  `
})
export class AdminIngredients implements OnInit {
  private api = inject(Api);
  private ui = inject(Ui);
  private dialog = inject(MatDialog);
  private meta = inject(MetaStore);
  changed = output<void>();

  q = '';
  items = signal<IngredientDto[]>([]);
  total = signal(0);
  page = signal(1);
  pages = signal(1);
  loading = signal(true);
  private timer?: ReturnType<typeof setTimeout>;

  async ngOnInit() {
    void this.meta.loadMeta().catch(() => undefined);
    void this.meta.loadIngredients().catch(() => undefined);
    await this.load();
  }

  search() {
    clearTimeout(this.timer);
    this.timer = setTimeout(() => { this.page.set(1); void this.load(); }, 250);
  }

  go(p: number) { this.page.set(p); void this.load(); }

  async load() {
    this.loading.set(true);
    try {
      const r = await this.api.invoke(apiAdminIngredientsGet, { q: this.q.trim() || undefined, page: this.page() });
      this.items.set(r.items);
      this.total.set(r.total);
      this.pages.set(Math.max(1, Math.ceil(r.total / r.pageSize)));
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.loading.set(false);
    }
  }

  nameOf(id: number) { return this.meta.ingredient(id)?.name ?? `#${id}`; }

  allergenNames(ids: number[]) {
    const all = this.meta.meta()?.allergens ?? [];
    return ids.map((id) => all.find((a) => a.id === id)?.name ?? id).join(', ');
  }

  async edit(i: IngredientDto | null) {
    await Promise.all([this.meta.loadMeta(), this.meta.loadIngredients()]).catch(() => undefined);
    const data: IngredientDialogData = {
      ingredient: i,
      allergens: this.meta.meta()?.allergens ?? [],
      categories: [...new Set(this.meta.ingredients().map((x) => x.category))].sort((a, b) => a.localeCompare(b, 'ro')),
      parentName: i?.parentId ? this.nameOf(i.parentId) : null
    };
    const saved = await firstValueFrom(this.dialog.open(IngredientDialog, { data, ...DIALOG.auto, autoFocus: 'first-tabbable' }).afterClosed());
    if (saved) {
      this.ui.ok(i ? 'Ingredientul a fost actualizat.' : 'Ingredientul a fost adăugat în dicționar.');
      this.meta.invalidateIngredients();
      void this.meta.loadIngredients().catch(() => undefined);
      this.changed.emit();
      await this.load();
    }
  }

  async remove(i: IngredientDto) {
    const ok = await this.ui.confirm({
      title: 'Ștergi ingredientul?', message: `„${i.name}” va fi eliminat din dicționar. Nu se poate șterge dacă este folosit în rețete.`,
      confirm: 'Șterge', danger: true
    });
    if (!ok) return;
    try {
      await this.api.invoke(apiAdminIngredientsIdDelete, { id: i.id });
      this.ui.ok('Ingredientul a fost șters.');
      this.meta.invalidateIngredients();
      await this.load();
    } catch (e) {
      this.ui.error(e);
    }
  }
}
