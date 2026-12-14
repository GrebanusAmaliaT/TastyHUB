import { Component, computed, inject, input, signal, effect } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Api } from '../../api/api';
import { apiUsersIdGet } from '../../api/functions';
import { PublicProfileDto } from '../../api/models';
import { AuthStore } from '../../core/auth.store';
import { parseError } from '../../core/errors';
import { plural } from '../../core/format';
import { RecipeCard } from '../../shared/recipe-card';
import { CountPipe } from '../../shared/count.pipe';

@Component({
  selector: 'app-user-profile-page',
  imports: [RouterLink, MatIconModule, MatButtonModule, MatProgressSpinnerModule, RecipeCard, CountPipe],
  template: `
    <div class="page">
      @if (loading()) {
        <div class="center"><mat-spinner diameter="40"></mat-spinner></div>
      } @else if (error()) {
        <div class="empty"><mat-icon>person_off</mat-icon><p>{{ error() }}</p><a mat-flat-button routerLink="/">Înapoi acasă</a></div>
      } @else if (p(); as p) {
        <section class="panel head">
          <div class="avatar"><mat-icon>{{ p.user.isDeleted ? 'person_off' : 'person' }}</mat-icon></div>
          <div class="who">
            <h1 data-test="public-name">{{ p.user.displayName }}
              @if (p.user.isInfluencer) { <mat-icon class="verified" title="Influencer verificat">verified</mat-icon> }
            </h1>
            @if (!simple() && !p.user.isDeleted) {
              <div class="muted" data-test="public-level">{{ p.user.levelName }} · {{ p.totalPoints | count:'punct':'puncte' }}</div>
            }
            @if (p.user.isInfluencer) { <span class="tag">Influencer</span> }
            @if (p.user.socialLink) {
              <div><a [href]="p.user.socialLink" target="_blank" rel="noopener nofollow" class="small"><mat-icon inline>link</mat-icon> {{ p.user.socialLink }}</a></div>
            }
            <div class="small muted">{{ cooked() }} · {{ recipesCount() }}</div>
          </div>
        </section>

        @if (!simple() && p.badges.length) {
          <section class="panel">
            <h2>Insigne</h2>
            <div class="chip-list">
              @for (b of p.badges; track b.code) {
                <span class="tag gold" [title]="b.description"><mat-icon inline>military_tech</mat-icon> {{ b.name }}</span>
              }
            </div>
          </section>
        }

        <h2>Rețete publicate</h2>
        @if (p.recipes.length === 0) {
          <div class="empty"><mat-icon>menu_book</mat-icon><p>Nicio rețetă publicată încă.</p></div>
        } @else {
          <div class="card-grid">
            @for (r of p.recipes; track r.id) { <app-recipe-card [recipe]="r"></app-recipe-card> }
          </div>
        }

        @if (p.publicCollections.length) {
          <h2>Colecții publice</h2>
          <div class="cols">
            @for (c of p.publicCollections; track c.id) {
              <a class="panel col" [routerLink]="['/colectii', c.id]" [attr.data-test]="'public-collection-' + c.id">
                <mat-icon>bookmarks</mat-icon>
                <span><strong>{{ c.name }}</strong><br><span class="small muted">{{ count(c.recipeCount) }}</span></span>
              </a>
            }
          </div>
        }
      }
    </div>
  `,
  styles: `
    .head { display: flex; gap: 14px; align-items: flex-start; flex-wrap: wrap; }
    .avatar { width: 64px; height: 64px; border-radius: 50%; background: var(--th-surface-2); display: flex; align-items: center; justify-content: center; flex: none; }
    .avatar mat-icon { font-size: 40px; width: 40px; height: 40px; color: var(--th-primary); }
    .who { flex: 1; min-width: 200px; display: flex; flex-direction: column; gap: 4px; }
    .who h1 { margin: 0; display: flex; align-items: center; gap: 6px; }
    .verified { color: var(--th-info); }
    .tag { align-self: flex-start; }
    .cols { display: grid; gap: 12px; grid-template-columns: repeat(auto-fill, minmax(220px, 1fr)); }
    .col { display: flex; gap: 10px; align-items: center; text-decoration: none; color: inherit; margin: 0; }
    .col mat-icon { color: var(--th-primary); }
  `
})
export class UserProfilePage {
  /** Parametrul de rută :id (legat prin withComponentInputBinding). */
  id = input.required<string>();
  private api = inject(Api);
  private auth = inject(AuthStore);

  p = signal<PublicProfileDto | null>(null);
  loading = signal(true);
  error = signal<string | null>(null);
  simple = this.auth.simpleMode;
  cooked = computed(() => plural(this.p()?.cookedCount ?? 0, 'rețetă gătită', 'rețete gătite'));
  recipesCount = computed(() => plural(this.p()?.recipes.length ?? 0, 'rețetă publicată', 'rețete publicate'));

  constructor() {
    effect(() => {
      const id = Number(this.id());
      void this.load(id);
    });
  }

  count(n: number) { return plural(n, 'rețetă', 'rețete'); }

  private async load(id: number) {
    this.loading.set(true);
    this.error.set(null);
    if (!Number.isInteger(id) || id <= 0) {
      this.error.set('Utilizatorul nu există.');
      this.loading.set(false);
      return;
    }
    try {
      const p = await this.api.invoke(apiUsersIdGet, { id });
      this.p.set(p);
      document.title = `${p.user.displayName} — TastyHUB`;
    } catch (e) {
      this.error.set(parseError(e).message);
    } finally {
      this.loading.set(false);
    }
  }
}
