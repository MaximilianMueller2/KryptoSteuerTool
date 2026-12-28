import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { OutlookBoard } from '../../../core/api/outlook-api';
import { change } from '../outlook-readings';

/** Spannen aller Werte für ein Jahr auf derselben Skala: Wo ist die Unsicherheit klein, wo groß? */
@Component({ selector: 'ks-outlook-compare', imports: [RouterLink], templateUrl: './outlook-compare.html', styleUrl: './outlook-compare.scss' })
export class OutlookCompare {
  readonly board = input.required<OutlookBoard>();
  readonly current = input.required<string>();
  readonly kind = input.required<'stocks' | 'commodities'>();

  private readonly known = computed(() => this.board().assets.flatMap((a) => (a.year ? [{ ...a, year: a.year }] : [])).sort((a, b) => a.year.high - a.year.low - (b.year.high - b.year.low)));
  protected readonly rows = computed(() => {
    const [low, high] = [Math.min(0, ...this.known().map((a) => a.year.low)), Math.max(0, ...this.known().map((a) => a.year.high))].map((v) => Math.log(1 + v));
    const at = (v: number) => ((Math.log(1 + v) - low) / (high - low || 1)) * 100;
    return this.known().map(({ id, name, year: y }) => ({ id, name, left: at(y.low), width: at(y.high) - at(y.low), mid: at(y.mid), now: at(0), text: `${change(y.low)} bis ${change(y.high)}` }));
  });
  protected readonly without = computed(() => this.board().assets.filter((a) => !a.year).map((a) => a.name).join(', '));
}
