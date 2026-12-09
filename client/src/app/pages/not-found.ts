import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';

@Component({
  selector: 'app-not-found',
  imports: [RouterLink, MatButtonModule, MatIconModule],
  template: `
    <div class="page narrow empty">
      <mat-icon>search_off</mat-icon>
      <h1>Pagina nu există</h1>
      <p>Poate rețeta a fost ștearsă sau linkul este greșit.</p>
      <a mat-flat-button routerLink="/">Înapoi la pagina principală</a>
    </div>
  `
})
export class NotFoundPage {}
