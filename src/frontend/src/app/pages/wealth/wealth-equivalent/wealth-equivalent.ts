import { Component, computed, input, linkedSignal, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { WealthHistoryView, WealthView } from '../../../core/api/wealth-api';
import { formatEur, formatEurShort } from '../../../core/charts/scales';
import { courseOf, isKnown } from '../wealth-classes';
import { EQUIVALENTS, Equivalent, KINDS } from './equivalents';
import { choicesFor, equivalentOf, next, ratioText, replay } from './pick-equivalent';

/** Nur ob der Vergleich zu sehen ist, nie welcher: Der Gegenstand verriete, wie viel jemand hat. */
const KEY = 'ks-gegenwert';
/** So viele Tage spielt die Auswahl nach. */
const DAYS = 30;

/** Größenvergleich: ein Gegenstand, der ungefähr so viel kostet, wie das Vermögen wert ist. Rechnet nichts Eigenes, sondern nimmt die Summe der Seite. */
@Component({
  selector: 'ks-wealth-equivalent',
  imports: [MatButtonModule, MatIconModule],
  templateUrl: './wealth-equivalent.html',
  styleUrl: './wealth-equivalent.scss',
})
export class WealthEquivalent {
  readonly view = input.required<WealthView>();
  readonly history = input<WealthHistoryView | null>(null);

  protected readonly hidden = signal(readHidden());
  private readonly total = computed(() => (isKnown(this.view()) ? this.view().totalEur : 0));
  /** Fehlen noch Kurse, ist die Summe zu klein; so lange wechselt der Gegenstand nicht. */
  private readonly incomplete = computed(() => !!this.view().refreshing);

  private readonly auto = linkedSignal<{ eur: number; history: WealthHistoryView | null; incomplete: boolean }, Equivalent | null>({
    source: () => ({ eur: this.total(), history: this.history(), incomplete: this.incomplete() }),
    computation: (now, before) => {
      if (before?.value && now.incomplete) return before.value;
      // Der Verlauf zählt nur beim ersten Mal; danach gilt, was schon da steht.
      const first = now.history && !before?.source.history;
      const start = first ? replay(courseOf(now.history!, 'all').values.slice(-DAYS)) : (before?.value ?? null);
      return equivalentOf(now.eur, start);
    },
  });
  /** Selbst weitergeblättert; neue Kurse ändern daran nichts. */
  private readonly own = signal<string | null>(null);
  protected readonly shown = computed(() => this.auto() && (EQUIVALENTS.find((e) => e.id === this.own()) ?? this.auto()));
  private readonly choices = computed(() => (this.shown() ? choicesFor(this.total(), this.shown()!) : []));
  protected readonly more = computed(() => this.choices().length > 1);
  protected readonly ratio = computed(() => (this.shown() ? ratioText(this.total(), this.shown()!) : ''));

  protected readonly kindOf = (e: Equivalent): string => KINDS[e.kind];
  protected readonly price = (eur: number): string => (eur >= 1e6 ? formatEurShort(eur) : formatEur(eur));
  protected readonly stand = (e: Equivalent): string => e.asOf.split('-').reverse().join('/');

  protected another(): void {
    const e = next(this.choices(), this.shown()!);
    this.own.set(e === this.auto() ? null : e.id);
  }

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
