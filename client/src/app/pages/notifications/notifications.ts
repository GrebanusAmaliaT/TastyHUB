import { Component, inject, OnInit, signal } from '@angular/core';
import { Router } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Api } from '../../api/api';
import { apiNotificationsGet, apiNotificationsIdReadPost, apiNotificationsReadAllPost } from '../../api/functions';
import { NotificationDto } from '../../api/models';
import { NotificationsStore } from '../../core/notifications.store';
import { Ui } from '../../core/ui.service';
import { relativeTime } from '../../core/format';

const ICONS: Record<string, string> = {
  reteta_gatita: 'restaurant',
  evaluare_noua: 'star',
  insigna: 'military_tech',
  nivel: 'trending_up',
  provocare: 'emoji_events',
  reteta_stearsa: 'report',
  influencer: 'campaign',
  propunere_tema: 'lightbulb',
  sistem: 'info'
};

@Component({
  selector: 'app-notifications-page',
  imports: [MatIconModule, MatButtonModule, MatProgressSpinnerModule],
  template: `
    <div class="page narrow">
      <div class="row head">
        <h1>Notificări</h1>
        <span class="spacer"></span>
        @if (hasUnread()) {
          <button mat-stroked-button (click)="readAll()" data-test="notif-read-all"><mat-icon>done_all</mat-icon> Marchează toate ca citite</button>
        }
      </div>
      @if (loading()) {
        <div class="center"><mat-spinner diameter="40"></mat-spinner></div>
      } @else if (items().length === 0) {
        <div class="empty"><mat-icon>notifications_none</mat-icon><p>Nu ai notificări încă. Când cineva îți gătește sau evaluează rețetele, vei afla aici.</p></div>
      } @else {
        <div class="list panel">
          @for (n of items(); track n.id) {
            <button type="button" class="item" [class.unread]="!n.isRead" (click)="open(n)" [attr.data-test]="'notif-' + n.id" [attr.data-type]="n.type">
              <mat-icon class="ic" [class]="n.type">{{ icon(n.type) }}</mat-icon>
              <span class="body">
                <span class="msg">{{ n.message }}</span>
                <span class="small muted">{{ when(n.createdAt) }}</span>
              </span>
              @if (!n.isRead) { <span class="dot" aria-label="necitită"></span> }
            </button>
          }
        </div>
      }
    </div>
  `,
  styles: `
    .head h1 { margin: 0; }
    .head { margin-bottom: 12px; }
    .list { padding: 0; overflow: hidden; }
    .item { display: flex; gap: 12px; align-items: flex-start; width: 100%; padding: 14px 16px; border: 0; border-bottom: 1px solid var(--th-border);
      background: var(--th-surface); text-align: left; font: inherit; color: inherit; cursor: pointer; min-height: 56px; }
    .item:last-child { border-bottom: 0; }
    .item:hover { background: var(--th-surface-2); }
    .item.unread { background: var(--th-primary-softer); }
    .item.unread .msg { font-weight: 600; }
    .ic { color: var(--th-primary); flex: none; }
    .ic.insigna, .ic.nivel { color: var(--th-medal-gold); } .ic.provocare { color: var(--th-accent); } .ic.reteta_stearsa { color: var(--th-danger); }
    .body { display: flex; flex-direction: column; gap: 2px; flex: 1; min-width: 0; }
    .dot { width: 10px; height: 10px; border-radius: 50%; background: var(--th-primary); flex: none; margin-top: 6px; }
  `
})
export class NotificationsPage implements OnInit {
  private api = inject(Api);
  private store = inject(NotificationsStore);
  private router = inject(Router);
  private ui = inject(Ui);

  items = signal<NotificationDto[]>([]);
  loading = signal(true);

  ngOnInit() { void this.load(); }

  async load() {
    this.loading.set(true);
    try {
      this.items.set(await this.api.invoke(apiNotificationsGet, { take: 50 }));
    } catch (e) {
      this.ui.error(e);
    } finally {
      this.loading.set(false);
    }
    void this.store.refresh();
  }

  hasUnread() { return this.items().some((n) => !n.isRead); }
  icon(t: string) { return ICONS[t] ?? 'notifications'; }
  when(iso: string) { return relativeTime(iso); }

  async open(n: NotificationDto) {
    if (!n.isRead) {
      this.items.update((l) => l.map((x) => (x.id === n.id ? { ...x, isRead: true } : x)));
      try {
        await this.api.invoke(apiNotificationsIdReadPost, { id: n.id });
      } catch { /* ignorăm */ }
      void this.store.refresh();
    }
    if (n.link) void this.router.navigateByUrl(n.link);
  }

  async readAll() {
    try {
      await this.api.invoke(apiNotificationsReadAllPost);
      this.items.update((l) => l.map((x) => ({ ...x, isRead: true })));
      this.store.unread.set(0);
      this.ui.ok('Toate notificările au fost marcate ca citite.');
    } catch (e) {
      this.ui.error(e);
    }
  }
}
