import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { formatNumber } from '../../../core/charts/scales';
import { chance, horizonName, move, phases } from '../forecast-readings';
import { BuyModel } from './buy-model';

const MARKS = {
  realized: { name: 'Realized Price', about: 'Kurs, zu dem alle Bitcoin im Schnitt zuletzt bewegt wurden, ungefähr der Einstand aller Besitzer.' },
  '200-week': { name: '200-Week MA', about: 'Durchschnittskurs der letzten 200 Wochen, also von fast vier Jahren.' },
} as const;
const ROLES = [{ tone: 'likely', name: 'am ehesten erreichbar' }, { tone: 'middle', name: 'sehr günstig' }, { tone: 'best', name: 'im besten Fall' }];

/** Nur Kurse, die gemessen an der Geschichte wirklich günstig waren: was daraus wurde und wie wahrscheinlich sie wiederkommen. */
@Component({ selector: 'ks-buy-zones', imports: [MatIconModule], templateUrl: './buy-zones.html', styleUrl: './buy-zones.scss' })
export class BuyZones {
  readonly model = input.required<BuyModel>();

  protected readonly name = computed(() => this.model().name);
  protected readonly buy = computed(() => this.model().buy);
  private readonly price = computed(() => this.model().price);
  protected readonly amounts = computed(() => this.model().amounts);
  protected readonly high = computed(() => this.model().high);

  protected readonly zones = computed(() => this.buy().zones.map((z, i) => ({
    ...ROLES[i], price: this.amounts().zone(z.from, z.to), today: i === this.buy().zone, rarity: `${formatNumber(z.rarity * 100)}\u00a0%`,
    reached: i <= this.buy().zone || z.reached.length < 2 ? null : { year: chance(z.reached[1]), quarter: chance(z.reached[0]), width: z.reached[1] * 100 },
    past: z.days ? { up: z.upShare === 1 ? 'immer gestiegen' : `${chance(z.upShare)} gestiegen`, gain: move(1 + z.gain, 1), drop: move(1 + z.drop, 1), phases: phases(z.phases) } : null,
    toHigh: this.high() ? move(this.high()!.p50, z.to) : null,
  })));
  protected readonly today = computed(() => {
    const zone = this.buy().zone;
    return zone < 0 ? { title: 'Gerade in keiner günstigen Zone', detail: `Die erste beginnt ${move(this.buy().zones[0].to, this.price()).slice(1)} tiefer.` } : { title: `In Zone ${zone + 1} von ${this.buy().zones.length}`, detail: `${ROLES[zone].name[0].toUpperCase()}${ROLES[zone].name.slice(1)}.` };
  });
  protected readonly highText = computed(() => (this.high() ? `${this.amounts().price(this.high()!.p50)} um ${this.high()!.middle.slice(0, 4)}` : ''));
  protected readonly usual = computed(() => ({ up: chance(this.buy().usualUp), gain: move(1 + this.buy().usualGain, 1) }));
  protected readonly check = computed(() => {
    const c = this.buy().check;
    return c ? { up: c.upShare === 1 ? 'immer' : `in ${chance(c.upShare)} der Fälle`, gain: move(1 + c.gain, 1), phases: phases(c.phases) } : null;
  });
  protected readonly mark = computed(() => ({ ...MARKS[this.buy().mark], price: this.amounts().price(this.buy().markPrice) }));
  protected readonly since = computed(() => this.buy().since.slice(0, 4));
  protected readonly waiting = computed(() => this.buy().waiting.map((w) => ({ span: horizonName(w.years * 365), better: chance(w.better), median: move(1 + w.median, 1) })));
  /** Nur warten brachte über alle geprüften Zeiträume meist weniger als stetig kaufen. */
  protected readonly waitingLost = computed(() => this.buy().waiting.length > 0 && this.buy().waiting.every((w) => w.median < 0));

  protected readonly lows = computed(() => this.model().lows.map((l) => ({
    name: horizonName(l.days, false), cells: l.prices.map((p) => ({ price: this.amounts().now ? this.amounts().price(p) : '', move: move(p, this.price()) })),
  })));
  protected readonly hits = computed(() => this.model().hits?.map(chance) ?? null);
}
