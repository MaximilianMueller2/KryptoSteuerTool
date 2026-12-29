import { signal } from '@angular/core';
import { Span, moveSpan, zoomSpan } from './span';
import { zoomOf } from '../screen-zoom';

/** So weit muss die Maus gezogen werden, damit es als Auswahl gilt. */
const DRAG_PIXELS = 8;

export interface GestureTarget {
  span: () => Span;
  bounds: () => Span;
  /** Lohnt sich ein Ausschnitt überhaupt? */
  enabled: () => boolean;
  /** Bildschirmstelle zu Index und Index zu Stelle im Schaubild. */
  indexAt: (clientX: number) => number;
  x: (index: number) => number;
  pick: (span: Span) => void;
  reset: () => void;
}

/** Bedienung eines Schaubilds mit Maus, zwei Fingern, Mausrad und Tastatur: Fadenkreuz, Ausschnitt ziehen, zoomen, verschieben. */
export class SpanGestures {
  readonly hover = signal<number | null>(null);
  /** Höhe des Zeigers im Schaubild; `null` bei Bedienung mit der Tastatur. */
  readonly height = signal<number | null>(null);
  readonly selection = signal<{ x: number; width: number } | null>(null);

  private readonly pointers = new Map<number, number>();
  private pinch: { distance: number; middle: number; span: Span } | null = null;
  private dragFrom: number | null = null;

  constructor(private readonly target: GestureTarget) {}

  down(event: PointerEvent): void {
    const t = this.target;
    this.pointers.set(event.pointerId, event.clientX);
    if (this.pointers.size === 2) {
      const [a, b] = this.pointers.values();
      this.pinch = { distance: Math.max(20, Math.abs(a - b)), middle: t.indexAt((a + b) / 2), span: t.span() };
      this.dragFrom = null;
      this.hover.set(null);
      return;
    }
    if (event.pointerType === 'mouse' && event.button === 0 && t.enabled()) {
      this.dragFrom = event.clientX;
      (event.currentTarget as Element).setPointerCapture?.(event.pointerId);
    }
    this.point(event);
  }

  move(event: PointerEvent): void {
    const t = this.target;
    if (this.pointers.has(event.pointerId)) this.pointers.set(event.pointerId, event.clientX);
    if (this.pinch && this.pointers.size === 2) {
      const [a, b] = this.pointers.values();
      t.pick(zoomSpan(this.pinch.span, t.bounds(), this.pinch.distance / Math.max(20, Math.abs(a - b)), this.pinch.middle));
      return;
    }
    this.point(event);
    if (this.dragFrom === null) return;
    const [a, b] = [this.dragFrom, event.clientX].map((x) => t.x(t.indexAt(x))).sort((l, r) => l - r);
    this.selection.set(b - a >= DRAG_PIXELS ? { x: a, width: b - a } : null);
  }

  up(event: PointerEvent): void {
    const t = this.target;
    if (this.dragFrom !== null && this.selection()) t.pick({ from: t.indexAt(this.dragFrom), to: t.indexAt(event.clientX) });
    this.release(event);
  }

  release(event: PointerEvent): void {
    this.pointers.delete(event.pointerId);
    if (this.pointers.size < 2) this.pinch = null;
    this.dragFrom = null;
    this.selection.set(null);
  }

  leave(event: PointerEvent): void {
    if (this.dragFrom !== null) return;
    this.release(event);
    this.hover.set(null);
  }

  private point(event: PointerEvent): void {
    this.hover.set(Math.round(this.target.indexAt(event.clientX)));
    const area = event.currentTarget as Element;
    this.height.set((event.clientY - area.getBoundingClientRect().top) / zoomOf(area));
  }

  /** Nur mit gedrückter Strg-Taste (oder ⌘); sonst scrollt das Mausrad weiter die Seite. */
  wheel(event: WheelEvent): void {
    const t = this.target;
    if (!(event.ctrlKey || event.metaKey) || !t.enabled()) return;
    event.preventDefault();
    t.pick(zoomSpan(t.span(), t.bounds(), event.deltaY > 0 ? 1.25 : 0.8, t.indexAt(event.clientX)));
  }

  key(event: KeyboardEvent): void {
    const t = this.target;
    const { from, to } = t.span();
    const width = to - from;
    const step = Math.max(1, Math.round(width / 100));
    const direction = { ArrowLeft: -1, ArrowRight: 1 }[event.key];
    if (direction && event.shiftKey) t.pick(moveSpan(t.span(), t.bounds(), direction * width * 0.2));
    else if (direction) this.hover.update((h) => Math.min(to, Math.max(from, (h ?? to) + direction * step)));
    else if (event.key === '+' || event.key === '-') t.pick(zoomSpan(t.span(), t.bounds(), event.key === '+' ? 0.7 : 1.4, this.hover() ?? to));
    else if (event.key === '0') t.reset();
    else if (event.key === 'Escape') this.hover.set(null);
    else return;
    this.height.set(null);
    event.preventDefault();
  }
}
