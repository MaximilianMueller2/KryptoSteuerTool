import { Component, computed, input } from '@angular/core';
import { StockInfluence } from '../../../core/api/equities-api';
import { forcesReading } from '../force-readings';

/** Woher die Kursbewegungen kamen: vom Gesamtmarkt, von Technologie-Aktien oder von der Firma selbst. */
@Component({ selector: 'ks-stock-forces', templateUrl: './stock-forces.html', styleUrl: './stock-forces.scss' })
export class StockForces {
  readonly influence = input.required<StockInfluence>();

  protected readonly view = computed(() => forcesReading(this.influence()));
}
