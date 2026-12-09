import { Injectable, effect, inject, signal } from '@angular/core';
import { Api } from '../api/api';
import { apiNotificationsUnreadCountGet } from '../api/functions';
import { AuthStore } from './auth.store';

/** Numărul de notificări necitite (clopoțelul); se reîmprospătează periodic (fără SignalR). */
@Injectable({ providedIn: 'root' })
export class NotificationsStore {
  private api = inject(Api);
  private auth = inject(AuthStore);
  readonly unread = signal(0);
  private timer?: ReturnType<typeof setInterval>;

  constructor() {
    effect(() => {
      const logged = this.auth.isLoggedIn();
      clearInterval(this.timer);
      if (logged) {
        void this.refresh();
        this.timer = setInterval(() => void this.refresh(), 30000);
      } else {
        this.unread.set(0);
      }
    });
  }

  async refresh() {
    if (!this.auth.isLoggedIn()) return;
    try {
      const r: any = await this.api.invoke(apiNotificationsUnreadCountGet);
      this.unread.set(typeof r === 'string' ? JSON.parse(r).count : r?.count ?? 0);
    } catch {
      /* ignorăm */
    }
  }
}
