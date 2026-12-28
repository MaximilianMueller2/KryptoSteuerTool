import { Component, computed, input } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { Share } from '../../../core/api/market-api';

/** Anteile als waagerechte Balken in einer Farbe, der größte füllt die Breite. */
@Component({ selector: 'ks-share-bars', imports: [DecimalPipe], templateUrl: './share-bars.html', styleUrl: './share-bars.scss' })
export class ShareBars {
  readonly shares = input.required<Share[]>();
  /** Vergleichswerte mit denselben Namen; erscheinen als Strich auf der Bahn. */
  readonly compare = input<Share[] | null>(null);
  /** Mehr Zeilen werden zu „Übrige“ zusammengefasst. */
  readonly limit = input(10);

  protected readonly rows = computed(() => {
    const all = this.shares();
    const rest = all.slice(this.limit()).reduce((sum, s) => sum + s.weight, 0);
    const rows = [...all.slice(0, this.limit()), ...(rest >= 0.1 ? [{ name: 'Übrige', weight: rest }] : [])];
    const others = this.compare();
    const mark = (name: string) => (others && name !== 'Übrige' ? others.find((o) => o.name === name)?.weight ?? 0 : null);
    const max = Math.max(...rows.flatMap((r) => [r.weight, mark(r.name) ?? 0]));
    return rows.map((r) => { const other = mark(r.name); return { ...r, width: (r.weight / max) * 100, other, at: other === null ? null : (other / max) * 100 }; });
  });
}
