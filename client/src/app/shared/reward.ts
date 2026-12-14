import { Component, inject } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { CookResultDto } from '../api/models';
import { CountPipe } from './count.pipe';

/** Dialogul afișat după „Am gătit-o!”: puncte, insigne noi, nivel nou. */
@Component({
  selector: 'app-reward-dialog',
  imports: [MatDialogModule, MatButtonModule, MatIconModule, RouterLink, CountPipe],
  template: `
    <h2 mat-dialog-title>Poftă bună! 🎉</h2>
    <mat-dialog-content data-test="reward-dialog">
      <p>{{ data.result.message }}</p>
      @if (!data.simple) {
        @if (data.result.pointsEarned > 0) {
          <p class="points" data-test="reward-points">+{{ data.result.pointsEarned | count:'punct':'puncte' }}</p>
        }
        @if (data.result.antiWaste) {
          <p class="tag green"><mat-icon inline>spa</mat-icon> Gătit anti-risipă (din cămară)</p>
        }
        @for (b of data.result.newBadges; track b) {
          <p class="badge" data-test="reward-badge"><mat-icon inline>military_tech</mat-icon> Insignă nouă: <strong>{{ b }}</strong></p>
        }
        @if (data.result.newLevel) {
          <p class="badge" data-test="reward-level"><mat-icon inline>trending_up</mat-icon> Nivel nou: <strong>{{ data.result.newLevel }}</strong></p>
        }
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      @if (!data.simple) { <a mat-button routerLink="/profil" mat-dialog-close>Vezi profilul</a> }
      <button mat-flat-button mat-dialog-close data-test="reward-close">Super!</button>
    </mat-dialog-actions>
  `,
  styles: `
    .points { font-size: 1.6rem; font-weight: 700; color: var(--th-success); margin: 8px 0; }
    .badge { font-size: 1.05rem; }
    .badge mat-icon { color: var(--th-medal-gold); }
  `
})
export class RewardDialog {
  data = inject<{ result: CookResultDto; simple: boolean }>(MAT_DIALOG_DATA);
}
