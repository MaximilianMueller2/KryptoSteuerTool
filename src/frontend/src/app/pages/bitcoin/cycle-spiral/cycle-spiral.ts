import { Component, computed, input, signal } from '@angular/core';
import { BitcoinPrice, BitcoinView } from '../../../core/api/bitcoin-api';
import { formatDay, formatUsd, formatUsdShort } from '../../../core/charts/scales';
import { ChoiceOption, ChoicePicker } from '../../../core/choice/choice';
import { ChartCard } from '../chart-card/chart-card';
import { cycleYears, extremeLabel, formatRange, lastIndex, lastPrice, strengthLabel, theoryReading } from '../bitcoin-readings';
import { CycleYearCards } from '../cycle-years/cycle-years';
import { MARGIN, OUTER, SIZE, SpiralGeometry, labelArc, polar } from './spiral-geometry';

/** Stelle im sichtbaren Ausschnitt in Prozent, für Elemente über dem Bild. */
const shareOf = (p: { x: number; y: number }) => ({ left: ((p.x - MARGIN) / (SIZE - 2 * MARGIN)) * 100, top: ((p.y - MARGIN) / (SIZE - 2 * MARGIN)) * 100 });

/** Vierjahreszyklus als Spirale: jedes Viertel ist ein Jahr des Zyklus, die Farbe zeigt, wie stark der Kurs lief, große Punkte sind Hochs und Tiefs. */
@Component({
  selector: 'ks-cycle-spiral',
  imports: [ChartCard, ChoicePicker, CycleYearCards],
  templateUrl: './cycle-spiral.html',
  styleUrl: './cycle-spiral.scss',
})
export class CycleSpiral {
  readonly view = input.required<BitcoinView>();
  /** Laufender Kurs für den Punkt „Heute“. */
  readonly price = input<BitcoinPrice | null>(null);

  protected readonly box = `${MARGIN} ${MARGIN} ${SIZE - 2 * MARGIN} ${SIZE - 2 * MARGIN}`;
  protected readonly outer = OUTER;
  protected readonly hoverIndex = signal<number | null>(null);
  protected readonly swatches = Array.from({ length: 9 }, (_, i) => i);
  protected readonly spokes = Array.from({ length: 4 }, (_, i) => polar((i / 4) * 2 * Math.PI, OUTER));
  /** Hervorgehobene Umdrehung (ihr erstes Jahr); 0 zeigt alle, die laufende am kräftigsten. */
  protected readonly picked = signal(0);

  /** Die vier Jahre des Zyklus mit ihrer Beschriftung am Rand. */
  protected readonly quarters = computed(() =>
    cycleYears(this.view()).map((q, i) => {
      const [from, middle] = [(i / 4) * 2 * Math.PI, ((i + 0.5) / 4) * 2 * Math.PI];
      const [a, b] = [polar(from, OUTER), polar(from + Math.PI / 2, OUTER)];
      return {
        ...q, id: `ks-quarter-${i}`, titlePath: labelArc(middle, OUTER + 52, 1.5), yearsPath: labelArc(middle, OUTER + 18, 1.5),
        list: [2013, 2017, 2021, 2025].map((y) => y + i).join(' · '), sector: `M500,500L${a.x},${a.y}A${OUTER},${OUTER} 0 0 1 ${b.x},${b.y}Z`,
      };
    }));

  private readonly geometry = computed(() => new SpiralGeometry(this.view()));
  protected readonly turns = computed(() => this.geometry().turns());
  protected readonly turnOptions = computed<ChoiceOption<number>[]>(() => [
    { id: 0, label: 'All Cycles' }, ...this.turns().map((t) => ({ id: t.from, label: `${t.from}–${t.to}` })),
  ]);
  protected readonly rings = computed(() => this.geometry().rings().map((r) => ({ radius: r.radius, label: formatUsdShort(10 ** r.exp) })));
  protected readonly reading = computed(() => theoryReading(this.view()));
  protected readonly window = computed(() => {
    const low = this.view().theory.nextLow;
    return low ? { path: SpiralGeometry.sector(low), label: formatRange(low) } : null;
  });
  protected readonly dots = computed(() =>
    this.view().extremes.map((e) => {
      const p = this.geometry().onDay(e.day, e.price);
      // Beschriftung nach außen versetzt, damit sie nicht auf der Linie liegt.
      const length = Math.hypot(p.x - SIZE / 2, p.y - SIZE / 2) || 1;
      const [dx, dy] = [(p.x - SIZE / 2) / length, (p.y - SIZE / 2) / length];
      return { ...e, ...p, lx: p.x - dx * 26, ly: p.y - dy * 26 + 6, anchor: dx > 0.35 ? 'end' : dx < -0.35 ? 'start' : 'middle', label: extremeLabel(e), price: formatUsd(e.price), date: formatDay(e.day) };
    }));
  protected readonly now = computed(() => {
    const price = this.price()?.usd ?? lastPrice(this.view());
    const p = this.geometry().today(price);
    // Beschriftung in Laufrichtung der Linie, wo noch nichts gezeichnet ist.
    const radius = Math.hypot(p.x - SIZE / 2, p.y - SIZE / 2) || 1;
    const [dx, dy] = [-(p.y - SIZE / 2) / radius, (p.x - SIZE / 2) / radius];
    const side = Math.abs(dx) < 0.4 ? 'middle' : dx > 0 ? 'start' : 'end';
    return { ...p, ...shareOf(p), price: formatUsd(price), side, lx: p.x + dx * 24, ly: p.y + dy * 38 + 9 };
  });

  protected readonly tip = computed(() => {
    const index = this.hoverIndex();
    if (index === null) return null;
    const p = this.geometry().at(index);
    const strength = this.view().lines.strength[index];
    return {
      ...shareOf(p), point: p, title: formatDay(this.geometry().dayOf(index)), price: formatUsd(this.view().closes[index]),
      strength: strength === null ? null : strengthLabel(strength),
    };
  });

  protected point(event: PointerEvent): void {
    const box = (event.currentTarget as Element).getBoundingClientRect();
    const scale = (SIZE - 2 * MARGIN) / box.width;
    this.hoverIndex.set(this.geometry().nearest(MARGIN + (event.clientX - box.left) * scale, MARGIN + (event.clientY - box.top) * scale)?.index ?? null);
  }

  protected key(event: KeyboardEvent): void {
    const move = { ArrowLeft: -14, ArrowRight: 14 }[event.key];
    const end = lastIndex(this.view());
    if (move) {
      event.preventDefault();
      this.hoverIndex.update((h) => Math.min(end, Math.max(0, (h ?? end) + move)));
    } else if (event.key === 'Escape') this.hoverIndex.set(null);
  }
}
