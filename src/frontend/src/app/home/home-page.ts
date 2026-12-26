import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { Params, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { KsApi, errorMessage } from '../api/ks-api';
import { OverviewStore } from '../api/overview-store';
import { FilingListItem, ProfileOverview } from '../api/models';
import { reportName } from '../filing/report-name';

interface Step {
  id: 'data' | 'crypto' | 'return';
  title: string;
  text: string;
  state: string;
  tone: 'ok' | 'warn' | 'open';
  done: boolean;
  action: string;
  link: string[];
  query?: Params;
}

const plural = (n: number, one: string, many: string) => `${n.toLocaleString('de-DE')} ${n === 1 ? one : many}`;

/** Startseite: führt für ein Steuerjahr durch die drei Schritte und hebt den nächsten hervor; darunter die gespeicherten Krypto-Reports. */
@Component({
  selector: 'ks-home-page',
  imports: [DatePipe, DecimalPipe, RouterLink, MatButtonModule, MatIconModule, MatProgressBarModule],
  template: `
    <div class="page-head">
      <h1><ng-container i18n="@@home.title">Deine Steuer für</ng-container> {{ year() }}</h1>
      <p i18n="@@home.lead">In drei Schritten zur fertigen Steuererklärung. Du kannst jederzeit unterbrechen, alles wird gespeichert.</p>
      @if (years().length > 1) {
        <div class="years" role="group" aria-label="Steuerjahr wählen" i18n-aria-label="@@home.years">
          @for (y of years(); track y) {
            <button type="button" [class.on]="y === year()" [attr.aria-pressed]="y === year()" (click)="picked.set(y)" [attr.data-testid]="'year-' + y">{{ y }}</button>
          }
        </div>
      }
    </div>

    @if (error(); as e) {
      <div class="banner error" role="alert" data-testid="error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
    }

    @if (steps(); as list) {
      <ol class="steps" data-testid="steps">
        @for (s of list; track s.id; let i = $index) {
          <li class="step" [class.next]="s.id === next()" [class.done]="s.done" [attr.data-testid]="'step-' + s.id">
            <span class="no">@if (s.done) { <mat-icon>check</mat-icon> } @else { {{ i + 1 }} }</span>
            <div class="grow">
              <h2>{{ s.title }}</h2>
              <p class="muted">{{ s.text }}</p>
              <span class="state" [class]="s.tone" data-testid="state">{{ s.state }}</span>
            </div>
            <a [matButton]="s.id === next() ? 'filled' : 'text'" [routerLink]="s.link" [queryParams]="s.query" data-testid="go">{{ s.action }}</a>
          </li>
        }
      </ol>
    } @else {
      <mat-progress-bar mode="indeterminate" />
    }

    @if (filings()?.length) {
      <h2 class="section" i18n="@@home.reports">Gespeicherte Krypto-Reports</h2>
      <div class="list" data-testid="filings">
        @for (f of filings(); track f.id) {
          <article class="panel filing" [attr.data-testid]="'filing-' + f.id">
            <div class="top">
              <div class="grow">
                <a class="title" [routerLink]="['/meldung', f.id]">{{ name(f) }}</a>
                <div class="muted small">
                  <ng-container i18n="@@home.savedAt">gespeichert am</ng-container> {{ f.createdAtUtc | date: 'dd.MM.yyyy' }}
                  @if (f.taxpayerName) { · {{ f.taxpayerName }} }
                </div>
              </div>
              @if (f.isDraft) {
                <span class="chip warn" data-testid="status" i18n="@@home.draft">Entwurf · {{ f.findings }} offen</span>
              } @else {
                <span class="chip ok" data-testid="status" i18n="@@home.final">Vollständig</span>
              }
            </div>

            <dl class="numbers">
              <div><dt i18n="@@home.s23">Verkäufe, zu versteuern</dt><dd>{{ f.section23TaxableEur | number: '1.2-2' }} €</dd></div>
              <div><dt i18n="@@home.s22">Staking und Co., zu versteuern</dt><dd>{{ f.section22TaxableEur | number: '1.2-2' }} €</dd></div>
              <div><dt i18n="@@home.futures">Futures, Ergebnis</dt><dd>{{ f.futuresNetEur | number: '1.2-2' }} €</dd></div>
            </dl>

            @if (f.dataChanged) {
              <div class="banner warn changed" data-testid="changed"><mat-icon>update</mat-icon>
                <span class="grow" i18n="@@home.changed">Seitdem sind neue Daten dazugekommen.</span>
                <a matButton routerLink="/meldung/neu" [queryParams]="{ ersetzt: f.id }" i18n="@@home.redo">Neu berechnen</a>
              </div>
            }

            <div class="actions">
              <a matButton="tonal" [routerLink]="['/meldung', f.id]" data-testid="open"><ng-container i18n="@@home.open">Ansehen</ng-container></a>
              <a matButton [href]="url(f.id, 'zip')" download data-testid="zip"><mat-icon>download</mat-icon> <ng-container i18n="@@home.zip">Unterlagen (ZIP)</ng-container></a>
              <span class="grow"></span>
              <button matIconButton type="button" (click)="remove(f)" data-testid="delete" aria-label="Report löschen" i18n-aria-label="@@home.delete"><mat-icon>delete</mat-icon></button>
            </div>
          </article>
        }
      </div>
    }
  `,
  styles: `
    .grow { flex: 1; min-width: 0; }
    .small { font: var(--mat-sys-body-small); }
    .years { display: flex; flex-wrap: wrap; gap: 8px; margin-top: 16px; }
    .years button {
      padding: 6px 16px; border-radius: 999px; border: 1px solid var(--mat-sys-outline-variant); background: none; color: inherit; cursor: pointer;
      font: var(--mat-sys-label-large);
    }
    .years .on { background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); border-color: transparent; }
    .steps { list-style: none; margin: 0; padding: 0; display: grid; gap: 12px; }
    .step {
      display: flex; align-items: center; gap: 20px; flex-wrap: wrap; padding: 20px 24px; border-radius: 16px;
      background: var(--mat-sys-surface-container); border: 2px solid transparent;
    }
    .step.next { border-color: var(--mat-sys-primary); }
    .step .grow { flex: 1 1 240px; }
    .step h2 { font: var(--mat-sys-title-large); margin: 0; }
    .step p { margin: 2px 0 6px; }
    .no {
      display: grid; place-items: center; width: 40px; height: 40px; border-radius: 50%; flex: none; font: var(--mat-sys-title-medium);
      background: var(--mat-sys-surface-container-highest);
    }
    .next .no { background: var(--mat-sys-primary); color: var(--mat-sys-on-primary); }
    .done .no { background: color-mix(in srgb, #2e7d32 25%, transparent); color: var(--ks-ok); }
    .state { font: var(--mat-sys-label-large); }
    .state.ok { color: var(--ks-ok); }
    .state.warn { color: var(--ks-warn); }
    .state.open { color: var(--mat-sys-on-surface-variant); }
    .section { font: var(--mat-sys-title-large); margin: 40px 0 12px; }
    .list { display: grid; gap: 12px; }
    .filing { margin: 0; }
    .top { display: flex; align-items: center; gap: 16px; flex-wrap: wrap; }
    .title { font: var(--mat-sys-title-medium); color: inherit; text-decoration: none; }
    .title:hover { text-decoration: underline; }
    .numbers { display: grid; grid-template-columns: repeat(auto-fit, minmax(200px, 1fr)); gap: 8px 24px; margin: 16px 0; }
    .numbers dt { font: var(--mat-sys-body-small); color: var(--mat-sys-on-surface-variant); }
    .numbers dd { margin: 0; font: var(--mat-sys-title-medium); font-variant-numeric: tabular-nums; }
    .changed { margin: 0 0 12px; }
    .actions { display: flex; align-items: center; gap: 4px; }
    .actions a { white-space: nowrap; }
    @media (max-width: 600px) {
      .filing { padding: 16px; }
      .step { padding: 16px; gap: 12px 16px; align-items: flex-start; }
      .step .grow { flex: 1 1 0; }
      .step > a { flex-basis: 100%; }
    }
  `,
})
export class HomePage {
  private readonly api = inject(KsApi);
  private readonly store = inject(OverviewStore);

  protected readonly filings = signal<FilingListItem[] | null>(null);
  private readonly profiles = signal<ProfileOverview | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly picked = signal<number | null>(null);
  protected readonly name = reportName;

  /** Vorgabe ist das letzte abgeschlossene Jahr; dafür gibt man die nächste Steuererklärung ab. */
  protected readonly year = computed(() => this.picked() ?? new Date().getFullYear() - 1);
  protected readonly years = computed(() => {
    const last = new Date().getFullYear() - 1;
    return [...new Set([...(this.store.overview()?.years ?? []), last])].sort((a, b) => b - a);
  });

  protected readonly steps = computed<Step[] | null>(() => {
    const overview = this.store.overview();
    const filings = this.filings();
    const profiles = this.profiles();
    if (!overview || !filings || !profiles) return null;
    return [this.dataStep(overview.years, overview.accounts, overview.transactions), this.cryptoStep(filings), this.returnStep(profiles)];
  });

  /** Der erste Schritt, der noch nicht erledigt ist. */
  protected readonly next = computed(() => this.steps()?.find((s) => !s.done)?.id ?? null);

  constructor() {
    this.store.refresh();
    this.load();
    this.api.taxProfiles().subscribe({
      next: (p) => this.profiles.set(p),
      error: (e: unknown) => {
        this.profiles.set({ profiles: [], unassignedAccounts: [], years: [] });
        this.error.set(errorMessage(e));
      },
    });
  }

  private dataStep(years: number[], accounts: number, transactions: number): Step {
    const year = this.year();
    const done = years.includes(year);
    return {
      id: 'data', title: 'Daten hochladen', text: 'Exporte deiner Börsen und Broker. Die App ordnet sie von selbst zu.', done,
      tone: done ? 'ok' : 'open',
      state: transactions === 0 ? 'Noch keine Daten'
        : done ? `${plural(accounts, 'Konto', 'Konten')}, ${plural(transactions, 'Buchung', 'Buchungen')}` : `Noch keine Buchungen für ${year}`,
      action: done ? 'Konten ansehen' : 'Daten hochladen', link: ['/konten'],
    };
  }

  private cryptoStep(filings: FilingListItem[]): Step {
    const year = this.year();
    // Die Liste ist nach Speicherzeit sortiert; für den Stand des Jahres zählt der neueste Report.
    const latest = filings.filter((f) => f.year === year).sort((a, b) => b.createdAtUtc.localeCompare(a.createdAtUtc))[0];
    const base = { id: 'crypto' as const, title: 'Krypto prüfen', text: 'Die App rechnet Gewinne und Haltefristen aus und fragt nach, wenn etwas unklar ist.' };
    if (!latest) return { ...base, done: false, tone: 'open', state: 'Noch nicht geprüft', action: 'Prüfen', link: ['/meldung/neu'], query: { jahr: year } };
    if (latest.dataChanged) return { ...base, done: false, tone: 'warn', state: 'Neue Daten seit dem letzten Report', action: 'Neu berechnen', link: ['/meldung/neu'], query: { ersetzt: latest.id } };
    if (latest.isDraft) {
      return {
        ...base, done: false, tone: 'warn', state: `${plural(latest.findings, 'Punkt', 'Punkte')} noch offen`, action: 'Punkte klären',
        link: ['/meldung/neu'], query: { ersetzt: latest.id, schritt: 'pruefen' },
      };
    }
    return { ...base, done: true, tone: 'ok', state: 'Fertig, Krypto-Report gespeichert', action: 'Report ansehen', link: ['/meldung', latest.id] };
  }

  private returnStep(overview: ProfileOverview): Step {
    const year = this.year();
    const persons = overview.profiles.filter((p) => p.kind === 'Person');
    const returns = persons.flatMap((p) => p.returns.filter((r) => r.year === year));
    const base = { id: 'return' as const, title: 'Steuererklärung ausfüllen', text: 'Lohn und Ausgaben ergänzen, Erstattung sehen, Werte nach Mein ELSTER übertragen.' };
    if (returns.length === 0) {
      return persons.length === 0
        ? { ...base, done: false, tone: 'open', state: 'Noch nicht begonnen', action: 'Profil anlegen', link: ['/steuererklaerung/profil/neu'] }
        : { ...base, done: false, tone: 'open', state: 'Noch nicht begonnen', action: 'Starten', link: ['/steuererklaerung'] };
    }
    const done = returns.every((r) => r.submittedAtUtc);
    return {
      ...base, done, tone: done ? 'ok' : 'open', state: done ? 'Abgegeben' : 'In Arbeit', action: done ? 'Ansehen' : 'Weitermachen',
      link: returns.length === 1 ? ['/steuererklaerung', returns[0].id] : ['/steuererklaerung'],
    };
  }

  private load(): void {
    this.api.filings().subscribe({
      next: (f) => this.filings.set(f),
      error: (e: unknown) => {
        this.filings.set([]);
        this.error.set(errorMessage(e));
      },
    });
  }

  protected url(id: string, format: 'zip'): string {
    return this.api.filingReportUrl(id, format);
  }

  protected remove(f: FilingListItem): void {
    if (!confirm(`„${reportName(f)}“ löschen? Deine importierten Daten bleiben erhalten.`)) return;
    this.api.deleteFiling(f.id).subscribe({ next: () => this.load(), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }
}
