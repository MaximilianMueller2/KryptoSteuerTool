import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { AssetOutlookView, HorizonState } from '../../../core/api/outlook-api';
import { formatNumber } from '../../../core/charts/scales';
import { chance } from '../../market/forecast-readings';
import { mainHorizon, spanName } from '../outlook-readings';

const STATES: Record<HorizonState, { name: string; icon: string }> = { Shown: { name: 'wird gezeigt', icon: 'check_circle' }, Unsure: { name: 'nicht verlässlich genug', icon: 'visibility_off' }, Thin: { name: 'zu wenig Geschichte', icon: 'hourglass_empty' } };
const percent = (v: number) => `${formatNumber(v * 100)}\u00a0%`;

/** Rückrechnung je Zeitraum: Wie oft lag der Kurs im weiten Bereich, und wie weit lag die Mitte daneben? */
@Component({ selector: 'ks-outlook-record', imports: [MatIconModule], templateUrl: './outlook-record.html', styleUrl: './outlook-record.scss' })
export class OutlookRecord {
  readonly view = input.required<AssetOutlookView>();
  readonly kind = input.required<'stocks' | 'commodities'>();

  protected readonly rows = computed(() => this.view().outlook.horizons.map(({ months, state, record: r }) => ({
    name: spanName(months, false), state, ...{ mark: STATES[state] }, share: (r?.inside ?? 0) * 100, inside: r ? chance(r.inside) : '–', all: r ? chance(r.insideAll) : '–', miss: r ? percent(r.miss) : '–', plain: r ? percent(r.plainMiss) : '–', periods: r?.periods ?? 0,
  })));
  protected readonly main = computed(() => {
    const h = mainHorizon(this.view());
    if (!h?.record) return null;
    const { inside, from, miss, plainMiss, periods } = h.record;
    const better = plainMiss - miss;
    return {
      title: `In ${formatNumber(inside * 10)} von 10 Fällen richtig`,
      about: `Seit ${from} hätte die App jeden Monat eine Prognose für ${spanName(h.months, false)} gestellt. In ${chance(inside)} der Fälle lag der Kurs dann im weiten Bereich; 80 % wären genau richtig.`,
      miss: `Die Mitte lag in der Hälfte der Fälle höchstens ${percent(miss)} daneben. ${better > 0.005 ? `Einfach den bisherigen Anstieg fortzuschreiben, lag ${percent(plainMiss)} daneben.` : better < -0.005 ? `Einfach den bisherigen Anstieg fortzuschreiben, traf hier mit ${percent(plainMiss)} sogar besser.` : 'Einfach den bisherigen Anstieg fortzuschreiben, traf gleich gut.'}`,
      cases: `Wirklich unabhängig sind davon nur ${periods} Zeiträume, denn benachbarte Monate überschneiden sich.`,
    };
  });
  protected readonly group = computed(() => (this.kind() === 'stocks' ? 'alle Aktienmärkte' : this.view().monthly ? 'alle Metalle und Ernten' : 'alle Rohstoffe mit Tageskursen'));
}
