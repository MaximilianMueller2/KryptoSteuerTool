import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { CrashResult } from '../../../core/api/risk-api';
import { crisisName, moveText, spanText, worstCase } from '../warning-readings';

/** Beispielbetrag, damit ein Verlust greifbar wird. */
const EXAMPLE = 10_000;

/** Stresstest: ein unbekannter Schock, in dem jede Anlage ihre schlimmste Zeit erlebt, und was die einzelnen Abstürze mit Anlagen machten. */
@Component({ selector: 'ks-risk-stress', imports: [MatIconModule], templateUrl: './risk-stress.html', styleUrl: './risk-stress.scss' })
export class RiskStress {
  readonly app = input.required<CrashResult>();

  protected readonly worst = computed(() => {
    const w = worstCase(this.app());
    if (!w) return null;
    const left = (Math.round((EXAMPLE * (1 + w.shares)) / 100) * 100).toLocaleString('de-DE');
    return {
      tiles: [{ id: 'shares', name: 'US-Aktien', icon: 'show_chart', value: w.shares }, { id: 'bonds', name: 'US-Staatsanleihen', icon: 'account_balance', value: w.bonds }, { id: 'gold', name: 'Gold', icon: 'savings', value: w.gold }, { id: 'oil', name: 'Öl', icon: 'oil_barrel', value: w.oil }]
        .map((t) => ({ ...t, text: moveText(t.value), loss: (t.value ?? 0) < -0.005 })),
      example: `Aus ${EXAMPLE.toLocaleString('de-DE')} $ in US-Aktien würden etwa ${left} $. Bis zum Tief dauerte es im längsten Fall ${spanText(w.fall)}, danach bis zum alten Stand noch einmal ${spanText(w.recovery)}.`,
    };
  });
  protected readonly cases = computed(() => this.app().stress.filter((s) => s.peak !== null).reverse().map((s) => ({
    name: crisisName(s.peak!), moves: [s.shares, s.bonds, s.gold, s.oil].map((v, i) => ({ id: i, text: moveText(v), loss: (v ?? 0) < -0.005, none: v === null })), fall: spanText(s.fall), recovery: spanText(s.recovery),
  })));
}
