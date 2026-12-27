import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { MarketWorld, WorldId } from '../../../core/api/market-api';
import { verdict } from '../market-readings';
import { WORLDS } from '../worlds';

/** Leiste über der Seite eines Markts: zurück zur Übersicht oder direkt zu einem anderen Markt. Der Punkt zeigt dessen Lage. */
@Component({
  selector: 'ks-world-switch',
  imports: [MatIconModule, RouterLink],
  templateUrl: './world-switch.html',
  styleUrl: './world-switch.scss',
})
export class WorldSwitch {
  readonly current = input.required<WorldId>();
  readonly worlds = input.required<MarketWorld[]>();

  protected readonly links = computed(() => WORLDS.map((d) => {
    const score = this.worlds().find((w) => w.id === d.id)?.score ?? null;
    return { ...d, active: d.id === this.current(), verdict: score === null ? null : verdict(score) };
  }));
}
