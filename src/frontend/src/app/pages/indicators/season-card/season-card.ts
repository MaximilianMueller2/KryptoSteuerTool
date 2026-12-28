import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { SeasonView, WinterRecord } from '../../../core/api/indicator-api';
import { signedPercent } from '../../market/worlds';
import { VERDICTS, gainPercent } from '../signal-texts';

const SHORT = ['Jan', 'Feb', 'Mär', 'Apr', 'Mai', 'Jun', 'Jul', 'Aug', 'Sep', 'Okt', 'Nov', 'Dez'];

/** Trug ein Monat in zwei getrennten Zeiträumen? Balken je Monat, dazu bei Aktien das Winterhalbjahr. */
@Component({
  selector: 'ks-season-card',
  imports: [MatIconModule],
  templateUrl: './season-card.html',
  styleUrl: './season-card.scss',
})
export class SeasonCard {
  readonly season = input.required<SeasonView>();
  readonly name = input.required<string>();
  readonly winter = input<WinterRecord | null>(null);

  protected readonly spans = computed(() => { const s = this.season(); return [`${s.from} bis ${s.split - 1}`, `${s.split} bis ${s.to}`]; });
  protected readonly months = computed(() => {
    const all = this.season().months.flatMap((m) => [m.first, m.second]);
    const [low, high] = [Math.min(0, ...all), Math.max(0, ...all)];
    const at = (v: number) => ((v - low) / (high - low || 1)) * 100;
    const bar = (v: number) => ({ bottom: Math.min(at(0), at(v)), height: Math.abs(at(v) - at(0)), up: v >= 0, text: signedPercent(v)! });
    return this.season().months.map((m) => ({ name: SHORT[m.month - 1], zero: at(0), bars: [bar(m.first), bar(m.second)] }));
  });
  /** Zwölf Münzwürfe zeigen in sechs Fällen dasselbe; erst ab zehn ist es auffällig. */
  protected readonly headline = computed(() => (this.season().steady >= 10 ? 'Auffällig: Fast alle Monate hielten sich an ihr Muster' : 'Einzelne Monate sind kein verlässliches Muster'));
  protected readonly half = computed(() => {
    const w = this.winter();
    return w && { ...VERDICTS[w.verdict], rows: w.halves.map((h) => ({ span: `${h.from} bis ${h.to}`, count: `${h.better} von ${h.markets}`, gain: signedPercent(gainPercent(h))! })) };
  });
}
