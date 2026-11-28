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
      <nav aria-label="Schritte">
        <a class="step" routerLink="/" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }">
          <mat-icon>home</mat-icon><span i18n="@@nav.home">Übersicht</span>
        </a>
        <a class="step" routerLink="/import" routerLinkActive="active"><b>1</b><span i18n="@@nav.import">Daten</span></a>
        <a class="step" routerLink="/kurse" routerLinkActive="active"><b>2</b><span i18n="@@nav.prices">Kurse</span></a>
        <a class="step" routerLink="/pruefung" routerLinkActive="active" data-testid="nav-review">
          <b>3</b>
          <span i18n="@@nav.review">Prüfen</span>
          @if (store.openFindings() > 0) {
            <span class="count" data-testid="nav-review-count">{{ store.openFindings() }}</span>
          }
        </a>
        <a class="step" routerLink="/steuerreport" routerLinkActive="active"><b>4</b><span i18n="@@nav.report">Steuerreport</span></a>
      </nav>
      <span class="spacer"></span>
      <a matIconButton routerLink="/konten" routerLinkActive="active-icon" matTooltip="Konten und Bestand" aria-label="Konten und Bestand">
        <mat-icon>account_balance_wallet</mat-icon>
      </a>
      <a matIconButton routerLink="/status" routerLinkActive="active-icon" matTooltip="Systemstatus" aria-label="Systemstatus">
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
    .step {
      display: flex;
      align-items: center;
      gap: 8px;
      padding: 8px 14px;
      border-radius: 999px;
      color: var(--mat-sys-on-surface-variant);
      text-decoration: none;
      font: var(--mat-sys-label-large);
    }
    .step b {
      display: inline-grid;
      place-items: center;
      width: 22px;
      height: 22px;
      border-radius: 50%;
      border: 1.5px solid currentColor;
      font-size: 12px;
    }
    .step mat-icon {
      font-size: 20px;
      width: 20px;
      height: 20px;
    }
    .count {
      min-width: 20px;
      height: 20px;
      padding: 0 6px;
      border-radius: 10px;
      display: inline-grid;
      place-items: center;
      background: #f9a825;
      color: #1f1600;
      font-size: 12px;
      font-weight: 700;
    }
    .step:hover {
      background: var(--mat-sys-surface-container-high);
    }
    .step.active {
      background: var(--mat-sys-secondary-container);
      color: var(--mat-sys-on-secondary-container);
    }
    .step.active b {
      background: var(--mat-sys-primary);
      border-color: var(--mat-sys-primary);
      color: var(--mat-sys-on-primary);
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
