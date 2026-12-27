import { Component, computed, input } from '@angular/core';
import { DecimalPipe } from '@angular/common';

/** Betrag gegen eine Freigrenze als Balken: bis zur Grenze grün, darüber rot. Verluste zählen als leerer Balken. */
@Component({ selector: 'ks-limit-meter', imports: [DecimalPipe], templateUrl: './limit-meter.html', styleUrl: './limit-meter.scss' })
export class LimitMeter {
  readonly value = input.required<number>();
  readonly limit = input.required<number>();

  /** Ob die Freigrenze gilt; das entscheidet die Steuerberechnung, nicht das Schaubild. */
  readonly free = input.required<boolean>();

  protected readonly percent = computed(() => Math.max(0, Math.min(100, (this.value() / this.limit()) * 100)));
}
