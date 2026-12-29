import { Component, computed, input, linkedSignal, signal } from '@angular/core';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { WealthClass, WealthView } from '../../../core/api/wealth-api';
import { formatEur, formatPercent } from '../../../core/charts/scales';
import { WEALTH_CLASSES } from '../wealth-classes';
import { Holding, assignSlots, holdingsOf, split } from './slices';

const REST = 'übrige';
/** Maße im Koordinatensystem der Zeichnung; außen bleibt Platz für die Beschriftung. */
const CENTER = { x: 180, y: 144 };
const RADIUS = 88;
const LABEL_RADIUS = 116;
/** Oben und unten braucht die zweizeilige Beschriftung mehr Abstand als an den Seiten. */
const LABEL_LIFT = 10;
const GAP = (2 / (2 * Math.PI * RADIUS)) * 100;
/** Kleinere Teile sind nur in der Liste beschriftet. */
const LABEL_FROM = 3;

interface Row extends Holding { color: string; shareText: string }
interface Label { key: string; x: number; y: number; anchor: string; name: string; share: string }

/** Kreisdiagramm: welchen Anteil jeder Coin, jede Aktie und jeder Fonds hat. */
@Component({
  selector: 'ks-wealth-pie',
  imports: [MatButtonToggleModule, MatIconModule],
  templateUrl: './wealth-pie.html',
  styleUrl: './wealth-pie.scss',
})
export class WealthPie {
  readonly view = input.required<WealthView>();

  protected readonly eur = formatEur;
  protected readonly restKey = REST;
  protected readonly center = CENTER;
  protected readonly radius = RADIUS;
  protected readonly chosen = signal<WealthClass | 'all'>('all');
  private readonly hovered = signal<string | null>(null);
  private readonly pinned = signal<string | null>(null);

  protected readonly choices = computed(() => WEALTH_CLASSES.filter((c) => holdingsOf(this.view(), c.id).length > 0 && c.id !== 'Debt'));
  /** Gibt es den gewählten Bereich nicht mehr, gilt wieder alles. */
  protected readonly picked = computed(() => (this.choices().some((c) => c.id === this.chosen()) ? this.chosen() : 'all'));
  private readonly parts = computed(() => split(holdingsOf(this.view(), this.picked())));
  private readonly slots = linkedSignal<string[], Map<string, number>>({
    source: () => this.parts().main.map((h) => h.key),
    computation: (keys, previous) => assignSlots(keys, previous?.value ?? new Map()),
  });

  protected readonly main = computed(() => this.parts().main.map((h) => row(h, `var(--p${this.slots().get(h.key)! + 1})`)));
  protected readonly rest = computed(() => this.parts().rest.map((h) => row(h, 'var(--rest)')));
  /** Alle Teile des Kreises; mehrere kleine stehen als „Übrige“ am Ende. */
  private readonly pieces = computed(() => {
    const rest = this.rest();
    if (rest.length < 2) return [...this.main(), ...rest];
    const sum = (pick: (h: Holding) => number) => rest.reduce((s, h) => s + pick(h), 0);
    return [...this.main(), row({ key: REST, name: `Übrige (${rest.length})`, short: 'Übrige', value: sum((h) => h.value), share: sum((h) => h.share) }, 'var(--rest)')];
  });
  protected readonly restRow = computed(() => this.pieces().find((r) => r.key === REST) ?? null);
  /** Einzeln sichtbare Zeilen, also ohne den eingeklappten Rest. */
  protected readonly listed = computed(() => this.pieces().filter((r) => r.key !== REST));

  protected readonly arcs = computed(() => {
    const pieces = this.pieces();
    let from = 0;
    return pieces.map((r) => {
      const arc = { ...r, from, length: pieces.length === 1 ? 100 : Math.max(0.3, r.share - GAP) };
      from += r.share;
      return arc;
    });
  });
  protected readonly labels = computed(() => labelsOf(this.arcs()));

  protected readonly active = computed(() => {
    const key = this.hovered() ?? this.pinned();
    return this.pieces().find((r) => r.key === key) ?? null;
  });
  protected readonly total = computed(() => this.pieces().reduce((s, r) => s + r.value, 0));
  protected readonly count = computed(() => this.main().length + this.rest().length);
  protected readonly debt = computed(() => this.picked() === 'all' && this.view().groups.some((g) => g.class === 'Debt'));
  protected readonly without = computed(() => this.view().groups.filter((g) => g.class !== 'Debt' && (this.picked() === 'all' || g.class === this.picked())).flatMap((g) => g.withoutValue));

  protected hover(key: string | null): void {
    this.hovered.set(key);
  }

  /** Antippen hält einen Teil fest, weil es auf dem Handy kein Überfahren gibt. */
  protected pin(key: string): void {
    this.hovered.set(null);
    this.pinned.update((k) => (k === key ? null : key));
  }
}

function row(h: Holding, color: string): Row {
  return { ...h, color, shareText: h.share < 0.1 ? '< 0,1 %' : formatPercent(h.share, h.share < 9.95 ? 1 : 0) };
}

/** Beschriftung außen am Ring, große Teile zuerst; was eine andere überdecken würde, steht nur in der Liste. */
function labelsOf(arcs: (Row & { from: number })[]): Label[] {
  const placed: { left: number; right: number; y: number }[] = [];
  const labels: Label[] = [];
  for (const a of [...arcs].sort((x, y) => y.share - x.share).filter((x) => x.share >= LABEL_FROM)) {
    const angle = ((a.from + a.share / 2) / 100) * 2 * Math.PI;
    const [x, y] = [CENTER.x + LABEL_RADIUS * Math.sin(angle), CENTER.y - (LABEL_RADIUS + LABEL_LIFT) * Math.cos(angle)];
    const side = Math.sin(angle);
    const anchor = side > 0.3 ? 'start' : side < -0.3 ? 'end' : 'middle';
    const width = Math.max(a.short.length, a.shareText.length) * 7;
    const left = anchor === 'start' ? x : anchor === 'end' ? x - width : x - width / 2;
    const box = { left, right: left + width, y };
    if (placed.some((p) => box.left < p.right + 4 && p.left < box.right + 4 && Math.abs(p.y - y) < 28)) continue;
    placed.push(box);
    labels.push({ key: a.key, x, y, anchor, name: a.short, share: a.shareText });
  }
  return labels;
}
