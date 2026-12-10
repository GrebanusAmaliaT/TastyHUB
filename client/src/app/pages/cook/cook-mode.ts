import { Component, HostListener, OnDestroy, computed, effect, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatDialog } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';
import { Api } from '../../api/api';
import { apiRecipesIdCookedPost, apiRecipesIdGet } from '../../api/functions';
import { RecipeDetailDto, RecipeIngredientDto } from '../../api/models';
import { AuthStore } from '../../core/auth.store';
import { NotificationsStore } from '../../core/notifications.store';
import { PantryStore } from '../../core/pantry.store';
import { MetaStore } from '../../core/meta.store';
import { Ui, DIALOG } from '../../core/ui.service';
import { quantity, recipeLink, unitLabel } from '../../core/format';
import { RewardDialog } from '../../shared/reward';
import { CookDialog } from '../recipe/dialogs';

/** E4 Mod de gătit: un pas pe ecran, text mare, butoane de 48px, ecranul nu se stinge (Wake Lock). */
@Component({
  selector: 'app-cook-mode',
  imports: [RouterLink, MatButtonModule, MatIconModule, MatProgressBarModule],
  template: `
    @if (recipe(); as r) {
      <div class="cook">
        <header class="row">
          <a mat-icon-button [routerLink]="back()" aria-label="Închide modul de gătit" data-test="cook-close"><mat-icon>close</mat-icon></a>
          <div class="t">
            <div class="title">{{ r.title }}</div>
            <div class="muted small">{{ portions() }} {{ portions() === 1 ? 'porție' : 'porții' }}
              @if (wakeLock()) { · ecranul rămâne aprins }</div>
          </div>
          <span class="spacer"></span>
          <button mat-stroked-button (click)="showIngredients.set(!showIngredients())" data-test="cook-ingredients">
            <mat-icon>list</mat-icon> Ingrediente</button>
        </header>
        <mat-progress-bar mode="determinate" [value]="progress()" />

        @if (showIngredients()) {
          <section class="ingredients">
            <ul>
              @for (i of r.ingredients; track i.id) {
                <li><strong>{{ qty(i) }}</strong> {{ i.name }} @if (i.isOptional) { <span class="muted">(opțional)</span> }</li>
              }
            </ul>
          </section>
        }

        @if (step() < r.steps.length) {
          <main class="step" aria-live="polite">
            <div class="num" data-test="cook-step-number">Pasul {{ step() + 1 }} din {{ r.steps.length }}</div>
            <p class="text" data-test="cook-step-text">{{ r.steps[step()].text }}</p>
            @if (timerMinutes(); as m) {
              <div class="timer">
                @if (remaining() === null) {
                  <button mat-stroked-button class="big" (click)="startTimer(m)"><mat-icon>timer</mat-icon> Pornește un cronometru de {{ m }} min</button>
                } @else {
                  <span class="clock" [class.done]="remaining() === 0">{{ clock() }}</span>
                  <button mat-button (click)="stopTimer()">Oprește</button>
                }
              </div>
            }
          </main>
        } @else {
          <main class="step done" data-test="cook-finished">
            <mat-icon class="big-icon">celebration</mat-icon>
            <p class="text">Gata! Poftă bună!</p>
            @if (r.hasCooked || cooked()) {
              <p class="muted">Ai marcat deja rețeta ca gătită.</p>
            } @else if (!isAuthor()) {
              <button mat-flat-button class="big" (click)="markCooked()" data-test="cook-mark-cooked"><mat-icon>restaurant</mat-icon> Am gătit-o!</button>
            }
            <a mat-button [routerLink]="back()">Înapoi la rețetă</a>
          </main>
        }

        <footer class="nav">
          <button mat-stroked-button class="big" (click)="prev()" [disabled]="step() === 0" data-test="cook-prev"><mat-icon>arrow_back</mat-icon> Înapoi</button>
          @if (step() < r.steps.length) {
            <button mat-flat-button class="big" (click)="next()" data-test="cook-next">
              {{ step() === r.steps.length - 1 ? 'Termină' : 'Pasul următor' }} <mat-icon iconPositionEnd>arrow_forward</mat-icon></button>
          }
        </footer>
      </div>
    } @else {
      <p class="page muted center">Se încarcă…</p>
    }
  `,
  styles: `
    @use 'breakpoints' as bp;
    .cook { min-height: calc(100dvh - var(--th-topbar-height)); display: flex; flex-direction: column; background: var(--th-surface); max-width: var(--th-page-narrow); margin: 0 auto; }
    header { padding: 8px 12px; gap: 8px; flex-wrap: nowrap; }
    .t { min-width: 0; }
    .title { font-weight: 600; font-size: 1.1rem; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .ingredients { background: var(--th-surface-2); padding: 8px 20px; font-size: 1.1rem; }
    .ingredients li { margin: 6px 0; }
    .step { flex: 1; padding: 24px 20px; display: flex; flex-direction: column; gap: 16px; }
    .step.done { align-items: center; text-align: center; justify-content: center; }
    .num { color: var(--th-primary); font-weight: 700; font-size: 1.1rem; }
    .text { font-size: 1.5rem; line-height: 1.5; margin: 0; }
    @include bp.phone { .text { font-size: 1.3rem; } }
    .big-icon { font-size: 72px; width: 72px; height: 72px; color: var(--th-primary); }
    .timer { display: flex; align-items: center; gap: 12px; }
    .clock { font-size: 2rem; font-variant-numeric: tabular-nums; font-weight: 700; }
    .clock.done { color: var(--th-danger); }
    .nav { position: sticky; bottom: var(--th-bottomnav-height); display: flex; gap: 12px; padding: 12px; background: var(--th-surface); border-top: 1px solid var(--th-border); }
    .nav button { flex: 1; min-height: 56px; font-size: 1.05rem; }
    @include bp.desktop { .nav { bottom: 0; } }
  `
})
export class CookModePage implements OnDestroy {
  idslug = input.required<string>();
  portii = input<string | undefined>();
  private api = inject(Api);
  private router = inject(Router);
  private dialog = inject(MatDialog);
  private ui = inject(Ui);
  private auth = inject(AuthStore);
  private notif = inject(NotificationsStore);
  private pantry = inject(PantryStore);
  private meta = inject(MetaStore);

