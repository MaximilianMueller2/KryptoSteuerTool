import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { ForecastView, OutlookDip } from '../../../core/api/forecast-api';
import { formatNumber } from '../../../core/charts/scales';
import { chance, horizonName, move, phases, roughUsd, zoneName } from '../forecast-readings';

const MARKS = {
  realized: { name: 'Realized Price', about: 'Kurs, zu dem alle Bitcoin im Schnitt zuletzt bewegt wurden, ungefähr der Einstand aller Besitzer.' },
  '200-week': { name: '200-Week MA', about: 'Durchschnittskurs der letzten 200 Wochen, also fast eines ganzen Zyklus.' },
} as const;
const ROLES = [{ tone: 'likely', name: 'am ehesten erreichbar' }, { tone: 'middle', name: 'sehr günstig' }, { tone: 'best', name: 'Best Case' }];

/** Nur Kurse, die gemessen an der Geschichte wirklich günstig waren: was daraus wurde und wie wahrscheinlich sie wiederkommen. */
@Component({ selector: 'ks-buy-zones', imports: [MatIconModule], templateUrl: './buy-zones.html', styleUrl: './buy-zones.scss' })
export class BuyZones {
  readonly view = input.required<ForecastView>();

  protected readonly coin = computed(() => this.view().coin.name);
  protected readonly buy = computed(() => this.view().buy!);
  private readonly price = computed(() => this.view().outlook.price);
  protected readonly now = computed(() => roughUsd(this.price()));
  /** Das nächste erwartete Hoch gibt es nur mit Vierjahreszyklus, also nur für Bitcoin. */
  protected readonly high = computed(() => this.view().outlook.cycle?.next.find((s) => s.isTop) ?? null);

  protected readonly zones = computed(() => this.buy().zones.map((z, i) => ({
    ...ROLES[i], price: zoneName(z.from, z.to), today: i === this.buy().zone, rarity: `${formatNumber(z.rarity * 100)}\u00a0%`,
    reached: i <= this.buy().zone ? null : { year: chance(z.reached[1]), quarter: chance(z.reached[0]), width: z.reached[1] * 100 },
    past: z.days ? { up: z.upShare === 1 ? 'immer gestiegen' : `${chance(z.upShare)} gestiegen`, gain: move(1 + z.gain, 1), drop: move(1 + z.drop, 1), phases: phases(z.phases) } : null,
    toHigh: this.high() ? move(this.high()!.p50, z.to) : null,
  })));
  protected readonly today = computed(() => {
    const zone = this.buy().zone;
    return zone < 0 ? { title: 'Gerade keine Kaufzone', detail: `Die erste beginnt ${move(this.buy().zones[0].to, this.price()).slice(1)} tiefer.` } : { title: `In Zone ${zone + 1} von ${this.buy().zones.length}`, detail: `${ROLES[zone].name[0].toUpperCase()}${ROLES[zone].name.slice(1)}.` };
  });
  protected readonly highText = computed(() => (this.high() ? `${roughUsd(this.high()!.p50)} um ${this.high()!.middle.slice(0, 4)}` : ''));
  protected readonly usual = computed(() => ({ up: chance(this.buy().usualUp), gain: move(1 + this.buy().usualGain, 1) }));
  protected readonly check = computed(() => {
    const c = this.buy().check;
    return c ? { up: c.upShare === 1 ? 'immer' : `in ${chance(c.upShare)} der Fälle`, gain: move(1 + c.gain, 1), phases: phases(c.phases) } : null;
  });
  protected readonly mark = computed(() => ({ ...MARKS[this.buy().mark], price: roughUsd(this.buy().markPrice) }));
  protected readonly since = computed(() => this.buy().since.slice(0, 4));
  protected readonly waiting = computed(() => this.buy().waiting.map((w) => ({ span: horizonName(w.years * 365), better: chance(w.better), median: move(1 + w.median, 1) })));
  /** Nur warten brachte über alle geprüften Zeiträume meist weniger als stetig kaufen. */
  protected readonly waitingLost = computed(() => this.buy().waiting.length > 0 && this.buy().waiting.every((w) => w.median < 0));

  protected readonly lows = computed(() => this.view().outlook.dips.map((d) => ({
    name: horizonName(d.days, false), cells: [d.half, d.quarter, d.tenth].map((p) => ({ price: roughUsd(p), move: move(p, this.price()) })),
  })));
  /** Über alle Zeiträume gemittelt, so oft wurden die drei Kurse früher erreicht. */
  protected readonly hits = computed(() => {
    const rows = this.view().outlook.dips.filter((d) => d.checks > 0);
    const mean = (pick: (d: OutlookDip) => number) => chance(rows.reduce((sum, d) => sum + pick(d), 0) / rows.length);
    return rows.length ? [mean((d) => d.hitHalf), mean((d) => d.hitQuarter), mean((d) => d.hitTenth)] : null;
  });
}
