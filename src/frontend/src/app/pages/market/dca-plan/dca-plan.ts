import { Component, computed, input } from '@angular/core';
import { DcaView, OutlookDip } from '../../../core/api/forecast-api';
import { formatNumber } from '../../../core/charts/scales';
import { chance, horizonName, move, rateName, roughUsd, zoneName } from '../forecast-readings';

const MARKS = {
  'two-year': { name: '2-Year MA', about: 'Durchschnittskurs der letzten zwei Jahre.' },
  '200-week': { name: '200-Week MA', about: 'Durchschnittskurs der letzten 200 Wochen, also fast eines ganzen Zyklus.' },
  realized: { name: 'Realized Price', about: 'Kurs, zu dem alle Bitcoin im Schnitt zuletzt bewegt wurden, ungefähr der Einstand aller Besitzer.' },
} as const;

/** Bei welchen Kursen regelmäßige Käufe früher mehr brachten, und wie tief der Kurs in den nächsten Monaten fallen könnte. */
@Component({ selector: 'ks-dca-plan', templateUrl: './dca-plan.html', styleUrl: './dca-plan.scss' })
export class DcaPlan {
  readonly plan = input.required<DcaView>();
  readonly dips = input.required<OutlookDip[]>();
  readonly price = input.required<number>();

  protected readonly zones = computed(() => this.plan().stages.map((s, i) => ({
    name: zoneName(s.from, s.to), rate: rateName(s.factor), today: i === this.plan().stage, strength: s.factor * 40,
    past: s.days ? { up: s.upShare === 1 ? 'bisher immer' : chance(s.upShare), width: s.upShare * 100, phases: s.phases === 1 ? '1 Phase' : `${s.phases} Phasen` } : null,
  })));
  protected readonly today = computed(() => this.zones()[this.plan().stage]);
  protected readonly now = computed(() => roughUsd(this.price()));
  protected readonly usual = computed(() => chance(this.plan().usualUp));
  protected readonly marks = computed(() => this.plan().marks.map((m) => ({ ...MARKS[m.id], price: roughUsd(m.price) })));

  protected readonly lows = computed(() => this.dips().map((d) => ({
    name: horizonName(d.days, false), cells: [d.half, d.quarter, d.tenth].map((p) => ({ price: roughUsd(p), move: move(p, this.price()) })),
  })));
  /** Über alle Zeiträume gemittelt, so oft wurden die drei Kurse früher erreicht. */
  protected readonly hits = computed(() => {
    const rows = this.dips().filter((d) => d.checks > 0);
    const mean = (pick: (d: OutlookDip) => number) => chance(rows.reduce((sum, d) => sum + pick(d), 0) / rows.length);
    return rows.length ? [mean((d) => d.hitHalf), mean((d) => d.hitQuarter), mean((d) => d.hitTenth)] : null;
  });
  protected readonly records = computed(() => this.plan().records.filter((r) => r.windows > 0).map((r) => ({
    span: horizonName(r.years * 365, false), cheaper: chance(r.cheaper), median: `${formatNumber(Math.abs(r.median) * 100)}\u00a0% ${r.median > 0 ? 'teurer' : 'billiger'}`,
  })));
  protected readonly since = computed(() => this.plan().since.slice(0, 4));
}
