import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule, MatIconRegistry } from '@angular/material/icon';
import { OverviewStore } from './api/overview-store';
import { ConnectionStore } from './api/connection-store';

@Component({
  selector: 'ks-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatToolbarModule, MatButtonModule, MatIconModule],
  template: `
    <mat-toolbar class="bar">
      <a class="brand" routerLink="/">
        <mat-icon>account_balance</mat-icon>
        <span i18n="@@app.title">Krypto-Steuer</span>
      </a>
      <nav aria-label="Hauptnavigation">
        <a class="nav-link" routerLink="/" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }" data-testid="nav-home">
          <mat-icon>home</mat-icon><span i18n="@@nav.home">Start</span>
        </a>
        <a class="nav-link" routerLink="/konten" routerLinkActive="active" data-testid="nav-accounts">
          <mat-icon>account_balance_wallet</mat-icon><span i18n="@@nav.accounts">Konten</span>
        </a>
        <a class="nav-link" routerLink="/steuererklaerung" routerLinkActive="active" data-testid="nav-return">
          <mat-icon>receipt_long</mat-icon><span i18n="@@nav.return">Steuererklärung</span>
        </a>
      </nav>
      @if (connections.running()) {
        <span class="refreshing" role="status" data-testid="refreshing"><mat-icon>sync</mat-icon><span i18n="@@app.refreshing">Konten werden aktualisiert …</span></span>
      }
    </mat-toolbar>

    @if (store.unreachable()) {
      <div class="banner error offline" role="alert" data-testid="offline">
        <mat-icon>cloud_off</mat-icon>
        <span class="grow" i18n="@@app.offline">
          Die App erreicht ihre Daten nicht. Läuft das Backend (Port 5080) und die Datenbank (docker compose up -d postgres)?
        </span>
        <button matButton (click)="store.refresh()" i18n="@@app.retry">Erneut versuchen</button>
      </div>
    }

    <main>
      <router-outlet />
    </main>
    <footer>
      <ng-container i18n="@@app.disclaimer">Berechnungshilfe, keine Steuerberatung. Bitte die Ergebnisse vor der Abgabe prüfen.</ng-container>
      <a routerLink="/status" data-testid="nav-status" i18n="@@nav.status">Systemstatus</a>
    </footer>
  `,
  styles: `
    .bar {
      gap: 8px;
      flex-wrap: wrap;
      height: auto;
      min-height: 64px;
      padding: 8px 16px;
      background: var(--mat-sys-surface-container);
    }
    .brand {
      display: flex;
      align-items: center;
      gap: 8px;
      color: inherit;
      text-decoration: none;
      font: var(--mat-sys-title-large);
      margin-right: 16px;
    }
    .brand mat-icon {
      color: var(--mat-sys-primary);
    }
    nav {
      display: flex;
      flex-wrap: wrap;
      gap: 4px;
    }
    .nav-link {
      display: flex;
      align-items: center;
      gap: 8px;
      padding: 8px 14px;
      border-radius: 999px;
      color: var(--mat-sys-on-surface-variant);
      text-decoration: none;
      font: var(--mat-sys-label-large);
    }
    .nav-link mat-icon {
      font-size: 20px;
      width: 20px;
      height: 20px;
    }
    .nav-link:hover {
      background: var(--mat-sys-surface-container-high);
    }
    .nav-link.active {
      background: var(--mat-sys-secondary-container);
      color: var(--mat-sys-on-secondary-container);
    }
    .refreshing { display: flex; align-items: center; gap: 6px; margin-left: auto; font: var(--mat-sys-body-small); color: var(--mat-sys-on-surface-variant); }
    .refreshing mat-icon { font-size: 18px; width: 18px; height: 18px; animation: turn 1.5s linear infinite; }
    @keyframes turn { from { transform: rotate(360deg); } to { transform: rotate(0deg); } }
    @media (prefers-reduced-motion: reduce) { .refreshing mat-icon { animation: none; } }
    .offline {
      max-width: 1100px;
      margin: 16px auto 0;
    }
    @media (max-width: 600px) {
      nav { flex-basis: 100%; flex-wrap: nowrap; }
      .nav-link { padding: 8px 10px; gap: 6px; }
    }
    main {
      padding: 24px 16px;
      max-width: 1100px;
      margin: 0 auto;
    }
    footer {
      padding: 24px 16px;
      text-align: center;
      font: var(--mat-sys-body-small);
      color: var(--mat-sys-on-surface-variant);
    }
    footer a { margin-left: 8px; color: inherit; }
  `,
})
export class App {
  protected readonly store = inject(OverviewStore);
  protected readonly connections = inject(ConnectionStore);

  constructor() {
    inject(MatIconRegistry).setDefaultFontSetClass('material-symbols-outlined');
    this.store.refresh();
    this.connections.start();
  }
}
