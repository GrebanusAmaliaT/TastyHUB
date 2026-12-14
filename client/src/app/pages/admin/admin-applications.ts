import { Component, OnInit, inject, output, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Api } from '../../api/api';
import {
  apiAdminInfluencerApplicationsGet, apiAdminInfluencerApplicationsIdApprovePost, apiAdminInfluencerApplicationsIdRejectPost
} from '../../api/functions';
import { InfluencerApplicationDto } from '../../api/models';
import { Ui } from '../../core/ui.service';
import { CountPipe } from '../../shared/count.pipe';

@Component({
  selector: 'app-admin-applications',
  imports: [DatePipe, RouterLink, MatButtonModule, MatButtonToggleModule, MatIconModule, MatProgressSpinnerModule, CountPipe],
  styleUrl: './admin.scss',
  template: `
    <div class="toolbar">
      <mat-button-toggle-group [value]="status()" (change)="setStatus($event.value)" aria-label="Filtru cereri">
        <mat-button-toggle value="noi">În așteptare</mat-button-toggle>
        <mat-button-toggle value="toate">Toate</mat-button-toggle>
      </mat-button-toggle-group>
      <span class="spacer"></span>
      <span class="muted small">După aprobare, utilizatorul vede Panoul Influencer la următoarea reîmprospătare a sesiunii.</span>
    </div>
    @if (loading()) {
      <div class="center"><mat-spinner diameter="36"></mat-spinner></div>
    } @else {
      <div class="list" data-test="application-list">
        @for (a of apps(); track a.id) {
          <div class="item" [attr.data-test]="'application-' + a.id">
            <div class="item-head">
              <div class="item-title"><a [routerLink]="'/utilizator/' + a.user.id">{{ a.user.displayName }}</a></div>
              <span class="tag">{{ a.user.levelName }} · {{ a.userPoints | count:'punct':'puncte' }}</span>
              @if (a.followers != null) { <span class="tag gold">{{ a.followers | count:'urmăritor':'urmăritori' }}</span> }
              <span class="tag" [class.green]="a.status === 'Aprobată'" [class.red]="a.status === 'Respinsă'">{{ a.status }}</span>
            </div>
            <div class="small links"><strong>Rețele:</strong>
              @for (l of links(a.socialLinks); track l) {
                @if (isUrl(l)) { <a [href]="l" target="_blank" rel="noopener noreferrer">{{ l }}</a> } @else { <span>{{ l }}</span> }
                {{ ' ' }}
              }
            </div>
            <div class="quote">{{ a.motivation }}</div>
            <div class="muted small">Trimisă {{ a.createdAt | date: 'd MMM y' }}
              @if (a.decidedAt) { · decisă {{ a.decidedAt | date: 'd MMM y' }} }</div>
            @if (a.status === 'În așteptare') {
              <div class="item-actions">
                <button mat-flat-button (click)="decide(a, true)" [disabled]="busy()" data-test="application-approve">
                  <mat-icon>check</mat-icon> Aprobă
                </button>
                <button mat-stroked-button class="danger" (click)="decide(a, false)" [disabled]="busy()" data-test="application-reject">
                  <mat-icon>close</mat-icon> Respinge
                </button>
              </div>
            }
          </div>
        } @empty {
          <div class="empty"><mat-icon>campaign</mat-icon><p>Nicio cerere de Influencer {{ status() === 'noi' ? 'în așteptare' : '' }}.</p></div>
        }
      </div>
    }
  `
})
export class AdminApplications implements OnInit {
  private api = inject(Api);
  private ui = inject(Ui);
  changed = output<void>();
  apps = signal<InfluencerApplicationDto[]>([]);
  status = signal<'noi' | 'toate'>('noi');
  loading = signal(true);
  busy = signal(false);

  ngOnInit() { void this.load(); }
  setStatus(s: 'noi' | 'toate') { this.status.set(s); void this.load(); }

  links(s: string) { return s.split(/[\s,]+/).filter(Boolean); }
  isUrl(s: string) { return /^https?:\/\//i.test(s); }

  async load() {
    this.loading.set(true);
    try {
      this.apps.set(await this.api.invoke(apiAdminInfluencerApplicationsGet, { status: this.status() === 'toate' ? 'toate' : undefined }));
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.loading.set(false);
    }
  }

  async decide(a: InfluencerApplicationDto, approve: boolean) {
    const ok = await this.ui.confirm(approve
      ? { title: 'Aprobi cererea?', message: `${a.user.displayName} va primi rolul de Influencer și va putea organiza provocări.`, confirm: 'Aprobă' }
      : { title: 'Respingi cererea?', message: `${a.user.displayName} va fi notificat că cererea a fost respinsă.`, confirm: 'Respinge', danger: true });
    if (!ok) return;
    this.busy.set(true);
    try {
      await this.api.invoke(approve ? apiAdminInfluencerApplicationsIdApprovePost : apiAdminInfluencerApplicationsIdRejectPost, { id: a.id });
      this.ui.ok(approve ? `${a.user.displayName} este acum Influencer.` : 'Cererea a fost respinsă.');
      this.changed.emit();
      await this.load();
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.busy.set(false);
    }
  }
}
