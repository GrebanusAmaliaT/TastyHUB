import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { ChallengeDto } from '../../api/models';
import { countdown, plural } from '../../core/format';
import { PHASE_CLASS, RULE_ICON } from './challenge-common';

/** Cardul unei provocări (listă, Acasă, panoul Influencer). */
@Component({
  selector: 'app-challenge-card',
  imports: [RouterLink, MatIconModule],
  template: `
    @let c = challenge();
    <a class="card" [routerLink]="['/provocari', c.id]" [attr.data-test]="'challenge-card-' + c.id">
      <div class="head">
        <span class="tag" [class]="phaseClass()">{{ c.phaseLabel }}</span>
        <span class="time muted small">
          <mat-icon inline>schedule</mat-icon> {{ timeText() }}
        </span>
      </div>
      <h3>{{ c.title }}</h3>
      <div class="rule"><mat-icon inline>{{ ruleIcon() }}</mat-icon> {{ c.ruleText }}</div>
      <div class="muted small">
        organizată de <strong>{{ c.influencer.displayName }}</strong>
        @if (c.influencer.isInfluencer) { <mat-icon inline class="verified" title="Influencer verificat">verified</mat-icon> }
      </div>
      <div class="stats small">
        <span><mat-icon inline>groups</mat-icon> {{ participantsText() }}</span>
        <span><mat-icon inline>restaurant</mat-icon> {{ cookedText() }}</span>
      </div>
      @if (c.winner; as w) {
        <div class="winner" data-test="challenge-winner">
          <mat-icon>emoji_events</mat-icon>
          <div><div class="small muted">Câștigătoare</div><strong>{{ w.title }}</strong>
            <div class="small muted">de {{ w.author.displayName }}</div></div>
        </div>
      }
    </a>
  `,
  styles: `
    :host { display: block; }
    .card { display: flex; flex-direction: column; gap: 8px; height: 100%; box-sizing: border-box; background: #fff; border-radius: var(--th-card-radius);
      padding: 14px 16px; text-decoration: none; color: inherit; box-shadow: 0 1px 3px rgba(0,0,0,.1); }
    .card:hover { box-shadow: 0 4px 14px rgba(0,0,0,.14); }
    .head { display: flex; justify-content: space-between; align-items: center; gap: 8px; }
    h3 { margin: 0; font-size: 1.1rem; }
    .rule { font-size: .9rem; }
    .stats { display: flex; gap: 14px; flex-wrap: wrap; color: var(--th-muted); }
    .verified { color: #1976d2; }
    .winner { display: flex; gap: 10px; align-items: center; background: #fff8e1; border-radius: 10px; padding: 8px 10px; margin-top: auto; }
    .winner mat-icon { color: #b8860b; }
  `
})
export class ChallengeCard {
  challenge = input.required<ChallengeDto>();
  now = input<number>(Date.now());
  phaseClass = computed(() => 'tag ' + (PHASE_CLASS[this.challenge().phase] ?? ''));
  ruleIcon = computed(() => RULE_ICON[this.challenge().ruleType] ?? 'rule');
  participantsText = computed(() => plural(this.challenge().participants, 'participant', 'participanți'));
  cookedText = computed(() => plural(this.challenge().totalCooked, 'gătire', 'gătiri'));
  timeText = computed(() => {
    const c = this.challenge();
    const now = this.now();
    switch (c.phase) {
      case 'Active': return `se încheie în ${countdown(c.endsAt, now)}`;
      case 'Scheduled': return `începe în ${countdown(c.startsAt, now)}`;
      case 'Judging': return 'în jurizare';
      case 'Closed': return `încheiată pe ${new Date(c.endsAt).toLocaleDateString('ro-RO')}`;
      default: return '';
    }
  });
}
