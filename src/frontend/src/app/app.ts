import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule, MatIconRegistry } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { OverviewStore } from './api/overview-store';

@Component({
  selector: 'ks-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatToolbarModule, MatButtonModule, MatIconModule, MatTooltipModule],
  template: `
    <mat-toolbar class="bar">
      <a class="brand" routerLink="/">
        <mat-icon>account_balance</mat-icon>
        <span i18n="@@app.title">Krypto-Steuer</span>
      </a>
      <nav aria-label="Hauptnavigation">
        <a class="nav-link" routerLink="/" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }" data-testid="nav-home">
          <mat-icon>dashboard</mat-icon><span i18n="@@nav.home">Übersicht</span>
        </a>
        <a class="nav-link" routerLink="/steuererklaerung" routerLinkActive="active" data-testid="nav-return">
          <mat-icon>receipt_long</mat-icon><span i18n="@@nav.return">Steuererklärung</span>
        </a>
        <a class="nav-link" routerLink="/konten" routerLinkActive="active" data-testid="nav-accounts">
          <mat-icon>account_balance_wallet</mat-icon><span i18n="@@nav.accounts">Konten und Bestand</span>
        </a>
      </nav>
      <span class="spacer"></span>
      <a matIconButton class="status-link" routerLink="/status" routerLinkActive="active-icon" matTooltip="Systemstatus" aria-label="Systemstatus">
        <mat-icon>monitor_heart</mat-icon>
      </a>
    </mat-toolbar>

    @if (store.unreachable()) {
      <div class="banner error offline" role="alert" data-testid="offline">
        <mat-icon>cloud_off</mat-icon>
        <span class="grow" i18n="@@app.offline">
          Die API ist nicht erreichbar. Läuft das Backend (Port 5080) und die Datenbank (docker compose up -d postgres)?
        </span>
        <button matButton (click)="store.refresh()" i18n="@@app.retry">Erneut versuchen</button>
      </div>
    }

    <main>
      <router-outlet />
    </main>
    <footer i18n="@@app.disclaimer">Berechnungshilfe, keine Steuerberatung. Bitte die Ergebnisse vor der Abgabe prüfen.</footer>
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

    .active-icon {
      background: var(--mat-sys-secondary-container);
    }
    .spacer {
      flex: 1;
    }
    .offline {
      max-width: 1100px;
      margin: 16px auto 0;
    }
    @media (max-width: 600px) {
      .brand { order: 0; }
      .spacer { order: 1; }
      .status-link { order: 2; }
      nav { order: 3; flex-basis: 100%; }
      .nav-link { padding: 8px 12px; }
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
  `,
})
export class App {
  protected readonly store = inject(OverviewStore);

  constructor() {
    inject(MatIconRegistry).setDefaultFontSetClass('material-symbols-outlined');
    this.store.refresh();
  }
}
