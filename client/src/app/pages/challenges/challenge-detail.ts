import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatDialog } from '@angular/material/dialog';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Api } from '../../api/api';
import { apiChallengesIdCloseNowPost, apiChallengesIdGet } from '../../api/functions';
import { ChallengeDetailDto, ChallengeEntryDto } from '../../api/models';
import { AuthStore } from '../../core/auth.store';
import { parseError } from '../../core/errors';
import { countdown, plural, recipeLink } from '../../core/format';
import { Ui, DIALOG } from '../../core/ui.service';
import { EnterChallengeDialog } from './enter-dialog';
import { PHASE_CLASS, RULE_ICON, formatDate, injectNow } from './challenge-common';
import { CountPipe } from '../../shared/count.pipe';

/** Detaliile unei provocări: regula, clasamentul, înscrierea și (pentru organizator) închiderea. */
@Component({
  selector: 'app-challenge-detail',
  imports: [RouterLink, MatButtonModule, MatIconModule, MatProgressSpinnerModule, CountPipe],
  template: `
    <div class="page narrow">
      <a routerLink="/provocari" class="back small"><mat-icon inline>arrow_back</mat-icon> Toate provocările</a>
      @if (loading()) {
        <div class="center"><mat-spinner diameter="40"></mat-spinner></div>
      } @else if (error()) {
        <div class="empty"><mat-icon>error_outline</mat-icon><p>{{ error() }}</p></div>
      } @else if (detail(); as d) {
        @let c = d.challenge;
        <section class="panel">
          <div class="row">
            <span [class]="'tag ' + phaseClass()" data-test="challenge-phase">{{ c.phaseLabel }}</span>
            <span class="muted small" data-test="challenge-countdown">{{ timeText() }}</span>
          </div>
          <h1 data-test="challenge-title">{{ c.title }}</h1>
          <div class="muted small">
            organizată de <a [routerLink]="['/utilizator', c.influencer.id]">{{ c.influencer.displayName }}</a>
            @if (c.influencer.isInfluencer) { <mat-icon inline class="verified" title="Influencer verificat">verified</mat-icon> }
          </div>
          @if (c.description) { <p>{{ c.description }}</p> }
          <div class="rule" data-test="challenge-rule"><mat-icon>{{ ruleIcon() }}</mat-icon><div><div class="small muted">Regula</div>{{ c.ruleText }}</div></div>
          <div class="facts small">
            <span><mat-icon inline>event</mat-icon> {{ fmt(c.startsAt) }} – {{ fmt(c.endsAt) }}</span>
            <span><mat-icon inline>groups</mat-icon> {{ participants() }}</span>
            <span><mat-icon inline>restaurant</mat-icon> {{ cooked() }}</span>
          </div>
          @if (!auth.simpleMode() && d.prizes.length) {
            <div class="prizes small">
              <mat-icon inline>military_tech</mat-icon> Premii: locul 1 +{{ d.prizes[0] | count:'punct':'puncte' }}, locul 2 +{{ d.prizes[1] | count:'punct':'puncte' }}, locul 3 +{{ d.prizes[2] | count:'punct':'puncte' }}
            </div>
          }

          <div class="actions">
            @if (c.phase === 'Active') {
              @if (!auth.isLoggedIn()) {
                <a mat-flat-button class="big" routerLink="/autentificare" [queryParams]="{ returnUrl: router.url }" data-test="challenge-login">
                  <mat-icon>login</mat-icon> Intră în cont ca să participi
                </a>
              } @else if (d.myEntered) {
                <span class="tag green" data-test="challenge-entered"><mat-icon inline>check</mat-icon> Ești înscris în această provocare</span>
              } @else {
                <button mat-flat-button class="big" (click)="openEnter()" data-test="challenge-enter">
                  <mat-icon>add_task</mat-icon> Înscrie o rețetă
                </button>
              }
            }
            @if (d.canManage && c.phase === 'Active') {
              <button mat-stroked-button class="big" (click)="closeNow()" [disabled]="busy()" data-test="challenge-close-now">
                <mat-icon>stop_circle</mat-icon> Închide provocarea acum
              </button>
            }
            @if (d.canManage && c.phase === 'Judging') {
              <a mat-flat-button class="big" routerLink="/panou-influencer" [queryParams]="{ jurizare: c.id }" data-test="challenge-judge">
                <mat-icon>gavel</mat-icon> Alege podiumul
              </a>
            }
          </div>
          @if (c.phase === 'Judging' && !d.canManage) {
            <div class="info-box small">Perioada de înscriere s-a încheiat. Organizatorul alege acum podiumul dintre cele mai gătite 10 rețete.</div>
          }
        </section>

        @if (podium().length) {
          <section class="panel">
            <h2>Podium</h2>
            <div class="podium" data-test="challenge-podium">
              @for (e of podium(); track e.id) {
                <a class="place" [class]="'place p' + e.place" [routerLink]="link(e)" [attr.data-test]="'podium-' + e.place">
                  <span class="medal">{{ e.place }}</span>
                  <div><strong>{{ e.recipe.title }}</strong><div class="small muted">de {{ e.user.displayName }}</div></div>
                  @if (!auth.simpleMode()) { <span class="pts small">+{{ d.prizes[(e.place ?? 1) - 1] }} p</span> }
                </a>
              }
            </div>
          </section>
        }

        <section class="panel">
          <h2>Clasament</h2>
          <p class="muted small">Ordonat după numărul de „Am gătit-o!” primite de la alți utilizatori în timpul provocării.</p>
          @if (d.ranking.length === 0) {
            <div class="empty"><mat-icon>hourglass_empty</mat-icon><p>Nicio rețetă înscrisă încă.@if (c.phase === 'Active') { Fii primul!}</p></div>
          } @else {
            <ol class="ranking" data-test="challenge-ranking">
              @for (e of d.ranking; track e.id) {
                <li [class.mine]="e.isMine" [attr.data-test]="'ranking-row-' + e.recipe.id">
                  <span class="rank">{{ e.rank }}</span>
                  <div class="info">
                    <a [routerLink]="link(e)">{{ e.recipe.title }}</a>
                    <div class="small muted">
                      de {{ e.user.displayName }}
                      @if (e.isMine) { · <strong>rețeta ta</strong> }
                      @if (e.isFinalist && c.phase !== 'Closed') { · <span class="tag gold">finalistă</span> }
                    </div>
                  </div>
                  <span class="count" [attr.data-test]="'ranking-count-' + e.recipe.id"><mat-icon inline>restaurant</mat-icon> {{ e.cookedInChallenge }}</span>
                </li>
              }
            </ol>
          }
        </section>
      }
    </div>
  `,
  styles: `
    .back { display: inline-flex; align-items: center; gap: 4px; margin-bottom: 12px; text-decoration: none; }
    h1 { margin: 10px 0 4px; }
    .verified { color: var(--th-info); }
    .rule { display: flex; gap: 10px; align-items: center; background: var(--th-primary-soft); border-radius: 10px; padding: 10px 12px; margin: 12px 0; }
    .rule mat-icon { color: var(--th-primary); }
    .facts { display: flex; flex-wrap: wrap; gap: 6px 16px; color: var(--th-muted); }
    .prizes { margin-top: 8px; color: var(--th-on-accent-soft); }
    .actions { display: flex; flex-wrap: wrap; gap: 10px; margin: 16px 0 4px; align-items: center; }
    .ranking { list-style: none; padding: 0; margin: 0; }
    .ranking li { display: flex; gap: 12px; align-items: center; padding: 10px 4px; border-bottom: 1px solid var(--th-border); }
    .ranking li.mine { background: var(--th-accent-soft); }
    .rank { width: 28px; text-align: center; font-weight: 700; color: var(--th-muted); }
    .info { flex: 1; min-width: 0; }
    .info a { font-weight: 600; text-decoration: none; }
    .count { white-space: nowrap; font-weight: 600; }
    .podium { display: flex; flex-direction: column; gap: 8px; }
    .place { display: flex; gap: 12px; align-items: center; padding: 10px; border-radius: 10px; background: var(--th-surface-2); text-decoration: none; color: inherit; }
    .place > div { flex: 1; }
    .medal { width: 32px; height: 32px; border-radius: 50%; display: flex; align-items: center; justify-content: center; font-weight: 700; color: var(--th-on-primary); background: var(--th-muted); }
    .p1 .medal { background: var(--th-medal-gold); } .p2 .medal { background: var(--th-medal-silver); } .p3 .medal { background: var(--th-medal-bronze); }
    .pts { color: var(--th-success); font-weight: 600; }
    mat-spinner { margin: 32px auto; }
  `
})
export class ChallengeDetailPage {
  id = input.required<string>();
  private api = inject(Api);
  private dialog = inject(MatDialog);
  private ui = inject(Ui);
  router = inject(Router);
  auth = inject(AuthStore);
  now = injectNow(1000);

