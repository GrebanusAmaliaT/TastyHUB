import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { MetaStore } from '../../core/meta.store';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Api } from '../../api/api';
import { apiCollectionsGet, apiCollectionsIdDelete } from '../../api/functions';
import { CollectionDto } from '../../api/models';
import { AuthStore } from '../../core/auth.store';
import { Ui, DIALOG } from '../../core/ui.service';
import { plural } from '../../core/format';
import { CollectionDialog, CollectionDialogData } from './collection-dialog';

@Component({
  selector: 'app-collections-page',
  imports: [RouterLink, MatIconModule, MatButtonModule, MatMenuModule, MatProgressSpinnerModule],
  template: `
    <div class="page">
      <div class="row head">
        <h1>Colecțiile mele</h1>
        <span class="spacer"></span>
        <button mat-flat-button (click)="create()" data-test="collection-new"><mat-icon>add</mat-icon> Colecție nouă</button>
      </div>
      <p class="muted small">Salvează rețetele preferate în colecții, din pagina oricărei rețete (butonul „Salvează”).</p>
      @if (loading()) {
        <div class="center"><mat-spinner diameter="40"></mat-spinner></div>
      } @else if (items().length === 0) {
        <div class="empty" data-test="collections-empty">
          <mat-icon>bookmarks</mat-icon>
          <p>Nu ai încă nicio colecție. Creează una, de exemplu „Cine rapide” sau „De post”.</p>
          <button mat-flat-button (click)="create()">Creează prima colecție</button>
        </div>
      } @else {
        <div class="grid">
          @for (c of items(); track c.id) {
            <div class="col" [attr.data-test]="'collection-' + c.id">
              <a class="cover" [routerLink]="['/colectii', c.id]">
                @if (c.coverPhotoUrl) { <img [src]="c.coverPhotoUrl" [alt]="c.name" loading="lazy"> }
                @else { <mat-icon>bookmarks</mat-icon> }
              </a>
              <div class="info">
                <a class="name" [routerLink]="['/colectii', c.id]">{{ c.name }}</a>
                <div class="small muted">{{ count(c.recipeCount) }}
                  @if (c.isPublic) { · <span class="tag green">publică</span> } @else { · privată }
                </div>
              </div>
              <button mat-icon-button [matMenuTriggerFor]="menu" aria-label="Opțiuni" [attr.data-test]="'collection-menu-' + c.id">
                <mat-icon>more_vert</mat-icon>
              </button>
              <mat-menu #menu="matMenu">
                <button mat-menu-item (click)="edit(c)" data-test="collection-edit"><mat-icon>edit</mat-icon>Redenumește</button>
                <button mat-menu-item (click)="remove(c)" data-test="collection-delete"><mat-icon>delete</mat-icon>Șterge</button>
              </mat-menu>
            </div>
          }
        </div>
      }
    </div>
  `,
  styles: `
    @use 'breakpoints' as bp;
    .head h1 { margin: 0; }
    .grid { display: grid; gap: 16px; grid-template-columns: repeat(auto-fill, minmax(240px, 1fr)); }
    @include bp.phone { .grid { grid-template-columns: 1fr; } }
    .col { background: var(--th-surface); border-radius: var(--th-radius); overflow: hidden; box-shadow: var(--th-shadow-1);
      display: grid; grid-template-columns: 1fr auto; }
    .cover { grid-column: 1 / -1; aspect-ratio: 16 / 9; background: var(--th-cat-default-bg); display: flex; align-items: center; justify-content: center; }
    .cover img { width: 100%; height: 100%; object-fit: cover; }
    .cover mat-icon { font-size: 44px; width: 44px; height: 44px; color: var(--th-placeholder-icon); }
    .info { padding: 10px 12px; min-width: 0; }
    .name { font-weight: 600; color: inherit; text-decoration: none; font-size: 1.05rem; }
    .col button { align-self: center; margin-right: 4px; }
  `
})
export class CollectionsPage implements OnInit {
  meta = inject(MetaStore);
  private metaLoad = this.meta.loadMeta().catch(() => undefined);
  private api = inject(Api);
  private ui = inject(Ui);
  private dialog = inject(MatDialog);
  private auth = inject(AuthStore);

  items = signal<CollectionDto[]>([]);
  loading = signal(true);
  /** Colecțiile publice se deblochează de la nivelul Bucătar (nivelul 1); serverul verifică din nou. */
  canPublic = computed(() => this.meta.canMakePublicCollections(this.auth.user()?.level));

  ngOnInit() { void this.load(); }

  async load() {
    try {
      this.items.set(await this.api.invoke(apiCollectionsGet));
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.loading.set(false);
    }
  }

  count(n: number) { return plural(n, 'rețetă', 'rețete'); }

  private open(data: CollectionDialogData) {
    return firstValueFrom(this.dialog.open(CollectionDialog, { data, ...DIALOG.md }).afterClosed());
  }

  async create() {
    const r = await this.open({ canPublic: this.canPublic() });
    if (r) {
      this.ui.ok(`Colecția „${r.name}” a fost creată.`);
      await this.load();
    }
  }

  async edit(c: CollectionDto) {
    const r = await this.open({ canPublic: this.canPublic(), collection: c });
    if (r) {
      this.ui.ok('Colecția a fost salvată.');
      await this.load();
    }
  }

  async remove(c: CollectionDto) {
    const ok = await this.ui.confirm({
      title: 'Ștergi colecția?', message: `Colecția „${c.name}” va fi ștearsă. Rețetele din ea nu sunt afectate.`,
      confirm: 'Șterge', danger: true
    });
    if (!ok) return;
    try {
      await this.api.invoke(apiCollectionsIdDelete, { id: c.id });
      this.items.update((l) => l.filter((x) => x.id !== c.id));
      this.ui.ok('Colecția a fost ștearsă.');
    } catch (e) {
      this.ui.error(e);
    }
  }
}
