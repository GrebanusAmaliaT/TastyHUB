import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MatTabsModule } from '@angular/material/tabs';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Api } from '../../api/api';
import {
  apiProfileDelete, apiProfileGet, apiProfileInfluencerApplicationPost, apiProfilePointsGet, apiProfilePut
} from '../../api/functions';
import { PointTransactionDto, ProfileDto } from '../../api/models';
import { AuthStore } from '../../core/auth.store';
import { MetaStore } from '../../core/meta.store';
import { Ui } from '../../core/ui.service';
import { V } from '../../core/validators';
import { applyServerErrors, parseError } from '../../core/errors';
import { noun, plural } from '../../core/format';
import { RecipeCard } from '../../shared/recipe-card';
import { errorOf } from '../../shared/field-error';
import { CountPipe } from '../../shared/count.pipe';

const BADGE_ICONS: Record<string, string> = {
  BUCATAR_FONDATOR: 'workspace_premium',
  PRIMA_RETETA_VALIDATA: 'verified',
  ANTIRISIPA_BRONZ: 'spa',
  ANTIRISIPA_ARGINT: 'spa',
  ANTIRISIPA_AUR: 'spa',
  CASTIGATOR_PROVOCARE: 'emoji_events'
};

@Component({
  selector: 'app-profile-page',
  imports: [
    ReactiveFormsModule, RouterLink, DatePipe, DecimalPipe, MatTabsModule, MatProgressBarModule, MatIconModule, MatButtonModule,
    MatSlideToggleModule, MatFormFieldModule, MatInputModule, MatProgressSpinnerModule, RecipeCard, CountPipe],
  template: `
    <div class="page">
      @if (loading()) {
        <div class="center"><mat-spinner diameter="40"></mat-spinner></div>
      } @else if (p(); as p) {
        <section class="panel head">
          <div class="avatar"><mat-icon>person</mat-icon></div>
          <div class="who">
            <h1 data-test="profile-name">{{ p.displayName }}
              @if (isInfluencer()) { <mat-icon class="verified" title="Influencer">verified</mat-icon> }
            </h1>
            <div class="muted small">{{ p.email }}</div>
            @if (p.socialLink) { <a class="small" [href]="p.socialLink" target="_blank" rel="noopener">{{ p.socialLink }}</a> }
          </div>
          <a mat-stroked-button routerLink="/colectii" data-test="profile-collections"><mat-icon>bookmarks</mat-icon> Colecțiile mele</a>
        </section>

        @if (!simple()) {
          <section class="panel level" data-test="profile-level">
            <div class="row">
              <div>
                <div class="muted small">Nivel</div>
                <div class="level-name" data-test="level-name">{{ p.levelName }}</div>
              </div>
              <span class="spacer"></span>
              <div class="pts"><strong data-test="total-points">{{ p.totalPoints | number }}</strong> <span class="muted">{{ noun(p.totalPoints, 'punct', 'puncte') }}</span></div>
            </div>
            <mat-progress-bar mode="determinate" [value]="p.progress * 100"></mat-progress-bar>
            @if (p.nextThreshold != null) {
              <div class="muted small">Încă {{ p.nextThreshold - p.totalPoints | count:'punct':'puncte' }} până la <strong>{{ p.nextLevelName }}</strong> (de la {{ p.nextThreshold | count:'punct':'puncte' }})</div>
            } @else {
              <div class="muted small">Ai atins cel mai înalt nivel. Felicitări!</div>
            }
            <div class="stats">
              <div class="stat"><mat-icon>spa</mat-icon><strong data-test="anti-waste-count">{{ p.antiWasteCount }}</strong><span>gătite anti-risipă</span></div>
              <div class="stat"><mat-icon>restaurant</mat-icon><strong>{{ p.cookedCount }}</strong><span>rețete gătite</span></div>
              <div class="stat"><mat-icon>menu_book</mat-icon><strong>{{ p.myRecipes.length }}</strong><span>rețete publicate</span></div>
            </div>
          </section>

          <section class="panel">
            <h2>Insigne</h2>
            <div class="badges">
              @for (b of p.badges; track b.code) {
                <div class="badge" [class.locked]="!b.earned" [attr.data-test]="'badge-' + b.code" [attr.data-earned]="b.earned">
                  <mat-icon [class]="tier(b.code)">{{ b.earned ? icon(b.code) : 'lock' }}</mat-icon>
                  <div>
                    <div class="b-name">{{ b.name }}</div>
                    <div class="muted small">{{ b.description }}</div>
                    @if (b.earned && b.awardedAt) {
                      <div class="small ok">Obținută {{ b.awardedAt | date: 'd MMM yyyy' }}@if (b.note) { · {{ b.note }} }</div>
                    }
                  </div>
                </div>
              }
            </div>
          </section>
        } @else {
          <section class="panel stats-simple">
            <span><mat-icon inline>restaurant</mat-icon> {{ cookedText() }}</span>
            <span><mat-icon inline>menu_book</mat-icon> {{ recipesText() }}</span>
          </section>
        }

        <mat-tab-group mat-stretch-tabs="false" class="panel tabs" [selectedIndex]="tab()" (selectedIndexChange)="onTab($event)">
          <mat-tab label="Rețetele mele">
            <div class="tab-body">
              @if (p.myRecipes.length === 0) {
                <div class="empty">
                  <mat-icon>menu_book</mat-icon>
                  <p>Nu ai publicat încă nicio rețetă.</p>
                  <a mat-flat-button routerLink="/publica">Publică prima ta rețetă</a>
                </div>
              } @else {
                <div class="card-grid">
                  @for (r of p.myRecipes; track r.id) {
                    <div class="mine">
                      <app-recipe-card [recipe]="r"></app-recipe-card>
                      <a mat-button [routerLink]="['/publica', r.id]" [attr.data-test]="'edit-recipe-' + r.id"><mat-icon>edit</mat-icon> Editează</a>
                    </div>
                  }
                </div>
              }
            </div>
          </mat-tab>

          @if (!simple()) {
            <mat-tab label="Istoric puncte">
              <div class="tab-body" data-test="points-history">
                @if (points().length === 0 && !pointsLoading()) {
                  <div class="empty"><mat-icon>stars</mat-icon><p>Încă nu ai câștigat puncte. Gătește o rețetă sau publică una!</p></div>
                }
                @for (t of points(); track t.id) {
                  <div class="tx">
                    <span class="amt" [class.neg]="t.amount < 0">{{ t.amount > 0 ? '+' : '' }}{{ t.amount }}</span>
                    <div class="tx-body">
                      <div><strong>{{ t.reason }}</strong></div>
                      <div class="small muted">{{ t.description }}</div>
                    </div>
                    <span class="small muted when">{{ t.createdAt | date: 'd MMM, HH:mm' }}</span>
                  </div>
                }
                @if (points().length < pointsTotal()) {
                  <div class="center"><button mat-stroked-button (click)="loadPoints(pointsPage() + 1)" [disabled]="pointsLoading()">Încarcă mai multe</button></div>
                }
              </div>
            </mat-tab>
          }

          <mat-tab label="Setări">
            <div class="tab-body settings">
              <div class="setting">
                <mat-slide-toggle [checked]="p.simpleMode" (change)="toggleSimple($event.checked)" [disabled]="saving()" data-test="simple-mode-toggle">
                  Mod simplu
                </mat-slide-toggle>
                <p class="muted small">Ascunde punctele, nivelurile, insignele, clasamentele și provocările. Rămân căutarea, rețetele și modul de gătit.</p>
              </div>

              <h3>Datele contului</h3>
              <form [formGroup]="form" (ngSubmit)="save()" class="stack" novalidate>
                <mat-form-field>
                  <mat-label>Nume afișat</mat-label>
                  <input matInput formControlName="displayName" data-test="profile-display-name" maxlength="40">
                  @if (err('displayName'); as e) { <mat-error>{{ e }}</mat-error> }
                </mat-form-field>
                <mat-form-field>
                  <mat-label>Link către o rețea socială (opțional)</mat-label>
                  <input matInput formControlName="socialLink" placeholder="https://..." data-test="profile-social-link">
                  @if (err('socialLink'); as e) { <mat-error>{{ e }}</mat-error> }
                </mat-form-field>
                <div><button mat-flat-button type="submit" [disabled]="saving()" data-test="profile-save">Salvează</button></div>
              </form>

              @if (p.influencerApplication; as a) {
                <h3>Cererea de Influencer</h3>
                <div class="info-box" data-test="influencer-application-status">
                  Status: <strong>{{ a.status }}</strong> · trimisă {{ a.createdAt | date: 'd MMM yyyy' }}
                  @if (a.status === 'Aprobată' && !isInfluencer()) {
                    <div class="small">Reconectează-te pentru a vedea Panoul Influencer.</div>
                  }
                </div>
              }
              @if (p.canApplyInfluencer) {
                <h3>Devino Influencer</h3>
                @if (!showApply()) {
                  <p class="muted small">Influencerii organizează provocări culinare. Poți cere statutul @if (!simple()) { de la nivelul Chef sau } dacă ai cel puțin 1.000 de urmăritori.</p>
                  <button mat-stroked-button (click)="showApply.set(true)" data-test="influencer-apply-open"><mat-icon>campaign</mat-icon> Cere statutul de Influencer</button>
                } @else {
                  <form [formGroup]="applyForm" (ngSubmit)="apply()" class="stack" novalidate>
                    @if (applyError()) { <div class="form-error">{{ applyError() }}</div> }
                    <mat-form-field>
                      <mat-label>Linkuri către rețelele tale</mat-label>
                      <textarea matInput formControlName="socialLinks" rows="2" data-test="influencer-links"></textarea>
                      @if (applyErr('socialLinks'); as e) { <mat-error>{{ e }}</mat-error> }
                    </mat-form-field>
                    <mat-form-field>
                      <mat-label>Număr de urmăritori</mat-label>
                      <input matInput type="number" min="0" formControlName="followers" data-test="influencer-followers">
                      @if (applyErr('followers'); as e) { <mat-error>{{ e }}</mat-error> }
                    </mat-form-field>
                    <mat-form-field>
                      <mat-label>Ce provocări ai organiza?</mat-label>
                      <textarea matInput formControlName="motivation" rows="3" data-test="influencer-motivation"></textarea>
                      @if (applyErr('motivation'); as e) { <mat-error>{{ e }}</mat-error> }
                    </mat-form-field>
                    <div class="row">
                      <button mat-flat-button type="submit" [disabled]="saving()" data-test="influencer-submit">Trimite cererea</button>
                      <button mat-button type="button" (click)="showApply.set(false)">Renunță</button>
                    </div>
                  </form>
                }
              }

              @if (!simple() && levels().length) {
                <h3>Niveluri și ce deblochează</h3>
                <div class="levels">
                  @for (l of levels(); track l.index) {
                    <div class="lvl" [class.current]="l.index === p.level">
                      <strong>{{ l.name }}</strong> <span class="muted small">de la {{ l.threshold | count:'punct':'puncte' }}</span>
                      <div class="small">{{ l.unlocks }}</div>
                    </div>
                  }
                </div>
              }

              <h3 class="danger-title">Ștergerea contului</h3>
              <p class="muted small">Datele tale personale vor fi șterse (GDPR). Rețetele publicate rămân în comunitate sub numele „Utilizator șters”.</p>
              <button mat-stroked-button class="danger" (click)="deleteAccount()" data-test="delete-account"><mat-icon>delete_forever</mat-icon> Șterge contul</button>
            </div>
          </mat-tab>
        </mat-tab-group>
      } @else {
        <div class="empty"><mat-icon>error_outline</mat-icon><p>Nu am putut încărca profilul.</p>
          <button mat-stroked-button (click)="load()">Reîncearcă</button></div>
      }
    </div>
  `,
  styles: `
    @use 'breakpoints' as bp;
    .head { display: flex; align-items: center; gap: 14px; flex-wrap: wrap; }
    .avatar { width: 64px; height: 64px; border-radius: 50%; background: var(--th-surface-2); display: flex; align-items: center; justify-content: center; }
    .avatar mat-icon { font-size: 40px; width: 40px; height: 40px; color: var(--th-primary); }
    .who { flex: 1; min-width: 180px; } .who h1 { margin: 0; display: flex; align-items: center; gap: 6px; }
    .verified { color: var(--th-info); }
    .level { display: flex; flex-direction: column; gap: 10px; }
    .level-name { font-size: 1.4rem; font-weight: 700; color: var(--th-primary); }
    .pts strong { font-size: 1.4rem; }
    .stats { display: grid; grid-template-columns: repeat(3, 1fr); gap: 8px; margin-top: 6px; }
    .stat { display: flex; flex-direction: column; align-items: center; text-align: center; background: var(--th-surface-2); border-radius: 12px; padding: 10px 4px; font-size: .8rem; }
    .stat strong { font-size: 1.3rem; } .stat mat-icon { color: var(--th-primary); }
    .badges { display: grid; gap: 10px; grid-template-columns: repeat(auto-fill, minmax(240px, 1fr)); }
    .badge { display: flex; gap: 10px; align-items: flex-start; border: 1px solid var(--th-border); border-radius: 12px; padding: 10px; }
    .badge mat-icon { font-size: 32px; width: 32px; height: 32px; color: var(--th-medal-gold); flex: none; }
    .badge mat-icon.bronze { color: var(--th-medal-bronze); } .badge mat-icon.silver { color: var(--th-medal-silver); } .badge mat-icon.gold { color: var(--th-medal-gold); }
    .badge.locked { opacity: .55; } .badge.locked mat-icon { color: var(--th-disabled); }
    .b-name { font-weight: 600; }
    .stats-simple { display: flex; gap: 20px; flex-wrap: wrap; }
    .tabs { padding: 0; } .tab-body { padding: 16px; }
    .mine { display: flex; flex-direction: column; }
    .tx { display: flex; gap: 12px; align-items: center; padding: 10px 0; border-bottom: 1px solid var(--th-border); }
    .amt { font-weight: 700; color: var(--th-success); min-width: 44px; text-align: right; } .amt.neg { color: var(--th-danger); }
    .tx-body { flex: 1; min-width: 0; } .when { white-space: nowrap; }
    .settings h3 { margin-top: 24px; }
    .setting p { margin: 6px 0 0; }
    .levels { display: flex; flex-direction: column; gap: 6px; }
    .lvl { padding: 8px 10px; border-radius: 8px; background: var(--th-surface-2); } .lvl.current { background: var(--th-primary-soft); border-left: 4px solid var(--th-primary); }
    .danger { color: var(--th-danger); } .danger-title { color: var(--th-danger); }
    @include bp.phone { .when { display: none; } }
  `
})
export class ProfilePage implements OnInit {
  private api = inject(Api);
  private auth = inject(AuthStore);
  private meta = inject(MetaStore);
  private ui = inject(Ui);
  private fb = inject(FormBuilder);

