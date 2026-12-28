import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { WarningCombo } from '../../../core/api/risk-api';
import { comboText } from '../warning-readings';

const states = (c: WarningCombo) => {
  if (c.active) return { word: 'trifft zu', css: 'on', icon: 'warning', order: 0 };
  if (c.active === null) return { word: 'keine Daten', css: 'off', icon: 'help', order: 3 };
  return c.sides.some((s) => s.active) ? { word: 'zum Teil', css: 'near', icon: 'join_left', order: 1 } : { word: 'ruhig', css: 'off', icon: 'check_circle', order: 2 };
};

/** Zeichen, die gemeinsam gefährlicher sein sollen: was gerade zusammentrifft und was früher daraus wurde. */
@Component({ selector: 'ks-risk-combos', imports: [MatIconModule], templateUrl: './risk-combos.html', styleUrl: './risk-combos.scss' })
export class RiskCombos {
  readonly combos = input.required<WarningCombo[]>();

  protected readonly rows = computed(() => this.combos().map((c) => ({ ...c, state: states(c), past: comboText(c) })).sort((a, b) => a.state.order - b.state.order));
  protected readonly on = computed(() => this.combos().filter((c) => c.active).length);
}
