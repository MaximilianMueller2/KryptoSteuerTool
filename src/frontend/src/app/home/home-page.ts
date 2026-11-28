import { Component, computed, inject } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { OverviewStore } from '../api/overview-store';
import { Overview } from '../api/models';

type StepState = 'done' | 'todo' | 'action' | 'optional' | 'blocked';

interface Step {
  no: number;
  title: string;
  state: StepState;
  text: string;
  button: string;
  link: string;
  query?: Record<string, number>;
}

/** Leitet aus der Übersicht ab, was in jedem Schritt zu tun ist. */
export function buildSteps(o: Overview | null): Step[] {
  const hasData = !!o && o.transactions > 0;
  const committed = o?.imports.filter((i) => i.status === 'Committed').length ?? 0;
  const pending = o?.imports.filter((i) => i.status === 'Pending').length ?? 0;
  const latestYear = o?.years.length ? o.years[o.years.length - 1] : null;

  const data: Step = hasData
    ? { no: 1, title: 'Daten importieren', state: 'done', text: `${o!.transactions} Buchungen aus ${committed} ${committed === 1 ? 'Import' : 'Importen'}.`, button: 'Weitere Datei importieren', link: '/import' }
    : { no: 1, title: 'Daten importieren', state: 'action', text: 'Lade die CSV-Exporte von Trade Republic und Bitget hoch.', button: 'Datei importieren', link: '/import' };
  if (pending > 0) {
    data.state = 'action';
    data.text = `${pending} ${pending === 1 ? 'Import wartet' : 'Importe warten'} noch auf „Übernehmen“.`;
    data.button = 'Import abschließen';
  }

  const prices: Step = !hasData
    ? { no: 2, title: 'Euro-Kurse laden', state: 'blocked', text: 'Nach dem Import.', button: 'Zu den Kursen', link: '/kurse' }
    : o!.missingPrices > 0
      ? { no: 2, title: 'Euro-Kurse laden', state: 'action', text: 'Für einige Buchungen fehlen Euro-Kurse (z. B. USDT bei Bitget-Futures).', button: 'Kurse laden', link: '/kurse' }
      : o!.prices > 0
        ? { no: 2, title: 'Euro-Kurse laden', state: 'done', text: 'Alle benötigten Kurse sind vorhanden.', button: 'Kurse ansehen', link: '/kurse' }
        : { no: 2, title: 'Euro-Kurse laden', state: 'optional', text: 'Nicht nötig: Alle Buchungen haben schon Euro-Werte.', button: 'Kurse ansehen', link: '/kurse' };

  const review: Step = !hasData
    ? { no: 3, title: 'Offene Punkte prüfen', state: 'blocked', text: 'Nach dem Import.', button: 'Zur Prüfung', link: '/pruefung' }
    : o!.openFindings > 0
      ? { no: 3, title: 'Offene Punkte prüfen', state: 'action', text: `${o!.openFindings} ${o!.openFindings === 1 ? 'Punkt braucht' : 'Punkte brauchen'} deine Entscheidung.`, button: 'Jetzt prüfen', link: '/pruefung' }
      : { no: 3, title: 'Offene Punkte prüfen', state: 'done', text: 'Nichts offen.', button: 'Zur Prüfung', link: '/pruefung' };

  const report: Step = !hasData
    ? { no: 4, title: 'Steuerreport erstellen', state: 'blocked', text: 'Nach dem Import.', button: 'Zum Steuerreport', link: '/steuerreport' }
    : { no: 4, title: 'Steuerreport erstellen', state: 'todo', text: `Daten für ${o!.years.join(', ')}. Ergebnis ansehen und als PDF oder Excel herunterladen.`, button: latestYear ? `Report ${latestYear} öffnen` : 'Zum Steuerreport', link: '/steuerreport', query: latestYear ? { jahr: latestYear } : undefined };

  return [data, prices, review, report];
}

