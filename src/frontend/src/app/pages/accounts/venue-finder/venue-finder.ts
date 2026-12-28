import { Component, computed } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { remembered } from '../../../core/live/remembered';
import { VenueCard } from './venue-card/venue-card';
import { Priority, Wishes, rank, reserveFor } from './venue-rating';
import { AS_OF, Home, LEFT_OUT, Purpose, VENUES } from './venues';

/** Sucht nach Wohnort, Zweck und Wünschen die passende Börse oder den passenden Broker. Fragt keinen Standort ab und sendet nichts. */
@Component({
  selector: 'ks-venue-finder',
  imports: [RouterLink, MatButtonModule, MatIconModule, VenueCard],
  templateUrl: './venue-finder.html',
  styleUrl: './venue-finder.scss',
})
export class VenueFinder {
  protected readonly asOf = AS_OF;
  protected readonly homes: { id: Home; label: string }[] = [
    { id: 'DE', label: 'Deutschland' }, { id: 'AT', label: 'Österreich' }, { id: 'CH', label: 'Schweiz' }, { id: 'EEA', label: 'Anderes EU-Land' },
  ];
  protected readonly purposes: { id: Purpose; label: string; icon: string }[] = [
    { id: 'crypto', label: 'Krypto', icon: 'currency_bitcoin' }, { id: 'stocks', label: 'Aktien und ETFs', icon: 'show_chart' }, { id: 'both', label: 'Beides in einer App', icon: 'join_full' },
  ];
  protected readonly priorities: { id: Priority; label: string; icon: string }[] = [
    { id: 'balanced', label: 'Ausgewogen', icon: 'balance' }, { id: 'cost', label: 'Günstig', icon: 'savings' }, { id: 'safety', label: 'Schutz bei Pleite', icon: 'shield' }, { id: 'stress', label: 'Auch im Ansturm erreichbar', icon: 'bolt' },
  ];
  protected readonly amounts = [100, 1000, 10_000];

  private readonly stored = remembered<Wishes>('venue-wishes');
  protected readonly wishes = computed<Wishes>(() => this.stored() ?? { home: 'DE', purpose: 'crypto', amount: 1000, priority: 'balanced', wallet: false });
  protected readonly currency = computed(() => (this.wishes().home === 'CH' ? 'CHF' : 'EUR'));
  private readonly ranked = computed(() => rank(this.wishes(), VENUES));
  protected readonly best = computed(() => this.ranked().at(0) ?? null);
  protected readonly reserve = computed(() => (this.best() ? reserveFor(this.ranked()) : null));
  /** Anbieter mit derselben Bewertung wie der erste; die Reihenfolge entscheidet dann höchstens die Gebühr. */
  protected readonly tied = computed(() => this.ranked().slice(1).filter((r) => this.best()!.score - r.score < 0.005).map((r) => r.venue.name).join(', '));
  protected readonly others = computed(() => this.ranked().filter((r) => r !== this.best() && r !== this.reserve()));
  /** Bedeutung der Farbpunkte in der Liste, in ihrer Reihenfolge. */
  protected readonly labels = computed(() => this.others()[0]?.criteria.map((c) => c.label).join(', '));
  /** Die MiCA-Regeln gelten nur in der EU und im EWR. */
  protected readonly leftOut = computed(() => (this.wishes().home === 'CH' ? [] : LEFT_OUT.filter((l) => l.purposes.includes(this.wishes().purpose))));

  protected set<K extends keyof Wishes>(key: K, value: Wishes[K]): void {
    this.stored.set({ ...this.wishes(), [key]: value });
  }

  protected amountText(amount: number): string {
    return `${amount.toLocaleString('de-DE')} ${this.currency() === 'CHF' ? 'CHF' : '€'}`;
  }
}
