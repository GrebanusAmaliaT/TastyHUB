import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Api } from '../../api/api';
import { apiChallengesIdFinalistsGet, apiChallengesIdPodiumPost } from '../../api/functions';
import { ChallengeDetailDto, ChallengeDto, ChallengeEntryDto } from '../../api/models';
import { parseError } from '../../core/errors';
import { recipeLink } from '../../core/format';
import { Ui } from '../../core/ui.service';
import { CountPipe } from '../../shared/count.pipe';

/** Jurizarea: cele mai gătite 10 rețete (finalistele) și alegerea locurilor 1–3. */
@Component({
  selector: 'app-judging',
  imports: [FormsModule, RouterLink, MatFormFieldModule, MatSelectModule, MatButtonModule, MatIconModule, MatProgressSpinnerModule, CountPipe],
  template: `
    @let c = challenge();
    <h3>{{ c.title }}</h3>
    <p class="muted small">Regula: {{ c.ruleText }} · {{ c.participants | count:'înscriere':'înscrieri' }}. Finalistele sunt primele
      {{ (finalists().length || 10) | count:'rețetă':'rețete' }} în clasament; alege podiumul (locul 1 este obligatoriu).</p>
    @if (loading()) {
      <mat-spinner diameter="32"></mat-spinner>
    } @else if (closedEmpty()) {
      <div class="info-box" data-test="closed-empty">Provocarea a fost încheiată fără câștigător (nu a avut rețete înscrise).</div>
    } @else if (result(); as r) {
      <div class="info-box" data-test="podium-confirmed">
        <strong>Podiumul a fost confirmat.</strong> Câștigătorii au primit punctele și notificările.
        Rețeta de pe locul 1 devine „Rețeta săptămânii” pe pagina principală.
      </div>
      <ol>
        @for (e of podiumOf(r); track e.id) { <li><strong>{{ e.recipe.title }}</strong> — {{ e.user.displayName }}</li> }
      </ol>
      <a mat-stroked-button [routerLink]="['/provocari', c.id]">Vezi provocarea</a>
    } @else if (finalists().length === 0) {
      <div class="empty"><mat-icon>inbox</mat-icon><p>{{ error() ?? 'Nicio rețetă înscrisă — nu există finaliste.' }}</p>
        @if (!error()) {
          <button mat-stroked-button (click)="closeEmpty()" [disabled]="saving()" data-test="close-empty">
            <mat-icon>event_busy</mat-icon> Încheie provocarea fără câștigător</button>
        }
      </div>
    } @else {
      <ol class="finalists" data-test="finalists">
        @for (e of finalists(); track e.id) {
          <li>
            <span class="rank">{{ e.rank }}</span>
            <div class="info">
              <a [routerLink]="link(e)" target="_blank">{{ e.recipe.title }}</a>
              <div class="small muted">de {{ e.user.displayName }}</div>
            </div>
            <span class="count"><mat-icon inline>restaurant</mat-icon> {{ e.cookedInChallenge }}</span>
          </li>
        }
      </ol>
      <div class="places">
        @for (p of [0, 1, 2]; track p) {
          <mat-form-field>
            <mat-label>Locul {{ p + 1 }}{{ p === 0 ? '' : ' (opțional)' }}</mat-label>
            <mat-select [ngModel]="places()[p]" (ngModelChange)="setPlace(p, $event)" [attr.data-test]="'podium-place-' + (p + 1)">
              @if (p > 0) { <mat-option [value]="null">— nimeni —</mat-option> }
              @for (e of finalists(); track e.id) {
                <mat-option [value]="e.id" [disabled]="taken(e.id, p)" [attr.data-test]="'podium-option-' + e.recipe.id">
                  {{ e.rank }}. {{ e.recipe.title }} ({{ e.user.displayName }})
                </mat-option>
              }
            </mat-select>
          </mat-form-field>
        }
      </div>
      @if (error()) { <div class="form-error" role="alert">{{ error() }}</div> }
      <div class="row">
        <span class="spacer"></span>
        <button mat-flat-button class="big" [disabled]="!places()[0] || saving()" (click)="confirm()" data-test="podium-confirm">
          <mat-icon>emoji_events</mat-icon> Confirmă podiumul
        </button>
      </div>
    }
  `,
  styles: `
    @use 'breakpoints' as bp;
    h3 { margin: 0 0 4px; }
    .finalists { list-style: none; padding: 0; margin: 0 0 16px; }
    .finalists li { display: flex; gap: 12px; align-items: center; padding: 8px 4px; border-bottom: 1px solid var(--th-border); }
    .rank { width: 24px; text-align: center; font-weight: 700; color: var(--th-muted); }
    .info { flex: 1; min-width: 0; } .info a { font-weight: 600; text-decoration: none; }
    .count { white-space: nowrap; font-weight: 600; }
    .places { display: grid; grid-template-columns: 1fr; gap: 0 12px; }
    @include bp.desktop { .places { grid-template-columns: repeat(3, 1fr); } }
    mat-spinner { margin: 16px auto; }
  `
})
export class Judging {
  challenge = input.required<ChallengeDto>();
  done = output<ChallengeDetailDto>();
  private api = inject(Api);
  private ui = inject(Ui);
  finalists = signal<ChallengeEntryDto[]>([]);
  places = signal<(number | null)[]>([null, null, null]);
  loading = signal(true);
  saving = signal(false);
  error = signal<string | null>(null);
  result = signal<ChallengeDetailDto | null>(null);
  closedEmpty = signal(false);
  link = (e: ChallengeEntryDto) => recipeLink(e.recipe);

