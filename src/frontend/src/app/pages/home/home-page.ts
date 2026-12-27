import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { KsApi, errorMessage } from '../../core/api/ks-api';
import { OverviewStore } from '../../core/stores/overview-store';
import { FilingListItem, ProfileOverview } from '../../core/api/models';
import { NAV_AREAS } from '../../core/navigation/areas';
import { FilingCard } from './filing-card/filing-card';
import { HomeStep, homeSteps } from './home-steps';

/** Startseite: führt für ein Steuerjahr durch die drei Schritte und hebt den nächsten hervor; darunter die gespeicherten Krypto-Reports. */
@Component({
  selector: 'ks-home-page',
  imports: [RouterLink, MatButtonModule, MatIconModule, MatProgressBarModule, FilingCard],
  templateUrl: './home-page.html',
  styleUrl: './home-page.scss',
})
export class HomePage {
  private readonly api = inject(KsApi);
  private readonly store = inject(OverviewStore);

  /** Bereiche neben der Steuer. */
  protected readonly extras = NAV_AREAS.filter((a) => a.id === 'wealth' || a.id === 'market').map((a) => ({ ...a, about: a.id === 'wealth' ? 'Alles, was du besitzt, mit aktuellen Kursen' : 'Lage, Indikatoren und Prognose zu Bitcoin' }));
  protected readonly filings = signal<FilingListItem[] | null>(null);
  private readonly profiles = signal<ProfileOverview | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly picked = signal<number | null>(null);

  /** Vorgabe ist das letzte abgeschlossene Jahr; dafür gibt man die nächste Steuererklärung ab. */
  protected readonly year = computed(() => this.picked() ?? new Date().getFullYear() - 1);
  protected readonly years = computed(() => {
    const last = new Date().getFullYear() - 1;
    return [...new Set([...(this.store.overview()?.years ?? []), last])].sort((a, b) => b - a);
  });

  protected readonly steps = computed<HomeStep[] | null>(() => {
    const overview = this.store.overview();
    const filings = this.filings();
    const profiles = this.profiles();
    if (!overview || !filings || !profiles) return null;
    return homeSteps(this.year(), overview, filings, profiles);
  });

  /** Der erste Schritt, der noch nicht erledigt ist. */
  protected readonly next = computed(() => this.steps()?.find((s) => !s.done)?.id ?? null);

  constructor() {
    this.store.refresh();
    this.loadFilings();
    this.api.taxProfiles().subscribe({
      next: (p) => this.profiles.set(p),
      error: (e: unknown) => {
        this.profiles.set({ profiles: [], unassignedAccounts: [], years: [] });
        this.error.set(errorMessage(e));
      },
    });
  }

  protected loadFilings(): void {
    this.api.filings().subscribe({
      next: (f) => this.filings.set(f),
      error: (e: unknown) => {
        this.filings.set([]);
        this.error.set(errorMessage(e));
      },
    });
  }
}
