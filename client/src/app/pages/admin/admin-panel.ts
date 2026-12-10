import { Component, OnInit, inject, signal } from '@angular/core';
import { MatTabsModule } from '@angular/material/tabs';
import { MatIconModule } from '@angular/material/icon';
import { Api } from '../../api/api';
import { apiAdminStatsGet } from '../../api/functions';
import { AdminStatsDto } from '../../api/models';
import { AdminReports } from './admin-reports';
import { AdminIngredients } from './admin-ingredients';
import { AdminFreeText } from './admin-free-text';
import { AdminCategories } from './admin-categories';
import { AdminUsers } from './admin-users';
import { AdminApplications } from './admin-applications';

/** E13 — Panoul Administratorului: raportări, dicționar, text liber, categorii, utilizatori, cereri de Influencer. */
@Component({
  selector: 'app-admin-panel',
  imports: [MatTabsModule, MatIconModule, AdminReports, AdminIngredients, AdminFreeText, AdminCategories, AdminUsers, AdminApplications],
  template: `
    <div class="page">
      <h1>Panou Administrator</h1>
      @if (stats(); as s) {
        <div class="stats" data-test="admin-stats">
          <div class="stat"><span class="n">{{ s.users }}</span><span>utilizatori</span></div>
          <div class="stat"><span class="n">{{ s.recipes }}</span><span>rețete publicate</span></div>
          <div class="stat"><span class="n">{{ s.hiddenRecipes }}</span><span>rețete ascunse</span></div>
          <div class="stat" [class.warn]="s.pendingReports > 0"><span class="n">{{ s.pendingReports }}</span><span>raportări noi</span></div>
          <div class="stat" [class.warn]="s.pendingApplications > 0"><span class="n">{{ s.pendingApplications }}</span><span>cereri Influencer</span></div>
          <div class="stat" [class.warn]="s.freeTextPending > 0"><span class="n">{{ s.freeTextPending }}</span><span>ingrediente text liber</span></div>
          <div class="stat"><span class="n">{{ s.cookedTotal }}</span><span>gătiri</span></div>
        </div>
      }

      <mat-tab-group mat-stretch-tabs="false" mat-align-tabs="start" [selectedIndex]="tab()" (selectedIndexChange)="tab.set($event)"
                     animationDuration="150ms" class="tabs">
        <mat-tab>
          <ng-template mat-tab-label><span data-test="tab-reports">Raportări @if (stats()?.pendingReports) { ({{ stats()?.pendingReports }}) }</span></ng-template>
          <ng-template matTabContent><app-admin-reports (changed)="loadStats()" /></ng-template>
        </mat-tab>
        <mat-tab>
          <ng-template mat-tab-label><span data-test="tab-ingredients">Ingrediente</span></ng-template>
          <ng-template matTabContent><app-admin-ingredients (changed)="loadStats()" /></ng-template>
        </mat-tab>
        <mat-tab>
          <ng-template mat-tab-label><span data-test="tab-free-text">Text liber @if (stats()?.freeTextPending) { ({{ stats()?.freeTextPending }}) }</span></ng-template>
          <ng-template matTabContent><app-admin-free-text (changed)="loadStats()" /></ng-template>
        </mat-tab>
        <mat-tab>
          <ng-template mat-tab-label><span data-test="tab-categories">Categorii</span></ng-template>
          <ng-template matTabContent><app-admin-categories /></ng-template>
        </mat-tab>
        <mat-tab>
          <ng-template mat-tab-label><span data-test="tab-users">Utilizatori</span></ng-template>
          <ng-template matTabContent><app-admin-users (changed)="loadStats()" /></ng-template>
        </mat-tab>
        <mat-tab>
          <ng-template mat-tab-label><span data-test="tab-applications">Cereri Influencer @if (stats()?.pendingApplications) { ({{ stats()?.pendingApplications }}) }</span></ng-template>
          <ng-template matTabContent><app-admin-applications (changed)="loadStats()" /></ng-template>
        </mat-tab>
      </mat-tab-group>
    </div>
  `,
  styles: `
    @use 'breakpoints' as bp;
    .stats { display: grid; grid-template-columns: repeat(auto-fill, minmax(130px, 1fr)); gap: 10px; margin-bottom: 16px; }
    .stat { background: var(--th-surface); border-radius: 12px; padding: 10px 12px; box-shadow: var(--th-shadow-1); display: flex; flex-direction: column; font-size: .85rem; color: var(--th-muted); }
    .stat .n { font-size: 1.5rem; font-weight: 700; color: var(--th-text); }
    .stat.warn .n { color: var(--th-primary); }
    @include bp.phone { .stats { grid-template-columns: repeat(2, 1fr); } }
    .tabs { margin-top: 8px; }
  `
})
export class AdminPanelPage implements OnInit {
  private api = inject(Api);
  stats = signal<AdminStatsDto | null>(null);
  tab = signal(0);

  ngOnInit() { void this.loadStats(); }

  async loadStats() {
    try {
      this.stats.set(await this.api.invoke(apiAdminStatsGet));
    } catch {
      /* statisticile sunt opționale */
    }
  }
}