@Component({
  selector: 'ks-home-page',
  imports: [RouterLink, DatePipe, DecimalPipe, MatButtonModule, MatIconModule],
  template: `
    <div class="page-head">
      <h1 i18n="@@home.title">Deine Krypto-Steuer in vier Schritten</h1>
      <p i18n="@@home.lead">
        Importiere deine Daten, lade fehlende Euro-Kurse, kläre offene Punkte und lade den fertigen Steuerreport herunter.
        Der markierte Schritt ist als Nächstes dran.
      </p>
    </div>

    <ol class="steps">
      @for (step of steps(); track step.no) {
        <li class="step" [class]="step.state" [class.next]="step.no === nextNo()" [attr.data-testid]="'step-' + step.no">
          <div class="badge">
            @switch (step.state) {
              @case ('done') { <mat-icon>check</mat-icon> }
              @case ('optional') { <mat-icon>check</mat-icon> }
              @default { {{ step.no }} }
            }
          </div>
          <div class="body">
            <h2>{{ step.title }}</h2>
            <p data-testid="step-text">{{ step.text }}</p>
          </div>
          @if (step.state !== 'blocked') {
            <a
              [matButton]="step.no === nextNo() ? 'filled' : 'outlined'"
              [routerLink]="step.link"
              [queryParams]="step.query ?? null"
              data-testid="step-button"
              >{{ step.button }}</a
            >
          }
        </li>
      }
    </ol>

    @if (store.overview(); as o) {
      @if (o.transactions > 0) {
        <p class="muted facts">
          {{ o.accounts }} <ng-container i18n="@@home.accounts">Konten</ng-container> ·
          {{ o.transactions | number }} <ng-container i18n="@@home.tx">Buchungen</ng-container>
          @if (o.ecbRatesUntil) {
            · <ng-container i18n="@@home.ecb">EZB-Kurse bis</ng-container> {{ o.ecbRatesUntil | date: 'dd.MM.yyyy' }}
          }
          · <a routerLink="/konten" i18n="@@home.holdings">Bestand ansehen</a>
        </p>
      }
    }
  `,
  styles: `
    .steps {
      list-style: none;
      padding: 0;
      margin: 0;
      display: grid;
      gap: 12px;
    }
    .step {
      display: flex;
      align-items: center;
      gap: 20px;
      padding: 20px 24px;
      border-radius: 16px;
      background: var(--mat-sys-surface-container);
      border: 2px solid transparent;
    }
    .step.next {
      border-color: var(--mat-sys-primary);
      background: var(--mat-sys-surface-container-high);
    }
    .step.blocked {
      opacity: 0.55;
    }
    .badge {
      flex: none;
      display: grid;
      place-items: center;
      width: 44px;
      height: 44px;
      border-radius: 50%;
      font: var(--mat-sys-title-medium);
      background: var(--mat-sys-surface-container-highest);
    }
    .step.next .badge {
      background: var(--mat-sys-primary);
      color: var(--mat-sys-on-primary);
    }
    .step.done .badge,
    .step.optional .badge {
      background: #2e7d32;
      color: #fff;
    }
    .body {
      flex: 1;
    }
    h2 {
      margin: 0 0 4px;
      font: var(--mat-sys-title-large);
    }
    .body p {
      margin: 0;
      color: var(--mat-sys-on-surface-variant);
    }
    .facts {
      margin-top: 20px;
    }
    @media (max-width: 640px) {
      .step {
        flex-wrap: wrap;
      }
      .body {
        flex: 1 1 calc(100% - 64px);
      }
    }
  `,
})
export class HomePage {
  protected readonly store = inject(OverviewStore);
  protected readonly steps = computed(() => buildSteps(this.store.overview()));
  /** Der erste Schritt, der eine Aktion braucht; sonst der Steuerreport. */
  protected readonly nextNo = computed(() => this.steps().find((s) => s.state === 'action')?.no ?? 4);

  constructor() {
    this.store.refresh();
  }
}