  p = signal<ProfileDto | null>(null);
  loading = signal(true);
  saving = signal(false);
  tab = signal(0);
  points = signal<PointTransactionDto[]>([]);
  pointsTotal = signal(0);
  pointsPage = signal(0);
  pointsLoading = signal(false);
  showApply = signal(false);
  applyError = signal<string | null>(null);

  simple = computed(() => this.p()?.simpleMode ?? this.auth.simpleMode());
  isInfluencer = computed(() => this.p()?.roles.includes('Influencer') ?? false);
  levels = computed(() => this.meta.meta()?.levels ?? []);
  noun = noun;
  cookedText = computed(() => plural(this.p()?.cookedCount ?? 0, 'rețetă gătită', 'rețete gătite'));
  recipesText = computed(() => plural(this.p()?.myRecipes.length ?? 0, 'rețetă publicată', 'rețete publicate'));

  form = this.fb.nonNullable.group({
    displayName: ['', [V.required('Numele afișat este obligatoriu.'),
      V.length(2, 40, 'Numele afișat trebuie să aibă cel puțin 2 caractere.', 'Numele afișat poate avea cel mult 40 de caractere.')]],
    socialLink: ['', [V.maxLength(200, 'Linkul poate avea cel mult 200 de caractere.'), V.url()]]
  });

