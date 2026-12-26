import { Component, ElementRef, computed, input, output, viewChild } from '@angular/core';
import { thin } from '../scales';
import { MIN_DAYS, Span, clampSpan, moveSpan } from '../span';

type Grip = 'from' | 'to' | 'move';

const HEIGHT = 36;
const POINTS = 400;

/** Leiste mit dem ganzen Verlauf: Die Griffe wählen den Ausschnitt, die Mitte verschiebt ihn. */
@Component({
  selector: 'ks-chart-navigator',
  templateUrl: './chart-navigator.html',
  styleUrl: './chart-navigator.scss',
})
export class ChartNavigator {
  readonly values = input.required<readonly (number | null | undefined)[]>();
  readonly bounds = input.required<Span>();
  readonly span = input.required<Span>();
  readonly log = input(false);
  /** Beschriftung eines Tags für Vorleseprogramme. */
  readonly dayLabel = input.required<(index: number) => string>();
  readonly spanChange = output<Span>();

  private readonly bar = viewChild.required<ElementRef<HTMLElement>>('bar');
  private drag: { grip: Grip; at: number; span: Span } | null = null;

  protected readonly left = computed(() => this.percent(this.span().from));
  protected readonly right = computed(() => this.percent(this.span().to));
  protected readonly viewBox = `0 0 ${POINTS} ${HEIGHT}`;

  protected readonly path = computed(() => {
    const { from, to } = this.bounds();
    const scale = (v: number) => (this.log() ? Math.log(Math.max(v, 1e-9)) : v);
    const points = thin(this.values(), from, to, POINTS / 2).map((i) => ({ x: this.percent(i) * POINTS / 100, y: scale(this.values()[i]!) }));
    const min = Math.min(...points.map((p) => p.y));
    const range = Math.max(...points.map((p) => p.y)) - min || 1;
    return points.length > 1 ? `M${points.map((p) => `${p.x.toFixed(1)},${(HEIGHT - 4 - ((p.y - min) / range) * (HEIGHT - 8)).toFixed(1)}`).join('L')}` : '';
  });

  protected grab(event: PointerEvent, grip: Grip): void {
    event.preventDefault();
    event.stopPropagation();
    this.drag = { grip, at: event.clientX, span: this.span() };
    this.bar().nativeElement.setPointerCapture?.(event.pointerId);
  }

  protected moved(event: PointerEvent): void {
    if (!this.drag) return;
    const { grip, at, span } = this.drag;
    const days = ((event.clientX - at) / Math.max(1, this.bar().nativeElement.getBoundingClientRect().width)) * (this.bounds().to - this.bounds().from);
    this.shift(grip, span, days);
  }

  protected drop(): void {
    this.drag = null;
  }

  protected key(event: KeyboardEvent, grip: Grip): void {
    const step = Math.max(1, Math.round((this.bounds().to - this.bounds().from) * (event.shiftKey ? 0.1 : 0.01)));
    const days = { ArrowLeft: -step, ArrowDown: -step, ArrowRight: step, ArrowUp: step }[event.key];
    if (!days) return;
    event.preventDefault();
    this.shift(grip, this.span(), days);
  }

  private shift(grip: Grip, span: Span, days: number): void {
    const { from, to } = span;
    this.spanChange.emit(
      grip === 'move' ? moveSpan(span, this.bounds(), days)
        : clampSpan(grip === 'from' ? { from: Math.min(from + days, to - MIN_DAYS), to } : { from, to: Math.max(to + days, from + MIN_DAYS) }, this.bounds()));
  }

  private percent(index: number): number {
    const { from, to } = this.bounds();
    return ((index - from) / Math.max(1, to - from)) * 100;
  }
}