  private cid = computed(() => this.challenge().id);

  constructor() {
    effect(() => {
      const id = this.cid();
      untracked(() => void this.load(id));
    });
  }

  async load(id: number) {
    this.loading.set(true);
    this.result.set(null);
    this.closedEmpty.set(false);
    this.places.set([null, null, null]);
    this.error.set(null);
    try {
      this.finalists.set(await this.api.invoke(apiChallengesIdFinalistsGet, { id }));
    } catch (e) {
      this.finalists.set([]);
      this.error.set(parseError(e).message);
    } finally {
      this.loading.set(false);
    }
  }

  taken(entryId: number, place: number) {
    return this.places().some((p, i) => i !== place && p === entryId);
  }

  setPlace(place: number, entryId: number | null) {
    this.places.update((l) => l.map((v, i) => (i === place ? entryId : v)));
    this.error.set(null);
  }

  podiumOf(r: ChallengeDetailDto) {
    return r.ranking.filter((e) => e.place != null).sort((a, b) => a.place! - b.place!);
  }

  /** Fără rețete înscrise nu există podium: provocarea se închide fără câștigător, ca să nu rămână blocată în jurizare. */
  async closeEmpty() {
    const ok = await this.ui.confirm({
      title: 'Închei provocarea?', message: 'Provocarea nu are rețete înscrise, așa că se încheie fără câștigător. Acțiunea nu poate fi anulată.',
      confirm: 'Încheie provocarea'
    });
    if (!ok) return;
    this.saving.set(true);
    try {
      const r = await this.api.invoke(apiChallengesIdPodiumPost, { id: this.challenge().id, body: { entryIds: [] } });
      this.closedEmpty.set(true);
      this.ui.ok('Provocarea a fost încheiată.');
      this.done.emit(r);
    } catch (e) {
      this.error.set(parseError(e).message);
    } finally {
      this.saving.set(false);
    }
  }

  async confirm() {
    const p = this.places();
    // Locurile se completează în ordine: nu poate exista locul 3 fără locul 2.
    if (!p[1] && p[2]) { this.error.set('Completează locul 2 înainte de locul 3.'); return; }
    const entryIds = p.filter((x): x is number => x != null);
    const titles = entryIds.map((id, i) => `${i + 1}. ${this.finalists().find((f) => f.id === id)?.recipe.title}`).join('; ');
    const ok = await this.ui.confirm({
      title: 'Confirmi podiumul?', message: `${titles}. Provocarea se încheie, iar câștigătorii primesc punctele. Acțiunea nu poate fi anulată.`,
      confirm: 'Confirmă podiumul'
    });
    if (!ok) return;
    this.saving.set(true);
    try {
      const r = await this.api.invoke(apiChallengesIdPodiumPost, { id: this.challenge().id, body: { entryIds } });
      this.result.set(r);
      this.ui.ok('Podiumul a fost confirmat. Felicitări câștigătorilor!');
      this.done.emit(r);
    } catch (e) {
      const err = parseError(e);
      this.error.set(err.fieldErrors['entryIds']?.[0] ?? err.message);
    } finally {
      this.saving.set(false);
    }
  }
}