  detail = signal<ChallengeDetailDto | null>(null);
  loading = signal(true);
  busy = signal(false);
  error = signal<string | null>(null);

  phaseClass = computed(() => PHASE_CLASS[this.detail()?.challenge.phase ?? ''] ?? '');
  ruleIcon = computed(() => RULE_ICON[this.detail()?.challenge.ruleType ?? ''] ?? 'rule');
  participants = computed(() => plural(this.detail()?.challenge.participants ?? 0, 'participant', 'participanți'));
  cooked = computed(() => plural(this.detail()?.challenge.totalCooked ?? 0, 'gătire', 'gătiri'));
  podium = computed(() => (this.detail()?.ranking ?? []).filter((e) => e.place != null).sort((a, b) => a.place! - b.place!));
  timeText = computed(() => {
    const c = this.detail()?.challenge;
    if (!c) return '';
    const now = this.now();
    if (c.phase === 'Active') return `Se încheie în ${countdown(c.endsAt, now)}`;
    if (c.phase === 'Scheduled') return `Începe în ${countdown(c.startsAt, now)}`;
    if (c.phase === 'Judging') return 'Se alege podiumul';
    return '';
  });
  fmt = formatDate;
  link = (e: ChallengeEntryDto) => recipeLink(e.recipe);

  constructor() {
    effect(() => {
      this.id();
      untracked(() => { this.loading.set(true); void this.load(); });
    });
  }

