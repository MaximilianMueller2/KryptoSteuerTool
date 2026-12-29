import { Component, computed, input } from '@angular/core';
import { Segments } from '../../../core/charts/segments/segments';
import { ForecastView } from '../../../core/api/forecast-api';
import { formatDay, formatNumber } from '../../../core/charts/scales';
import { GRADES, chance, gain, horizonName, move, roughUsd, shortHorizon } from '../forecast-readings';

/** Rückrechnung: Wie gut lagen die Spannen und die Zyklus-Regel früher? */
@Component({
  selector: 'ks-forecast-record',
  imports: [Segments],
  templateUrl: './forecast-record.html',
  styleUrl: './forecast-record.scss',
})
export class ForecastRecord {
  readonly view = input.required<ForecastView>();

  protected readonly inside = computed(() =>
    this.view().outlook.models[0].horizons.filter((h) => h.checks > 0).map((h) => ({ name: horizonName(h.days, false), short: shortHorizon(h.days), share: h.inside80 * 100, text: chance(h.inside80) })));
  /** So weit lag die Mitte in der Hälfte der Fälle höchstens daneben; die Balken vergleichen die Zeiträume. */
  protected readonly typical = computed(() => {
    const known = this.view().outlook.models[0].horizons.filter((h) => h.typical);
    const most = Math.max(...known.map((h) => h.typical!));
    return known.map((h) => ({ name: horizonName(h.days, false), width: (h.typical! / most) * 100, text: `${formatNumber(h.typical! * 100)}\u00a0%` }));
  });
  protected readonly accuracy = computed(() => {
    const [a, name] = [this.view().outlook.accuracy, this.view().coin.name];
    if (!a) return null;
    const years = `${formatNumber(a.years, 1)} Jahre`;
    const why = {
      Best: `Für ${name} gibt es die längste Geschichte, einen eigenen Zyklus und alle Einflüsse.`,
      Good: `Die Prognose für ${name} folgt der für Bitcoin und ließ sich über mehr als fünf Jahre prüfen.`,
      Fair: `Die Prognose für ${name} ließ sich erst über wenige Jahre prüfen.`,
      Rough: `Für ${name} ist die Geschichte zu kurz, oder der Kurs lag früher zu oft außerhalb der Spannen. Sieh die Werte als grobe Richtung.`,
    }[a.grade];
    return { ...GRADES[a.grade], why, learned: `Die App lernt jeden Tag neu aus allen bisherigen Kursen. Geprüft sind ${years}.` };
  });
  protected readonly turns = computed(() =>
    (this.view().outlook.cycle?.checks ?? []).map((c) => ({
      name: `${c.isTop ? 'Hoch' : 'Tief'} ${c.day.slice(0, 4)}`, open: c.open, day: formatDay(c.day), expected: roughUsd(c.expected), actual: roughUsd(c.actual), off: move(c.actual, c.expected),
      from: this.place(c.expected), to: this.place(c.actual), left: Math.min(this.place(c.expected), this.place(c.actual)), width: Math.abs(this.place(c.expected) - this.place(c.actual)),
    })));
  /** Lage auf gemeinsamer logarithmischer Skala, in Prozent der Breite. */
  private readonly place = (price: number): number => {
    const all = (this.view().outlook.cycle?.checks ?? []).flatMap((c) => [c.expected, c.actual]).map(Math.log);
    const [low, high] = [Math.min(...all), Math.max(...all)];
    return 3 + ((Math.log(price) - low) / (high - low || 1)) * 94;
  };
  protected readonly gain = computed(() => {
    const c = this.view().outlook.comparison;
    if (!c) return null;
    const [mix, walk] = [gain(c, 'mix'), gain(c, 'walk')].map((g) => formatNumber(Math.max(0, g) * 100));
    return { year: c.from.slice(0, 4), rows: [{ name: this.view().outlook.beta ? 'Mit Bitcoin und Zyklus' : 'Mit Zyklus und Einflüssen', less: mix }, { name: 'Nur mit Einflüssen', less: walk }] };
  });
}
