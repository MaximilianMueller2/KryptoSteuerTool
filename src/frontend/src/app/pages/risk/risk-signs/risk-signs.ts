import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RiskSign } from '../../../core/api/risk-api';
import { AREAS, recordText, signState } from '../risk-readings';

/** Anzeichen als Liste: heutiger Wert, Grenze und Stand; Antippen zeigt, was es bedeutet und wie oft es früher half. */
@Component({ selector: 'ks-risk-signs', imports: [MatIconModule], templateUrl: './risk-signs.html', styleUrl: './risk-signs.scss' })
export class RiskSigns {
  readonly signs = input.required<RiskSign[]>();

  protected readonly rows = computed(() => this.signs().map((s) => ({ ...s, state: signState(s), group: AREAS[s.area], past: s.record ? recordText(s.record) : 'Seit Beginn der Daten gab es dazu keinen Vergleich.' })));
}