  async load() {
    const id = parseInt(this.id(), 10);
    if (!id) { this.error.set('Provocarea nu există.'); this.loading.set(false); return; }
    try {
      this.detail.set(await this.api.invoke(apiChallengesIdGet, { id }));
      this.error.set(null);
    } catch (e) {
      this.error.set(parseError(e).message);
    } finally {
      this.loading.set(false);
    }
  }

  openEnter() {
    const c = this.detail()!.challenge;
    this.dialog.open(EnterChallengeDialog, {
      data: { challengeId: c.id, title: c.title, ruleText: c.ruleText }, ...DIALOG.lg
    }).afterClosed().subscribe((entry) => {
      if (entry) {
        this.ui.ok(`„${entry.recipe.title}” a fost înscrisă în provocare.`);
        void this.load();
      }
    });
  }

  async closeNow() {
    const c = this.detail()!.challenge;
    const ok = await this.ui.confirm({
      title: 'Închizi provocarea acum?',
      message: `Înscrierile în „${c.title}” se opresc imediat, iar provocarea trece în jurizare. Vei alege podiumul dintre cele mai gătite 10 rețete.`,
      confirm: 'Închide acum', danger: true
    });
    if (!ok) return;
    this.busy.set(true);
    try {
      await this.api.invoke(apiChallengesIdCloseNowPost, { id: c.id });
      this.ui.ok('Provocarea a trecut în jurizare. Alege acum podiumul.');
      this.router.navigate(['/panou-influencer'], { queryParams: { jurizare: c.id } });
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.busy.set(false);
    }
  }
}
