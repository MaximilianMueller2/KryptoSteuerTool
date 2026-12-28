import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MarketWorld, WorldId } from '../../../core/api/market-api';
import { verdict } from '../market-readings';
import { WORLDS } from '../worlds';

/** Schalter zwischen Bitcoin, OG-Coins und Altcoins über der Marktlage. Der Punkt zeigt ihre Lage. */
@Component({
  selector: 'ks-world-switch',
  imports: [RouterLink],
  templateUrl: './world-switch.html',
  styleUrl: './world-switch.scss',
})
export class WorldSwitch {
  readonly current = input.required<WorldId>();
  readonly worlds = input.required<MarketWorld[]>();

  protected readonly links = computed(() => WORLDS.filter((d) => d.path.startsWith('/markt/krypto/')).map((d) => {
    const score = this.worlds().find((w) => w.id === d.id)?.score ?? null;
    return { ...d, active: d.id === this.current(), verdict: score === null ? null : verdict(score) };
  }));
}