  applyForm = this.fb.group({
    socialLinks: ['', [V.required('Adaugă cel puțin un link către rețelele tale.'), V.maxLength(500, 'Linkurile pot avea cel mult 500 de caractere.')]],
    followers: [null as number | null, [(c: { value: unknown }) =>
      c.value !== null && c.value !== '' && Number(c.value) < 0 ? { msg: 'Numărul de urmăritori nu poate fi negativ.' } : null]],
    motivation: ['', [V.required('Spune-ne pe scurt ce provocări ai organiza.'),
      V.length(20, 1000, 'Motivația trebuie să aibă cel puțin 20 de caractere.', 'Motivația poate avea cel mult 1000 de caractere.')]]
  });

  ngOnInit() {
    void this.meta.loadMeta().catch(() => undefined);
    void this.load();
  }

  async load() {
    this.loading.set(true);
    try {
      const p = await this.api.invoke(apiProfileGet);
      this.setProfile(p);
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.loading.set(false);
    }
  }

  private setProfile(p: ProfileDto) {
    this.p.set(p);
    this.form.reset({ displayName: p.displayName, socialLink: p.socialLink ?? '' });
    this.auth.patchUser({
      displayName: p.displayName, simpleMode: p.simpleMode, totalPoints: p.totalPoints, level: p.level, levelName: p.levelName
    });
  }

