import { Component, computed, inject, signal } from '@angular/core';
import { MetaStore } from '../../core/meta.store';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { MatTabsModule } from '@angular/material/tabs';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Api } from '../../api/api';
import { apiChallengesIdCancelPost, apiChallengesIdCloseNowPost, apiChallengesIdGet, apiChallengesMineGet, apiNotificationsGet } from '../../api/functions';
import { ChallengeDto, NotificationDto } from '../../api/models';
import { AuthStore } from '../../core/auth.store';
import { parseError } from '../../core/errors';
import { relativeTime } from '../../core/format';
import { Ui } from '../../core/ui.service';
import { ChallengeCard } from '../challenges/challenge-card';
import { injectNow } from '../challenges/challenge-common';
import { ChallengeForm } from './challenge-form';
import { Judging } from './judging';

const TAB_MINE = 0, TAB_NEW = 1, TAB_JUDGE = 2, TAB_THEMES = 3;

/** E12 — Panou Influencer: provocările mele, provocare nouă, jurizare, teme propuse. */
@Component({
  selector: 'app-influencer-panel',
  imports: [RouterLink, FormsModule, MatTabsModule, MatButtonModule, MatIconModule, MatFormFieldModule, MatSelectModule,
    MatProgressSpinnerModule, ChallengeCard, ChallengeForm, Judging],
  template: `
    <div class="page">
      <h1>Panou Influencer</h1>
      <p class="muted">Organizează provocări tematice, urmărește înscrierile și alege podiumul.</p>

      <mat-tab-group [selectedIndex]="tab()" (selectedIndexChange)="tab.set($event)" mat-stretch-tabs="false" animationDuration="0">
        <mat-tab label="Provocările mele" labelClass="tab-mine">
          <div class="tab-body">
            @if (loading()) {
              <mat-spinner diameter="40"></mat-spinner>
            } @else if (error()) {
              <div class="form-error">{{ error() }}</div>
            } @else if (mine().length === 0) {
              <div class="empty">
                <mat-icon>campaign</mat-icon><p>Nu ai organizat încă nicio provocare.</p>
                <button mat-flat-button (click)="tab.set(1)">Creează prima provocare</button>
              </div>
            } @else {
              <div class="card-grid" data-test="my-challenges">
                @for (c of mine(); track c.id) {
                  <div class="item">
                    <app-challenge-card [challenge]="c" [now]="now()" />
                    <div class="item-actions">
                      @switch (c.phase) {
                        @case ('Active') {
                          <button mat-stroked-button (click)="closeNow(c)" [disabled]="busy()" [attr.data-test]="'close-now-' + c.id">
                            <mat-icon>stop_circle</mat-icon> Închide provocarea acum
                          </button>
                        }
                        @case ('Judging') {
                          <button mat-flat-button (click)="openJudging(c)" [attr.data-test]="'judge-' + c.id">
                            <mat-icon>gavel</mat-icon> Alege podiumul
                          </button>
                        }
                        @case ('Scheduled') {
                          <button mat-stroked-button (click)="cancel(c)" [disabled]="busy()" [attr.data-test]="'cancel-' + c.id">
                            <mat-icon>cancel</mat-icon> Anulează
                          </button>
                        }
                      }
                    </div>
                  </div>
                }
              </div>
            }
          </div>
        </mat-tab>

        <mat-tab label="Provocare nouă" labelClass="tab-new">
          <div class="tab-body narrow panel">
            <app-challenge-form (created)="onCreated($event)" />
          </div>
        </mat-tab>

        <mat-tab labelClass="tab-judging">
          <ng-template mat-tab-label>
            Jurizare
            @if (judgeable().length) { <span class="count">{{ judgeable().length }}</span> }
          </ng-template>
          <div class="tab-body">
            @if (judgeable().length === 0) {
              <div class="empty">
                <mat-icon>gavel</mat-icon>
                <p>Nicio provocare nu așteaptă jurizarea. O provocare intră în jurizare la data de final
                  sau când apeși „Închide provocarea acum”.</p>
              </div>
            } @else {
              @if (judgeable().length > 1) {
                <mat-form-field class="pick">
                  <mat-label>Provocarea</mat-label>
                  <mat-select [ngModel]="judgingId()" (ngModelChange)="judgingId.set($event)" data-test="judge-select">
                    @for (c of judgeable(); track c.id) { <mat-option [value]="c.id">{{ c.title }}</mat-option> }
                  </mat-select>
                </mat-form-field>
              }
              @if (judging(); as jc) {
                <div class="panel"><app-judging [challenge]="jc" (done)="onJudged(jc.id)" /></div>
              }
            }
          </div>
        </mat-tab>

        <mat-tab label="Teme propuse" labelClass="tab-themes">
          <div class="tab-body narrow">
            <p class="muted small">Bucătarii de nivel {{ meta.themeProposalLevel()?.name }} îți pot propune teme pentru provocări noi.
              Propunerile ajung ca notificări.</p>
            @if (themes().length === 0) {
              <div class="empty"><mat-icon>lightbulb</mat-icon><p>Nu ai primit încă propuneri de teme.</p>
                <a mat-button routerLink="/notificari">Vezi toate notificările</a></div>
            } @else {
              <ul class="themes" data-test="theme-proposals">
                @for (n of themes(); track n.id) {
                  <li class="panel">
                    <mat-icon>lightbulb</mat-icon>
                    <div><div>{{ n.message }}</div><div class="small muted">{{ ago(n.createdAt) }}</div></div>
                  </li>
                }
              </ul>
            }
          </div>
        </mat-tab>
      </mat-tab-group>
    </div>
  `,
  styles: `
    .tab-body { padding: 16px 0; }
    .tab-body.narrow { max-width: 720px; }
    .tab-body.panel { padding: 16px; margin-top: 16px; }
    .item { display: flex; flex-direction: column; gap: 8px; }
    .item app-challenge-card { flex: 1; }
    .item-actions { display: flex; gap: 8px; flex-wrap: wrap; min-height: 4px; }
    .count { background: var(--th-primary); color: var(--th-on-primary); border-radius: 999px; padding: 0 7px; font-size: .75rem; margin-left: 6px; }
    .pick { max-width: 480px; }
    .themes { list-style: none; padding: 0; margin: 0; }
    .themes li { display: flex; gap: 12px; align-items: flex-start; margin-bottom: 8px; }
    .themes mat-icon { color: var(--th-star); }
    mat-spinner { margin: 32px auto; }
  `
})
export class InfluencerPanelPage {
  meta = inject(MetaStore);
  private metaLoad = this.meta.loadMeta().catch(() => undefined);
  private api = inject(Api);
  private ui = inject(Ui);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  auth = inject(AuthStore);
  now = injectNow(30000);
  tab = signal(TAB_MINE);

