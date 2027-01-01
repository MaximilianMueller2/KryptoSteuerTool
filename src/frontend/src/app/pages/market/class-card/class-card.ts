import { Component, computed, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { AssetChange, MarketAsset, MarketWorld } from '../../../core/api/market-api';
import { ChartStyle } from '../../../core/charts/chart-style/chart-style';
import { Sparkline } from '../../../core/charts/sparkline/sparkline';
import { NavClass, linkOf } from '../../../core/navigation/areas';
import { classScore } from '../../../core/navigation/tone';
import { TONES, verdict } from '../market-readings';
import { ToneScale } from '../tone-scale/tone-scale';
import { DETAIL_VIEW, signedPercent, worldDef } from '../worlds';

const change = (v: number | null) => ({ value: signedPercent(v) ?? '–', css: v === null ? '' : v >= 0 ? 'up' : 'down' });

/** Wie im Vergleich darunter in Euro, damit dieselbe Zahl nicht zweimal verschieden dasteht. */
const inEuro = (a: MarketAsset): AssetChange => a.euro ?? a;

/** Eine Anlageklasse auf einen Blick: Lage, Verlauf ihres wichtigsten Werts, die nächsten zwei und ihre Seiten als Knöpfe. */
@Component({
  selector: 'ks-class-card',
  imports: [ChartStyle, MatButtonModule, MatIconModule, RouterLink, Sparkline, ToneScale],
  templateUrl: './class-card.html',
  styleUrl: './class-card.scss',
})
export class ClassCard {
  readonly kind = input.required<NavClass>();
  readonly worlds = input.required<MarketWorld[]>();

  /** Die Daten sind noch unterwegs; „fehlen“ hieße, es kommt nichts mehr. */
  readonly loading = input(false);

  /** Jede Karte merkt sich selbst, ob sie Linie oder Kerzen zeigt. */
  protected readonly card = computed(() => `class-${this.kind().id}`);
  private readonly own = computed(() => this.kind().worlds.flatMap((id) => this.worlds().find((w) => w.id === id) ?? []));
  protected readonly verdict = computed(() => {
    const score = classScore(this.worlds(), this.kind());
    return score === null ? null : { ...verdict(score), icon: TONES[verdict(score).tone].icon, position: score };
  });
  protected readonly lead = computed(() => {
    const a = this.own()[0]?.index;
    return a ? { name: a.name, spark: a.spark, changes: [{ name: '30 Tage', ...change(inEuro(a).month) }, { name: '1 Jahr', ...change(inEuro(a).year) }] } : null;
  });
  /** Bei Krypto die anderen Märkte, sonst der stärkste und der schwächste Wert der letzten 30 Tage. */
  protected readonly rows = computed(() => {
    const [first, ...rest] = this.own();
    if (rest.length) return rest.filter((w) => w.index).map((w) => ({ id: w.id as string, label: '', name: worldDef(w.id).title, link: worldDef(w.id).path, query: null, ...change(inEuro(w.index!).month) }));
    const sorted = (first?.assets ?? []).filter((a) => a.month !== null && !a.monthly).sort((a, b) => b.month! - a.month!);
    if (sorted.length < 2) return [];
    const row = (label: string, a: MarketAsset) => ({ id: a.id, label, name: a.name, link: worldDef(first.id).path, query: { wert: a.id, ansicht: DETAIL_VIEW }, ...change(a.month) });
    return [row('Vorn', sorted[0]), row('Hinten', sorted.at(-1)!)];
  });
  protected readonly currency = computed(() => (this.own()[0]?.index?.euro ? 'Euro' : 'US-Dollar'));
  protected readonly pages = computed(() => this.kind().tabs.map((t) => ({ id: t.id, label: t.label, icon: t.icon, link: linkOf(t) })));
}
