import { Component, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatBadgeModule } from '@angular/material/badge';
import { MatDividerModule } from '@angular/material/divider';
import { AuthStore } from './core/auth.store';
import { NotificationsStore } from './core/notifications.store';
import { PantryStore } from './core/pantry.store';
import { MetaStore } from './core/meta.store';
import { CountPipe } from './shared/count.pipe';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatToolbarModule, MatButtonModule, MatIconModule, MatMenuModule, MatBadgeModule, MatDividerModule, CountPipe],
  templateUrl: './app.html',
  styleUrl: './app.scss'
})
export class App {
  auth = inject(AuthStore);
  notif = inject(NotificationsStore);
  pantry = inject(PantryStore);
  private router = inject(Router);

  constructor() {
    void inject(MetaStore).loadMeta().catch(() => undefined);
    void this.auth.refresh();
  }

  loginLink() {
    const url = this.router.url;
    return url.startsWith('/autentificare') ? {} : { returnUrl: url };
  }

  logout() { this.auth.logout(); }
}
