import { Component, computed } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { ChoicePicker } from '../../../core/choice/choice';
import { parseAmount } from '../../wealth/amount';
import { remembered } from '../../../core/live/remembered';
import { VenueCard } from './venue-card/venue-card';
import { AMOUNTS, NEEDS, Priority, Wishes, rank, reserveFor } from './venue-rating';
import { AS_OF, Home, LEFT_OUT, Need, Purpose, VENUES } from './venues';
import { PageInfo } from '../../../core/navigation/page-info/page-info';

/** Sucht nach Wohnort, Zweck und Wünschen die passende Börse oder den passenden Broker. Fragt keinen Standort ab und sendet nichts. */
@Component({
  selector: 'ks-venue-finder',
  imports: [ChoicePicker, PageInfo, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, VenueCard],
  templateUrl: './venue-finder.html',
  styleUrl: './venue-finder.scss',
})
export class VenueFinder {
  protected readonly asOf = AS_OF;
  protected readonly count = VENUES.length;
  protected readonly homes: { id: Home; label: string }[] = [
    { id: 'DE', label: 'Deutschland' }, { id: 'AT', label: 'Österreich' }, { id: 'CH', label: 'Schweiz' }, { id: 'EEA', label: 'Anderes EU-Land' },
  ];
  protected readonly purposes: { id: Purpose; label: string; icon: string }[] = [
    { id: 'crypto', label: 'Krypto', icon: 'currency_bitcoin' }, { id: 'stocks', label: 'Aktien und ETFs', icon: 'show_chart' }, { id: 'both', label: 'Beides in einer App', icon: 'join_full' },
  ];
  protected readonly priorities: { id: Priority; label: string; icon: string }[] = [
    { id: 'balanced', label: 'Ausgewogen', icon: 'balance' }, { id: 'cost', label: 'Günstig', icon: 'payments' }, { id: 'safety', label: 'Schutz bei Pleite', icon: 'shield' }, { id: 'stress', label: 'Auch im Ansturm erreichbar', icon: 'speed' },
  ];
  protected readonly walletOption = [{ id: 'wallet', label: 'Nur mit Auszahlung auf eigene Wallet' }];
  protected readonly amounts = computed(() => AMOUNTS.map((a) => ({ id: a, label: this.amountText(a) })));

  private readonly stored = remembered<Wishes>('venue-wishes');
  protected readonly wishes = computed<Wishes>(() => this.stored() ?? { home: 'DE', purpose: 'crypto', amount: 1000, priority: 'balanced', wallet: false, needs: [] });
  protected readonly needs = computed(() => NEEDS.filter((n) => n.purposes.includes(this.wishes().purpose)));
  /** Der eigene Betrag steht nur im Feld, wenn er keinem Knopf entspricht. */
  protected readonly ownAmount = computed(() => (AMOUNTS.includes(this.wishes().amount) ? '' : this.wishes().amount.toLocaleString('de-DE', { useGrouping: false })));
  protected readonly currency = computed(() => (this.wishes().home === 'CH' ? 'CHF' : 'EUR'));
  private readonly ranked = computed(() => rank(this.wishes(), VENUES));
  protected readonly best = computed(() => this.ranked().at(0) ?? null);
  protected readonly reserve = computed(() => (this.best() ? reserveFor(this.ranked()) : null));
  /** Anbieter mit derselben Bewertung wie der erste; die Reihenfolge entscheidet dann höchstens die Gebühr. */
  protected readonly tied = computed(() => this.ranked().slice(1).filter((r) => r.missing.length === this.best()!.missing.length && r.partial === this.best()!.partial && this.best()!.score - r.score < 0.005).map((r) => r.venue.name).join(', '));
  /** Was dem Ersten von den gewünschten Funktionen fehlt und wer es stattdessen am besten kann. */
  protected readonly gaps = computed(() => (this.best()?.missing ?? []).map((m) => ({ ...m, who: this.ranked().find((r) => !r.missing.some((x) => x.id === m.id))?.venue.name ?? null })));
  protected readonly others = computed(() => this.ranked().filter((r) => r !== this.best() && r !== this.reserve()));
  /** Bedeutung der Farbpunkte in der Liste, in ihrer Reihenfolge. */
  protected readonly labels = computed(() => this.others()[0]?.criteria.map((c) => c.label).join(', '));
  /** Die MiCA-Regeln gelten nur in der EU und im EWR. */
  protected readonly leftOut = computed(() => (this.wishes().home === 'CH' ? [] : LEFT_OUT.filter((l) => l.purposes.includes(this.wishes().purpose))));

  protected set<K extends keyof Wishes>(key: K, value: Wishes[K]): void {
    this.stored.set({ ...this.wishes(), [key]: value });
  }

  protected needed(id: Need): boolean {
    return this.wishes().needs.includes(id);
  }

  protected toggle(id: Need): void {
    this.set('needs', this.needed(id) ? this.wishes().needs.filter((n) => n !== id) : [...this.wishes().needs, id]);
  }

  protected setAmount(text: string): void {
    const amount = parseAmount(text);
    if (amount) this.set('amount', amount);
  }

  protected amountText(amount: number): string {
    return `${amount.toLocaleString('de-DE')} ${this.currency() === 'CHF' ? 'CHF' : '€'}`;
  }
}
