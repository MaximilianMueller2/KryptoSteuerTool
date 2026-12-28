import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { TurnSign, TurnZone } from '../../../core/api/chart-api';
import type { PriceUnit } from '../../../core/charts/scales';
import { NEEDED, SIGNS, zoneReading } from '../chart-readings';

/** Sechs Anzeichen für einen Boden oder ein Hoch, erfüllte hervorgehoben. */
@Component({
  selector: 'ks-turn-signs',
  imports: [MatIconModule],
  templateUrl: './turn-signs.html',
  styleUrl: './turn-signs.scss',
})
export class TurnSigns {
  readonly isTop = input.required<boolean>();
  readonly signs = input.required<TurnSign[]>();
  readonly zone = input<TurnZone | null>(null);
  readonly record = input('');
  readonly unit = input<PriceUnit>('usd');

  protected readonly needed = NEEDED;
  protected readonly rows = computed(() => SIGNS.map((s) => ({ name: s.name, about: this.isTop() ? s.top : s.bottom, met: this.signs().includes(s.id) })));
  protected readonly met = computed(() => this.signs().length);
  protected readonly zoneText = computed(() => {
    const z = this.zone();
    if (!z) return '';
    return z.confirmed === null ? `${zoneReading(z, this.unit())}, dafür fehlt ein Schlusskurs ${z.isTop ? 'darunter' : 'darüber'}` : zoneReading(z, this.unit());
  });
}