  onTab(i: number) {
    this.tab.set(i);
    if (i === 1 && !this.simple() && this.pointsPage() === 0) void this.loadPoints(1);
  }

  async loadPoints(page: number) {
    this.pointsLoading.set(true);
    try {
      const r = await this.api.invoke(apiProfilePointsGet, { page });
      this.points.update((l) => (page === 1 ? r.items : [...l, ...r.items]));
      this.pointsTotal.set(r.total);
      this.pointsPage.set(page);
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.pointsLoading.set(false);
    }
  }

  err(name: 'displayName' | 'socialLink') {
    return errorOf(this.form.controls[name]);
  }

  applyErr(name: 'socialLinks' | 'followers' | 'motivation') {
    return errorOf(this.applyForm.controls[name]);
  }

  icon(code: string) { return BADGE_ICONS[code] ?? 'military_tech'; }
  tier(code: string) {
    return code.endsWith('_BRONZ') ? 'bronze' : code.endsWith('_ARGINT') ? 'silver' : code.endsWith('_AUR') ? 'gold' : '';
  }

  private async put(displayName: string, socialLink: string | null, simpleMode: boolean) {
    return this.api.invoke(apiProfilePut, { body: { displayName, socialLink: socialLink || null, simpleMode } });
  }

  async toggleSimple(on: boolean) {
    const p = this.p();
    if (!p) return;
    this.saving.set(true);
    try {
      const r = await this.put(p.displayName, p.socialLink ?? null, on);
      this.setProfile(r);
      this.tab.set(on ? 1 : 2);
      this.ui.ok(on ? 'Modul simplu este activ.' : 'Modul simplu a fost dezactivat.');
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.saving.set(false);
    }
  }

