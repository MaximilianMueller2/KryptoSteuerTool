import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { Params, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { KsApi, errorMessage } from '../../core/api/ks-api';
import { OverviewStore } from '../../core/stores/overview-store';
import { FilingListItem, ProfileOverview } from '../../core/api/models';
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
  templateUrl: './home-page.html',
  styleUrl: './home-page.scss',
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
