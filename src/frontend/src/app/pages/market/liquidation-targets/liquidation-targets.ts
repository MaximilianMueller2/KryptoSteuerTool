import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { BitcoinApi, LiquidationView, MarketPhase } from '../../../core/api/bitcoin-api';
import { chance, move, roughUsd } from '../forecast-readings';

const PHASES: Record<MarketPhase, { name: string; rule: string }> = {
  Bear: { name: 'Bärenmarkt', rule: 'In dieser Phase holte der Kurs bisher eher die Shorts über sich.' },
  Correction: { name: 'Korrektur', rule: 'In dieser Phase holte der Kurs bisher eher die Longs unter sich.' },
  Bull: { name: 'Bullenmarkt ohne Korrektur', rule: 'In dieser Phase holte der Kurs bisher eher die Shorts über sich.' },
};

/** Welche Liquidationsbereiche der Kurs in den nächsten Wochen erreichen könnte, je nach Marktphase. */
@Component({
  selector: 'ks-liquidation-targets',
  imports: [RouterLink],
  templateUrl: './liquidation-targets.html',
  styleUrl: './liquidation-targets.scss',
})
export class LiquidationTargets implements OnInit {
  private readonly api = inject(BitcoinApi);
  private readonly data = signal<LiquidationView | null>(null);

  protected readonly days = [7, 14, 30];
  protected readonly phase = computed(() => (this.data()?.phase ? PHASES[this.data()!.phase!] : null));
  protected readonly rows = computed(() => {
    const d = this.data();
    if (!d?.targets.length) return [];
    const likelier = d.targets.length > 1 ? [...d.targets].sort((a, b) => b.chance[2] - a.chance[2])[0] : null;
    return d.targets.map((t) => {
      const middle = (t.from + t.to) / 2;
      return {
        shorts: t.shorts, price: `um ${roughUsd(middle)}`, move: move(middle, d.price), first: t === likelier,
        chances: t.chance.map((c, i) => ({ days: this.days[i], width: c * 100, text: chance(c), usual: chance(t.usual[i]), at: t.usual[i] * 100 })),
      };
    });
  });

  ngOnInit(): void {
    // Ohne die Börse fehlt nur dieser Abschnitt.
    this.api.liquidations().subscribe({ next: (v) => this.data.set(v), error: () => this.data.set(null) });
  }
}
