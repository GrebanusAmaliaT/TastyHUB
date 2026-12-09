import { Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatTabsModule } from '@angular/material/tabs';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Api } from '../../api/api';
import { apiChallengesGet } from '../../api/functions';
import { ChallengeDto } from '../../api/models';
import { AuthStore } from '../../core/auth.store';
import { parseError } from '../../core/errors';
import { ChallengeCard } from './challenge-card';
import { injectNow } from './challenge-common';

const TABS = [
  { filter: 'active', label: 'Active', empty: 'Nu există nicio provocare activă acum. Revino curând!' },
  { filter: 'viitoare', label: 'Viitoare', empty: 'Nu există provocări programate.' },
  { filter: 'incheiate', label: 'Încheiate', empty: 'Încă nu s-a încheiat nicio provocare.' }
];

/** E8 — Provocări: active, viitoare și încheiate. */
@Component({
  selector: 'app-challenges',
  imports: [MatTabsModule, MatIconModule, MatButtonModule, MatProgressSpinnerModule, RouterLink, ChallengeCard],
  template: `
    <div class="page">
      <div class="row">
        <h1>Provocări</h1>
        <span class="spacer"></span>
        @if (auth.isOrganizer()) {
          <a mat-stroked-button routerLink="/panou-influencer" data-test="to-influencer-panel"><mat-icon>campaign</mat-icon> Panou Influencer</a>
        }
      </div>
      <p class="muted">Provocări tematice organizate de Influenceri. Înscrie o rețetă proprie care respectă regula;
        cele mai gătite rețete ajung în finală, iar organizatorul alege podiumul.</p>

      <mat-tab-group [selectedIndex]="tabIndex()" (selectedIndexChange)="selectTab($event)" mat-stretch-tabs="false">
        @for (t of tabs; track t.filter) {
          <mat-tab [label]="t.label" [labelClass]="'tab-' + t.filter"></mat-tab>
        }
      </mat-tab-group>

      <div class="content">
        @if (loading()) {
          <div class="center"><mat-spinner diameter="40"></mat-spinner></div>
        } @else if (error()) {
          <div class="form-error">{{ error() }}</div>
        } @else if (items().length === 0) {
          <div class="empty"><mat-icon>emoji_events</mat-icon><p>{{ tabs[tabIndex()].empty }}</p></div>
        } @else {
          <div class="card-grid" data-test="challenge-list">
            @for (c of items(); track c.id) { <app-challenge-card [challenge]="c" [now]="now()" /> }
          </div>
        }
      </div>
    </div>
  `,
  styles: `.content { margin-top: 16px; } mat-spinner { margin: 32px auto; }`
})
export class ChallengesPage {
  private api = inject(Api);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  auth = inject(AuthStore);
  tabs = TABS;
  now = injectNow(30000);
  tabIndex = signal(0);
  items = signal<ChallengeDto[]>([]);
  loading = signal(true);
  error = signal<string | null>(null);

  constructor() {
    this.route.queryParamMap.subscribe((q) => {
      const i = Math.max(0, TABS.findIndex((t) => t.filter === q.get('tab')));
      this.tabIndex.set(i);
      void this.load();
    });
  }

  selectTab(i: number) {
    this.router.navigate([], { queryParams: { tab: i === 0 ? null : TABS[i].filter }, replaceUrl: true });
  }

  async load() {
    this.loading.set(true);
    this.error.set(null);
    try {
      this.items.set(await this.api.invoke(apiChallengesGet, { filter: TABS[this.tabIndex()].filter }));
    } catch (e) {
      this.error.set(parseError(e).message);
    } finally {
      this.loading.set(false);
    }
  }
}
