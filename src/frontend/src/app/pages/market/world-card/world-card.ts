import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { MarketWorld } from '../../../core/api/market-api';
import { Sparkline } from '../../../core/charts/sparkline/sparkline';
import { TONES, verdict } from '../market-readings';
import { ToneScale } from '../tone-scale/tone-scale';
import { headline, signedPercent, worldDef } from '../worlds';

/** Ein Markt auf einen Blick: Lage in einem Wort, Verlauf des letzten Jahres und die wichtigsten Veränderungen. Führt zu seiner Seite. */
@Component({
  selector: 'ks-world-card',
  imports: [MatIconModule, RouterLink, Sparkline, ToneScale],
  templateUrl: './world-card.html',
  styleUrl: './world-card.scss',
})
export class WorldCard {
  readonly world = input.required<MarketWorld>();

  protected readonly def = computed(() => worldDef(this.world().id));
  protected readonly headline = computed(() => headline(this.world()));
  protected readonly verdict = computed(() => {
    const score = this.world().score;
    if (score === null) return null;
    const v = verdict(score);
    return { ...v, icon: TONES[v.tone].icon, position: score };
  });
  protected readonly changes = computed(() => {
    const a = this.world().index;
    return a ? [{ name: '30 Tage', value: signedPercent(a.month), up: (a.month ?? 0) >= 0 }, { name: '1 Jahr', value: signedPercent(a.year), up: (a.year ?? 0) >= 0 }].filter((c) => c.value) : [];
  });
}
