import { Component, computed, input } from '@angular/core';
import { euros } from '../budget/budget-view';

export interface SplitPart { id: string; label: string; note?: string; color: string; value: number }

/** Ein Betrag, in Teile zerlegt: ein Balken und darunter jede Zeile mit Namen und Euro. */
@Component({ selector: 'ks-split-bar', templateUrl: './split-bar.html', styleUrl: './split-bar.scss' })
export class SplitBar {
  readonly parts = input.required<SplitPart[]>();
  protected readonly euros = euros;
  protected readonly label = computed(() => this.parts().map((p) => `${p.label} ${euros(p.value)}`).join(', '));
}
