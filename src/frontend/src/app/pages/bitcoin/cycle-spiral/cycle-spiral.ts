import { Component, computed, input, signal } from '@angular/core';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { formatDay, formatUsd, formatUsdShort } from '../../../core/charts/scales';
import { ChartCard } from '../chart-card/chart-card';
import { extremeLabel, formatRange, lastIndex, strengthLabel, theoryReading } from '../bitcoin-readings';
import { OUTER, SIZE, SpiralGeometry, labelArc, polar } from './spiral-geometry';

/** Stimmung je Halbjahr, wie sie zum Vierjahreszyklus erzählt wird; beginnt oben im Uhrzeigersinn. */
const PHASES = ['Zuversicht', 'Euphorie', 'Verdrängung', 'Kapitulation', 'Ernüchterung', 'Zweifel', 'Hoffnung', 'Aufbruch'];
const YEARS = ["2009 · '13 · '17 · '21 · '25", "2010 · '14 · '18 · '22 · '26", "2011 · '15 · '19 · '23 · '27", "2012 · '16 · '20 · '24 · '28"];

/** Vierjahreszyklus als Spirale: Farbe zeigt Bulle oder Bär, große Punkte die Hochs (überhitzt) und Tiefs (Kapitulation). */
@Component({
  selector: 'ks-cycle-spiral',
  imports: [ChartCard],
  templateUrl: './cycle-spiral.html',
  styleUrl: './cycle-spiral.scss',
})
export class CycleSpiral {
  readonly view = input.required<BitcoinView>();

  protected readonly size = SIZE;
  protected readonly outer = OUTER;
  protected readonly hoverIndex = signal<number | null>(null);
  protected readonly swatches = Array.from({ length: 9 }, (_, i) => i);
  protected readonly phases = PHASES.map((name, i) => ({ name, id: `ks-phase-${i}`, path: labelArc(((i + 0.5) / 8) * 2 * Math.PI, OUTER + 62, 0.76) }));
  protected readonly years = YEARS.map((name, i) => ({ name, id: `ks-years-${i}`, path: labelArc((i / 4) * 2 * Math.PI, OUTER + 14, 1.1) }));
  protected readonly spokes = Array.from({ length: 8 }, (_, i) => ({ ...polar((i / 8) * 2 * Math.PI, OUTER), main: i % 2 === 0 }));

  private readonly geometry = computed(() => new SpiralGeometry(this.view()));
  protected readonly segments = computed(() => this.geometry().segments());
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
  protected readonly now = computed(() => this.geometry().at(lastIndex(this.view())));

  protected readonly tip = computed(() => {
    const index = this.hoverIndex();
    if (index === null) return null;
    const p = this.geometry().at(index);
    const strength = this.view().lines.strength[index];
    return {
      x: (p.x / SIZE) * 100, y: (p.y / SIZE) * 100, point: p, title: formatDay(this.geometry().dayOf(index)), price: formatUsd(this.view().closes[index]),
      strength: strength === null ? null : strengthLabel(strength),
    };
  });

  protected point(event: PointerEvent): void {
    const box = (event.currentTarget as Element).getBoundingClientRect();
    const scale = SIZE / box.width;
    this.hoverIndex.set(this.geometry().nearest((event.clientX - box.left) * scale, (event.clientY - box.top) * scale)?.index ?? null);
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
