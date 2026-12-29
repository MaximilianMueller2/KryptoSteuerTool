import { Component, computed, input } from '@angular/core';
import { RiskLevel } from '../../../core/api/risk-api';
import { Dial } from '../../../core/charts/dial/dial';
import { LEVELS, dialPosition, levelOf, percent } from '../risk-readings';

const COLORS: Record<string, string> = { calm: 'var(--ks-ok)', usual: 'var(--mat-sys-outline-variant)', raised: 'var(--ks-mid)', high: 'var(--ks-low)' };

/** Tacho für die Chance eines Absturzes: vier Stufen, an den Grenzen steht, welcher Chance sie entsprechen. */
@Component({ selector: 'ks-risk-dial', imports: [Dial], templateUrl: './risk-dial.html', styleUrl: './risk-dial.scss' })
export class RiskDial {
  readonly chance = input.required<number>();
  /** Übliche Chance; sie bestimmt die Stufen. */
  readonly usual = input.required<number>();
  readonly level = input.required<RiskLevel>();

  protected readonly zones = LEVELS.map((l, i) => ({ color: COLORS[l.css], to: (i + 1) / LEVELS.length }));
  protected readonly ticks = computed(() => LEVELS.slice(1).map((l, i) => ({ at: (i + 1) / LEVELS.length, text: percent(l.from * this.usual()) })));
  protected readonly position = computed(() => dialPosition(this.chance(), this.usual()));
  protected readonly word = computed(() => levelOf(this.level()));
  protected readonly value = computed(() => percent(this.chance()));
}
