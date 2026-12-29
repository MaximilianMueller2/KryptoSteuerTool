import { Component, computed, input, output } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { InvestingView } from '../../../core/api/finance-api';
import { euros, formText, marketRow, monthOf, monthsNote, percent, planRows, targetRows } from './investing-view';

/** Aufteilung nach Anlageklassen mit Beträgen, Anlageform je Ziel und Lage der Märkte. Nennt nie bestimmte Produkte. */
@Component({ selector: 'ks-investing', imports: [MatIconModule, RouterLink], templateUrl: './investing.html', styleUrl: './investing.scss' })
export class Investing {
  readonly view = input.required<InvestingView>();
  readonly busy = input(false);
  /** Eigener Anteil an Krypto; `null` ohne eigene Wahl. */
  readonly cryptoChosen = output<number | null>();

  protected readonly euros = euros;
  protected readonly percent = percent;
  protected readonly monthOf = monthOf;
  protected readonly cryptoChoices = [0, 0.02, 0.05, 0.1];

  protected readonly mix = computed(() => this.view().mixes?.mixes.find((m) => m.level === this.view().profile.level) ?? null);
  protected readonly rows = computed(() => (this.view().plan ? planRows(this.view().plan!.rows) : this.mix() ? targetRows(this.mix()!) : []));
  protected readonly once = computed(() => this.rows().filter((r) => r.once > 0));
  protected readonly later = computed(() => {
    const from = this.view().plan?.from;
    return from && from > new Date().toISOString().slice(0, 10) ? monthOf(from) : null;
  });
  protected readonly way = computed(() => monthsNote(this.view()));
  protected readonly crypto = computed(() => this.view().crypto ?? this.view().plan?.rows.find((r) => r.kind === 'Crypto')?.target ?? 0);
  protected readonly goals = computed(() => this.view().goals.map((g) => ({ ...g, text: formText(g) })));
  /** Bitcoin nur, wenn Krypto eine Rolle spielt. */
  protected readonly markets = computed(() => this.view().markets.filter((m) => m.kind !== 'Crypto' || this.crypto() > 0 || (this.view().plan?.rows.some((r) => r.kind === 'Crypto') ?? false)).map(marketRow));
}
