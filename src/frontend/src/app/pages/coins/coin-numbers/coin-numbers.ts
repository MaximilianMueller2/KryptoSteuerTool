import { Component, computed, input } from '@angular/core';
import { CoinFacts } from '../../../core/api/coins-api';
import { formatMonth } from '../../../core/charts/scales';
import { bigText, percentText, supplyReading } from '../coin-readings';

/** Größe, Menge und Kursverlauf eines Coins in Zahlen, laufend aktuell. */
@Component({
  selector: 'ks-coin-numbers',
  templateUrl: './coin-numbers.html',
  styleUrl: './coin-numbers.scss',
})
export class CoinNumbers {
  readonly facts = input.required<CoinFacts | null>();

  protected readonly supply = computed(() => this.facts() && supplyReading(this.facts()!));
  protected readonly tiles = computed(() => {
    const f = this.facts();
    if (!f) return [];
    return [
      ...(f.marketCapEur !== null ? [{ label: 'Marktwert', value: `${bigText(f.marketCapEur)}\u00a0€`, about: f.rank !== null ? `Platz ${f.rank} aller Coins` : 'Kurs mal Coins im Umlauf' }] : []),
      ...(f.volumeEur !== null ? [{ label: 'Handel in 24 Stunden', value: `${bigText(f.volumeEur)}\u00a0€`, about: 'Je mehr, desto leichter kommst du rein und raus.' }] : []),
      ...(f.change1y !== null ? [{ label: 'In einem Jahr', value: percentText(f.change1y), about: 'Veränderung des Kurses in Euro' }] : []),
      ...(f.fromHigh !== null ? [{ label: 'Unter dem Höchststand', value: percentText(f.fromHigh), about: f.highOn ? `Höchster Kurs: ${formatMonth(f.highOn)}` : '' }] : []),
    ];
  });
  protected readonly circulating = computed(() => (this.facts()?.circulating != null ? bigText(this.facts()!.circulating!) : ''));
  protected readonly share = computed(() => (this.supply()?.share == null ? null : Math.round(this.supply()!.share! * 100)));
}
