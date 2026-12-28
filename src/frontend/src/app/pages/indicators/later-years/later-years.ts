import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { LaterGroup, LaterReturns, Zone } from '../../../core/api/indicator-api';
import { signedPercent } from '../../market/worlds';

const COUNT: Record<number, string> = { 3: 'drei', 5: 'fünf', 10: 'zehn' };
const ZONES: Record<Zone, string> = { low: 'günstig', middle: 'mittel', high: 'teuer' };
const WHAT: Record<string, string> = {
  realPrice: 'alle Rohstoffe zusammen, nach Abzug der Inflation', goldSilver: 'Silber gegenüber Gold',
};

/** Was in den Jahren nach günstigen, mittleren und teuren Zeiten kam: Bewertungen wirken langsam, ein einzelnes Jahr zeigt das nicht. */
@Component({
  selector: 'ks-later-years',
  imports: [MatIconModule],
  templateUrl: './later-years.html',
  styleUrl: './later-years.scss',
})
export class LaterYears {
  readonly later = input.required<LaterReturns>();

  protected readonly years = computed(() => COUNT[this.later().years] ?? `${this.later().years}`);
  protected readonly what = computed(() => WHAT[this.later().indicator] ?? 'US-Aktien nach Abzug der Inflation, ohne Dividenden');
  protected readonly now = computed(() => { const z = this.later().now; return z && ZONES[z]; });
  protected readonly cases = computed(() => this.later().halves.map((h) => h.cases).join(' und '));
  protected readonly thin = computed(() => this.later().halves.some((h) => h.cases < 5));
  /** Beide Zeiträume auf derselben Skala, damit man sie vergleichen kann. */
  protected readonly halves = computed(() => {
    const all = this.later().halves.flatMap((h) => h.groups.map((g) => g.yearly ?? 0));
    const [low, high] = [Math.min(0, ...all), Math.max(0, ...all)];
    const at = (v: number) => ((v - low) / (high - low || 1)) * 100;
    return this.later().halves.map((h) => ({
      span: `${h.from} bis ${h.to}`,
      rows: h.groups.map((g) => ({ name: ZONES[g.key], on: g.key === this.later().now, text: g.yearly === null ? null : signedPercent(g.yearly)!, zero: at(0), left: Math.min(at(0), at(g.yearly ?? 0)), width: Math.abs(at(g.yearly ?? 0) - at(0)), up: (g.yearly ?? 0) >= 0 })),
    }));
  });
  /** Hielt die Reihenfolge günstig vor teuer in beiden Zeiträumen? */
  protected readonly verdict = computed(() => {
    const of = (groups: LaterGroup[], key: Zone) => groups.find((g) => g.key === key)?.yearly ?? null;
    const pairs = this.later().halves.map((h) => { const [low, middle, high] = (['low', 'middle', 'high'] as const).map((k) => of(h.groups, k)); return high === null || (low ?? middle) === null ? null : (low ?? middle)! - high; });
    if (pairs.some((d) => d === null)) return 'Für einen Vergleich kamen nicht alle Lagen oft genug vor.';
    return pairs.every((d) => d! > 0) ? 'Nach günstigeren Zeiten lief es in beiden Zeiträumen besser als nach teuren.' : pairs.every((d) => d! <= 0) ? 'Nach günstigeren Zeiten lief es nicht besser als nach teuren.' : 'Nur in einem Zeitraum lief es nach günstigeren Zeiten besser als nach teuren.';
  });
}