  async save() {
    this.form.markAllAsTouched();
    if (this.form.invalid || !this.p()) return;
    const v = this.form.getRawValue();
    this.saving.set(true);
    try {
      const r = await this.put(v.displayName.trim(), v.socialLink.trim() || null, this.p()!.simpleMode);
      this.setProfile(r);
      this.ui.ok('Profilul a fost salvat.');
    } catch (e) {
      const err = parseError(e);
      const rest = applyServerErrors(this.form, err.fieldErrors);
      this.ui.error(rest[0] ?? err.message);
    } finally {
      this.saving.set(false);
    }
  }

  async apply() {
    this.applyError.set(null);
    this.applyForm.markAllAsTouched();
    if (this.applyForm.invalid) return;
    const v = this.applyForm.getRawValue();
    const f = v.followers as unknown;
    this.saving.set(true);
    try {
      await this.api.invoke(apiProfileInfluencerApplicationPost, {
        body: {
          socialLinks: (v.socialLinks ?? '').trim(),
          followers: f === null || f === '' ? null : Number(f),
          motivation: (v.motivation ?? '').trim()
        }
      });
      this.showApply.set(false);
      this.applyForm.reset();
      this.ui.ok('Cererea a fost trimisă. Un administrator o va analiza în curând.');
      await this.load();
    } catch (e) {
      const err = parseError(e);
      const rest = applyServerErrors(this.applyForm, err.fieldErrors);
      if (rest.length || !Object.keys(err.fieldErrors).length) this.applyError.set(rest[0] ?? err.message);
    } finally {
      this.saving.set(false);
    }
  }

  async deleteAccount() {
    const ok = await this.ui.confirm({
      title: 'Ștergi contul?',
      message: 'Datele tale personale, cămara, colecțiile și notificările vor fi șterse definitiv. Rețetele publicate rămân sub numele „Utilizator șters”. Acțiunea nu poate fi anulată.',
      confirm: 'Șterge contul',
      danger: true
    });
    if (!ok) return;
    try {
      await this.api.invoke(apiProfileDelete);
      this.ui.ok('Contul a fost șters.');
      this.auth.logout();
    } catch (e) {
      this.ui.error(e);
    }
  }
}
