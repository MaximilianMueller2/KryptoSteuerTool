import { Component, computed, input, linkedSignal, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { WealthHistoryView, WealthView } from '../../../core/api/wealth-api';
import { formatEur, formatEurShort } from '../../../core/charts/scales';
import { courseOf, isKnown } from '../wealth-classes';
import { Equivalent } from './equivalents';
import { around, barsOf, equivalentOf, replay } from './pick-equivalent';

/** Nur ob der Vergleich zu sehen ist, nie welcher: Die Auswahl verriete, wie viel jemand hat. */
const KEY = 'ks-gegenwert';
/** So viele Tage spielt die Auswahl nach. */
const DAYS = 30;

/** Größenordnung: das Vermögen neben bekannten Preisen. Rechnet nichts Eigenes, sondern nimmt die Summe der Seite. */
@Component({
  selector: 'ks-wealth-equivalent',
  imports: [MatButtonModule],
  templateUrl: './wealth-equivalent.html',
  styleUrl: './wealth-equivalent.scss',
})
export class WealthEquivalent {
  readonly view = input.required<WealthView>();
  readonly history = input<WealthHistoryView | null>(null);

  protected readonly hidden = signal(readHidden());
  private readonly total = computed(() => (isKnown(this.view()) ? this.view().totalEur : 0));
  /** Fehlen noch Kurse, ist die Summe zu klein; so lange wechselt die Auswahl nicht. */
  private readonly incomplete = computed(() => !!this.view().refreshing);

  private readonly nearest = linkedSignal<{ eur: number; history: WealthHistoryView | null; incomplete: boolean }, Equivalent | null>({
    source: () => ({ eur: this.total(), history: this.history(), incomplete: this.incomplete() }),
    computation: (now, before) => {
      if (before?.value && now.incomplete) return before.value;
      // Der Verlauf zählt nur beim ersten Mal; danach gilt, was schon da steht.
      const first = now.history && !before?.source.history;
      const start = first ? replay(courseOf(now.history!, 'all').values.slice(-DAYS)) : (before?.value ?? null);
      return equivalentOf(now.eur, start);
    },
  });
  protected readonly prices = computed(() => { const e = this.nearest(); return e ? around(e) : []; });
  protected readonly bars = computed(() => barsOf(this.total(), this.prices()));

  protected readonly price = (eur: number): string => (eur >= 1e6 ? formatEurShort(eur) : formatEur(eur));
  protected readonly stand = (e: Equivalent): string => e.asOf.split('-').reverse().join('/');

  protected show(visible: boolean): void {
    this.hidden.set(!visible);
    try {
      if (visible) localStorage.removeItem(KEY);
      else localStorage.setItem(KEY, 'aus');
    } catch {
      // Ohne Speicher gilt die Wahl bis zum Neuladen.
    }
  }
}

function readHidden(): boolean {
  try {
    return localStorage.getItem(KEY) === 'aus';
  } catch {
    return false;
  }
}
