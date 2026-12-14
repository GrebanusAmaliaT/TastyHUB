import { Component, OnInit, inject, output, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Api } from '../../api/api';
import { apiAdminUsersGet, apiAdminUsersIdRolesPut, apiAdminUsersIdSuspendPost, apiAdminUsersIdUnsuspendPost } from '../../api/functions';
import { AdminUserDto } from '../../api/models';
import { AuthStore } from '../../core/auth.store';
import { Ui } from '../../core/ui.service';
import { CountPipe } from '../../shared/count.pipe';

@Component({
  selector: 'app-admin-users',
  imports: [DatePipe, FormsModule, RouterLink, MatButtonModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressSpinnerModule, CountPipe],
  styleUrl: './admin.scss',
  template: `
    <div class="toolbar">
      <mat-form-field subscriptSizing="dynamic">
        <mat-label>Caută după nume sau email</mat-label>
        <mat-icon matPrefix>search</mat-icon>
        <input matInput [(ngModel)]="q" (ngModelChange)="search()" data-test="admin-user-search">
      </mat-form-field>
    </div>
    <p class="muted small">{{ total() | count:'utilizator':'utilizatori' }}</p>
    @if (loading()) {
      <div class="center"><mat-spinner diameter="36"></mat-spinner></div>
    } @else {
      <div class="list">
        @for (u of users(); track u.id) {
          <div class="item" [class.dim]="u.isDeleted || u.isSuspended" [attr.data-test]="'admin-user-' + u.id">
            <div class="item-head">
              <div class="item-title">
                @if (!u.isDeleted) { <a [routerLink]="'/utilizator/' + u.id">{{ u.displayName }}</a> } @else { {{ u.displayName }} }
                <div class="muted small">{{ u.email }}</div>
              </div>
              <span class="tag">{{ u.levelName }} · {{ u.totalPoints }} p</span>
              @if (u.isSuspended) { <span class="tag red">suspendat</span> }
              @if (u.isDeleted) { <span class="tag red">șters</span> }
            </div>
            <div class="muted small">Înscris {{ u.createdAt | date: 'd MMM y' }} · {{ u.recipeCount | count:'rețetă':'rețete' }}</div>
            @if (!u.isDeleted) {
              <div class="item-actions roles">
                <mat-checkbox [checked]="true" disabled>Bucătar</mat-checkbox>
                <mat-checkbox [checked]="has(u, 'Influencer')" (change)="setRoles(u, $event.checked, has(u, 'Admin'))"
                              [disabled]="busy()" [attr.data-test]="'role-influencer-' + u.id">Influencer</mat-checkbox>
                <mat-checkbox [checked]="has(u, 'Admin')" (change)="setRoles(u, has(u, 'Influencer'), $event.checked)"
                              [disabled]="busy() || u.id === me()" [attr.data-test]="'role-admin-' + u.id">Administrator</mat-checkbox>
                <span class="spacer"></span>
                @if (u.id !== me()) {
                  @if (u.isSuspended) {
                    <button mat-stroked-button (click)="suspend(u, false)" [disabled]="busy()" [attr.data-test]="'unsuspend-' + u.id">
                      <mat-icon>lock_open</mat-icon> Reactivează
                    </button>
                  } @else {
                    <button mat-stroked-button class="danger" (click)="suspend(u, true)" [disabled]="busy()" [attr.data-test]="'suspend-' + u.id">
                      <mat-icon>block</mat-icon> Suspendă
                    </button>
                  }
                }
              </div>
            }
          </div>
        } @empty {
          <div class="empty"><mat-icon>person_search</mat-icon><p>Niciun utilizator găsit.</p></div>
        }
      </div>
      @if (pages() > 1) {
        <div class="pager">
          <button mat-icon-button [disabled]="page() <= 1" (click)="go(page() - 1)" aria-label="Pagina anterioară"><mat-icon>chevron_left</mat-icon></button>
          <span>Pagina {{ page() }} din {{ pages() }}</span>
          <button mat-icon-button [disabled]="page() >= pages()" (click)="go(page() + 1)" aria-label="Pagina următoare"><mat-icon>chevron_right</mat-icon></button>
        </div>
      }
    }
  `,
  styles: `.roles { align-items: center; }`
})
export class AdminUsers implements OnInit {
  private api = inject(Api);
  private ui = inject(Ui);
  private auth = inject(AuthStore);
  changed = output<void>();
  me = () => this.auth.user()?.id;

  q = '';
  users = signal<AdminUserDto[]>([]);
  total = signal(0);
  page = signal(1);
  pages = signal(1);
  loading = signal(true);
  busy = signal(false);
  private timer?: ReturnType<typeof setTimeout>;

  ngOnInit() { void this.load(); }

  search() {
    clearTimeout(this.timer);
    this.timer = setTimeout(() => { this.page.set(1); void this.load(); }, 250);
  }

  go(p: number) { this.page.set(p); void this.load(); }

  has(u: AdminUserDto, role: string) { return u.roles.includes(role); }

  async load() {
    this.loading.set(true);
    try {
      const r = await this.api.invoke(apiAdminUsersGet, { q: this.q.trim() || undefined, page: this.page() });
      this.users.set(r.items);
      this.total.set(r.total);
      this.pages.set(Math.max(1, Math.ceil(r.total / r.pageSize)));
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.loading.set(false);
    }
  }

  async setRoles(u: AdminUserDto, influencer: boolean, admin: boolean) {
    this.busy.set(true);
    try {
      await this.api.invoke(apiAdminUsersIdRolesPut, { id: u.id, body: { influencer, admin } });
      this.ui.ok(`Rolurile lui ${u.displayName} au fost actualizate. Le va vedea la următoarea reîmprospătare a sesiunii.`);
      this.changed.emit();
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.busy.set(false);
      await this.load();
    }
  }

  async suspend(u: AdminUserDto, suspend: boolean) {
    if (suspend) {
      const ok = await this.ui.confirm({
        title: 'Suspenzi contul?', message: `${u.displayName} nu se va mai putea autentifica până la reactivare. Sesiunea curentă se închide.`,
        confirm: 'Suspendă', danger: true
      });
      if (!ok) return;
    }
    this.busy.set(true);
    try {
      await this.api.invoke(suspend ? apiAdminUsersIdSuspendPost : apiAdminUsersIdUnsuspendPost, { id: u.id });
      this.ui.ok(suspend ? 'Contul a fost suspendat.' : 'Contul a fost reactivat.');
      await this.load();
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.busy.set(false);
    }
  }
}