  recipe = signal<RecipeDetailDto | null>(null);
  step = signal(0);
  showIngredients = signal(false);
  wakeLock = signal(false);
  cooked = signal(false);
  remaining = signal<number | null>(null);
  private lock: any = null;
  private timer?: ReturnType<typeof setInterval>;

  portions = computed(() => {
    const p = Number(this.portii());
    return p >= 1 && p <= 50 ? p : this.recipe()?.servings ?? 1;
  });
  progress = computed(() => { const r = this.recipe(); return r ? (this.step() / r.steps.length) * 100 : 0; });
  isAuthor = computed(() => this.recipe()?.author.id === this.auth.user()?.id);
  timerMinutes = computed(() => {
    const r = this.recipe();
    if (!r || this.step() >= r.steps.length) return null;
    const m = r.steps[this.step()].text.match(/(\d+)\s*(?:-\s*\d+\s*)?(?:de\s+)?minute/i);
    const n = m ? Number(m[1]) : 0;
    return n > 0 && n <= 240 ? n : null;
  });
  clock = computed(() => {
    const s = this.remaining() ?? 0;
    return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`;
  });

  constructor() {
    void this.meta.loadMeta();
    effect(() => { void this.load(this.idslug()); });
    void this.requestWakeLock();
    document.addEventListener('visibilitychange', this.onVisibility);
  }

  ngOnDestroy() {
    document.removeEventListener('visibilitychange', this.onVisibility);
    clearInterval(this.timer);
    try { this.lock?.release(); } catch { /* ignorăm */ }
  }

  private onVisibility = () => { if (document.visibilityState === 'visible') void this.requestWakeLock(); };

  private async requestWakeLock() {
    try {
      const wl = (navigator as any).wakeLock;
      if (!wl) return;
      this.lock = await wl.request('screen');
      this.wakeLock.set(true);
      this.lock.addEventListener?.('release', () => this.wakeLock.set(false));
    } catch { this.wakeLock.set(false); }
  }

  async load(idslug: string) {
    const id = parseInt(idslug, 10);
    try { this.recipe.set(await this.api.invoke(apiRecipesIdGet, { id })); }
    catch (e) { this.ui.error(e); void this.router.navigateByUrl('/'); }
  }

  back() { const r = this.recipe(); return r ? recipeLink(r) : '/'; }

  qty(i: RecipeIngredientDto) {
    const q = (i.quantity * this.portions()) / (this.recipe()?.servings ?? 1);
    return `${quantity(q, i.unit)} ${unitLabel(i.unit, q)}`;
  }

  next() { const r = this.recipe(); if (r && this.step() < r.steps.length) { this.step.update((s) => s + 1); this.stopTimer(); } }
  prev() { if (this.step() > 0) { this.step.update((s) => s - 1); this.stopTimer(); } }

  @HostListener('document:keydown', ['$event'])
  onKey(e: KeyboardEvent) {
    if ((e.target as HTMLElement)?.tagName === 'INPUT' || (e.target as HTMLElement)?.tagName === 'TEXTAREA') return;
    if (e.key === 'ArrowRight') this.next();
    if (e.key === 'ArrowLeft') this.prev();
  }

  startTimer(min: number) {
    this.remaining.set(min * 60);
    clearInterval(this.timer);
    this.timer = setInterval(() => {
      const r = (this.remaining() ?? 0) - 1;
      this.remaining.set(Math.max(0, r));
      if (r <= 0) {
        clearInterval(this.timer);
        try { navigator.vibrate?.([300, 150, 300]); } catch { /* ignorăm */ }
        this.ui.info('Cronometrul s-a terminat!', 8000);
      }
    }, 1000);
  }

  stopTimer() { clearInterval(this.timer); this.remaining.set(null); }

  async markCooked() {
    if (!this.auth.isLoggedIn()) {
      void this.router.navigate(['/autentificare'], { queryParams: { returnUrl: this.back() } });
      return;
    }
    const r = this.recipe()!;
    const have = this.meta.expandPantry(this.pantry.ids());
    const main = r.ingredients.filter((i) => !i.isOptional);
    const ok = main.filter((i) => i.isBasic || (i.ingredientId != null && have.has(i.ingredientId))).length;
    const pct = this.pantry.ids().length && main.length ? Math.round((ok / main.length) * 100) : null;
    const res = await firstValueFrom(this.dialog.open(CookDialog, {
      data: { title: r.title, fromPantry: this.meta.isAntiWaste(pct), matchPercent: pct, minPercent: this.meta.antiWastePercent() }, ...DIALOG.md
    }).afterClosed());
    if (!res) return;
    try {
      const result = await this.api.invoke(apiRecipesIdCookedPost, { id: r.id, body: { fromPantry: !!res.fromPantry } });
      this.cooked.set(true);
      this.dialog.open(RewardDialog, { data: { result, simple: this.auth.simpleMode() }, ...DIALOG.sm });
      void this.auth.refresh();
      void this.notif.refresh();
    } catch (e) { this.ui.error(e); }
  }
}
