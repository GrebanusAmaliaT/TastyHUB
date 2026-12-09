import { Component, OnInit, inject, output, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Api } from '../../api/api';
import { apiAdminReportsGet, apiAdminReportsTargetTypeTargetIdResolvePost } from '../../api/functions';
import { ReportGroupDto } from '../../api/models';
import { Ui } from '../../core/ui.service';

type Action = 'ascunde' | 'reafiseaza' | 'sterge' | 'respinge';

const LABELS: Record<Action, string> = {
  ascunde: 'Conținutul a fost ascuns.',
  reafiseaza: 'Conținutul este din nou vizibil.',
  sterge: 'Conținutul a fost șters.',
  respinge: 'Raportările au fost respinse.'
};

@Component({
  selector: 'app-admin-reports',
  imports: [DatePipe, RouterLink, MatButtonModule, MatButtonToggleModule, MatIconModule, MatProgressSpinnerModule],
  styleUrl: './admin.scss',
  template: `
    <div class="toolbar">
      <mat-button-toggle-group [value]="status()" (change)="setStatus($event.value)" aria-label="Filtru raportări">
        <mat-button-toggle value="noi" data-test="reports-pending">În așteptare</mat-button-toggle>
        <mat-button-toggle value="toate" data-test="reports-all">Toate</mat-button-toggle>
      </mat-button-toggle-group>
      <span class="spacer"></span>
      <span class="muted small">O rețetă sau o evaluare cu 3 raportări este ascunsă automat până la decizia ta.</span>
    </div>

    @if (loading()) {
      <div class="center"><mat-spinner diameter="36"></mat-spinner></div>
    } @else {
      <div class="list" data-test="report-list">
        @for (g of groups(); track g.targetType + g.targetId) {
          <div class="item" [class.dim]="g.status !== 'În așteptare'" [attr.data-test]="'report-' + g.targetType + '-' + g.targetId">
            <div class="item-head">
              <span class="tag">{{ g.targetType === 'recipe' ? 'Rețetă' : 'Evaluare' }}</span>
              <div class="item-title">
                @if (g.targetLink) { <a [routerLink]="g.targetLink">{{ g.targetTitle }}</a> } @else { {{ g.targetTitle }} }
              </div>
              <span class="tag" [class.red]="g.targetStatus === 'Ascunsă' || g.targetStatus === 'Ștearsă'"
                    [class.green]="g.targetStatus === 'Publicată' || g.targetStatus === 'Vizibilă'" data-test="report-target-status">
                {{ g.targetStatus }}
              </span>
              <span class="tag gold">{{ g.reportCount }} {{ g.reportCount === 1 ? 'raportare' : 'raportări' }}</span>
            </div>
            @if (g.targetText) { <div class="quote">{{ g.targetText }}</div> }
            <div class="small"><strong>Motive:</strong></div>
            <ul class="reasons">
              @for (r of g.reasons; track $index) { <li>{{ r }} <span class="muted">— {{ g.reporters[$index] }}</span></li> }
            </ul>
            <div class="muted small">Prima raportare: {{ g.firstReportedAt | date: 'd MMM y, HH:mm' }} · {{ g.status }}</div>
            @if (g.status === 'În așteptare') {
              <div class="item-actions">
                @if (g.targetStatus === 'Publicată' || g.targetStatus === 'Vizibilă') {
                  <button mat-stroked-button (click)="resolve(g, 'ascunde')" [disabled]="busy()" data-test="report-hide">
                    <mat-icon>visibility_off</mat-icon> Ascunde
                  </button>
                }
                @if (g.targetStatus === 'Ascunsă') {
                  <button mat-stroked-button (click)="resolve(g, 'reafiseaza')" [disabled]="busy()" data-test="report-show">
                    <mat-icon>visibility</mat-icon> Reafișează
                  </button>
                }
                <button mat-stroked-button class="danger" (click)="resolve(g, 'sterge')" [disabled]="busy()" data-test="report-delete">
                  <mat-icon>delete</mat-icon> Șterge
                </button>
                <button mat-button (click)="resolve(g, 'respinge')" [disabled]="busy()" data-test="report-reject">
                  <mat-icon>block</mat-icon> Respinge raportările
                </button>
              </div>
            }
          </div>
        } @empty {
          <div class="empty"><mat-icon>verified_user</mat-icon><p>Nicio raportare {{ status() === 'noi' ? 'în așteptare' : '' }}. Comunitatea e liniștită.</p></div>
        }
      </div>
    }
  `
})
export class AdminReports implements OnInit {
  private api = inject(Api);
  private ui = inject(Ui);
  changed = output<void>();
  groups = signal<ReportGroupDto[]>([]);
  status = signal<'noi' | 'toate'>('noi');
  loading = signal(true);
  busy = signal(false);

  ngOnInit() { void this.load(); }

  setStatus(s: 'noi' | 'toate') { this.status.set(s); void this.load(); }

  async load() {
    this.loading.set(true);
    try {
      this.groups.set(await this.api.invoke(apiAdminReportsGet, { status: this.status() === 'toate' ? 'toate' : undefined }));
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.loading.set(false);
    }
  }

  async resolve(g: ReportGroupDto, action: Action) {
    if (action === 'sterge') {
      const ok = await this.ui.confirm({
        title: g.targetType === 'recipe' ? 'Ștergi rețeta?' : 'Ștergi evaluarea?',
        message: g.targetType === 'recipe'
          ? `„${g.targetTitle}” va fi ștearsă definitiv, iar punctele obținute de autor cu ea vor fi retrase. Autorul va fi notificat.`
          : 'Evaluarea va fi ștearsă definitiv, iar ratingul rețetei va fi recalculat.',
        confirm: 'Șterge', danger: true
      });
      if (!ok) return;
    }
    this.busy.set(true);
    try {
      await this.api.invoke(apiAdminReportsTargetTypeTargetIdResolvePost, { targetType: g.targetType, targetId: g.targetId, body: { action } });
      this.ui.ok(LABELS[action]);
      this.changed.emit();
      await this.load();
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.busy.set(false);
    }
  }
}
