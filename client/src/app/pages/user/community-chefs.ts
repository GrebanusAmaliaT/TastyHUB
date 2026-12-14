import { Component, inject, OnInit, signal } from '@angular/core';
import { MetaStore } from '../../core/meta.store';
import { RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Api } from '../../api/api';
import { apiUsersCommunityChefsGet } from '../../api/functions';
import { UserSummaryDto } from '../../api/models';
import { Ui } from '../../core/ui.service';
import { CountPipe } from '../../shared/count.pipe';

@Component({
  selector: 'app-community-chefs-page',
  imports: [RouterLink, MatIconModule, MatButtonModule, MatProgressSpinnerModule, CountPipe],
  template: `
    <div class="page narrow">
      <h1>Bucătarii comunității</h1>
      <p class="muted">Cei mai activi membri TastyHUB: bucătari care au atins nivelul {{ meta.topLevel()?.name }}.</p>
      @if (loading()) {
        <div class="center"><mat-spinner diameter="40"></mat-spinner></div>
      } @else if (chefs().length === 0) {
        <div class="empty" data-test="chefs-empty">
          <mat-icon>workspace_premium</mat-icon>
          <p>Aici apar bucătarii care au atins nivelul {{ meta.topLevel()?.name }} ({{ meta.topLevel()?.threshold | count:'punct':'puncte' }}). Încă nu a ajuns nimeni aici — poate vei fi tu primul!</p>
          <a mat-flat-button routerLink="/cauta">Gătește ceva acum</a>
        </div>
      } @else {
        <div class="list">
          @for (c of chefs(); track c.id) {
            <a class="panel chef" [routerLink]="['/utilizator', c.id]" [attr.data-test]="'chef-' + c.id">
              <mat-icon class="av">person</mat-icon>
              <span class="name"><strong>{{ c.displayName }}</strong>
                @if (c.isInfluencer) { <mat-icon inline class="verified">verified</mat-icon> }
                <br><span class="small muted">{{ c.levelName }}</span></span>
              <mat-icon>chevron_right</mat-icon>
            </a>
          }
        </div>
      }
    </div>
  `,
  styles: `
    .list { display: flex; flex-direction: column; gap: 10px; }
    .chef { display: flex; align-items: center; gap: 12px; text-decoration: none; color: inherit; margin: 0; }
    .av { color: var(--th-primary); } .name { flex: 1; } .verified { color: var(--th-info); }
  `
})
export class CommunityChefsPage implements OnInit {
  meta = inject(MetaStore);
  private metaLoad = this.meta.loadMeta().catch(() => undefined);
  private api = inject(Api);
  private ui = inject(Ui);
  chefs = signal<UserSummaryDto[]>([]);
  loading = signal(true);

  async ngOnInit() {
    try {
      this.chefs.set(await this.api.invoke(apiUsersCommunityChefsGet));
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.loading.set(false);
    }
  }
}