  mine = signal<ChallengeDto[]>([]);
  extra = signal<ChallengeDto | null>(null); // provocare a altcuiva, jurizată de Admin
  themes = signal<NotificationDto[]>([]);
  loading = signal(true);
  busy = signal(false);
  error = signal<string | null>(null);
  judgingId = signal<number | null>(null);

  /** Provocarea tocmai jurizată rămâne afișată (cu confirmarea) până la părăsirea paginii. */
  judgedId = signal<number | null>(null);
  judgeable = computed(() => {
    const list = this.mine().filter((c) => c.phase === 'Judging' || c.id === this.judgedId());
    const x = this.extra();
    return x && (x.phase === 'Judging' || x.id === this.judgedId()) && !list.some((c) => c.id === x.id) ? [x, ...list] : list;
  });
  judging = computed(() => this.judgeable().find((c) => c.id === this.judgingId()) ?? this.judgeable()[0] ?? null);
  ago = relativeTime;

  constructor() {
    const q = this.route.snapshot.queryParamMap;
    const jid = parseInt(q.get('jurizare') ?? '', 10);
    if (jid) { this.judgingId.set(jid); this.tab.set(TAB_JUDGE); }
    if (q.get('tab') === 'nou') this.tab.set(TAB_NEW);
    if (q.get('tab') === 'teme') this.tab.set(TAB_THEMES);
    void this.load(jid || null);
    void this.loadThemes();
  }

  async load(extraId: number | null = null) {
    this.error.set(null);
    try {
      const mine = await this.api.invoke(apiChallengesMineGet);
      this.mine.set(mine);
      if (extraId && !mine.some((c) => c.id === extraId)) {
        try { this.extra.set((await this.api.invoke(apiChallengesIdGet, { id: extraId })).challenge); } catch { /* ignorăm */ }
      }
    } catch (e) {
      this.error.set(parseError(e).message);
    } finally {
      this.loading.set(false);
    }
  }

  async loadThemes() {
    try {
      const all = await this.api.invoke(apiNotificationsGet, { take: 100 });
      this.themes.set(all.filter((n) => n.type === 'propunere_tema'));
    } catch { /* opțional */ }
  }

  openJudging(c: ChallengeDto) {
    this.judgingId.set(c.id);
    this.tab.set(TAB_JUDGE);
  }

  async closeNow(c: ChallengeDto) {
    const ok = await this.ui.confirm({
      title: 'Închizi provocarea acum?',
      message: `Înscrierile în „${c.title}” se opresc imediat, iar provocarea trece în jurizare.`,
      confirm: 'Închide acum', danger: true
    });
    if (!ok) return;
    this.busy.set(true);
    try {
      await this.api.invoke(apiChallengesIdCloseNowPost, { id: c.id });
      await this.load();
      this.ui.ok('Provocarea a trecut în jurizare. Alege podiumul.');
      this.openJudging(c);
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.busy.set(false);
    }
  }

  async cancel(c: ChallengeDto) {
    const ok = await this.ui.confirm({
      title: 'Anulezi provocarea?', message: `„${c.title}” nu a început încă. După anulare nu va mai apărea în listă.`,
      confirm: 'Anulează provocarea', cancel: 'Înapoi', danger: true
    });
    if (!ok) return;
    this.busy.set(true);
    try {
      await this.api.invoke(apiChallengesIdCancelPost, { id: c.id });
      await this.load();
      this.ui.ok('Provocarea a fost anulată.');
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.busy.set(false);
    }
  }

  async onCreated(c: ChallengeDto) {
    this.ui.ok(`Provocarea „${c.title}” a fost publicată.`);
    await this.load();
    this.tab.set(TAB_MINE);
  }

  onJudged(id: number) {
    this.judgedId.set(id);
    this.judgingId.set(id);
    void this.load();
  }
}
