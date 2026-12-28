import { Component, computed } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { CHECKLIST, CHECK_STATES, CheckState } from '../checklist';

/** Was ein Frühwarnsystem beachten sollte und wie die App es tut: gemessen, ersetzt, von der KI nachgesehen oder offen. */
@Component({ selector: 'ks-risk-checklist', imports: [MatIconModule], templateUrl: './risk-checklist.html', styleUrl: './risk-checklist.scss' })
export class RiskChecklist {
  protected readonly states = (Object.keys(CHECK_STATES) as CheckState[]).map((id) => ({ id, ...CHECK_STATES[id], count: CHECKLIST.flatMap((g) => g.items).filter((i) => i.state === id).length }));
  protected readonly groups = computed(() => CHECKLIST.map((g) => ({ ...g, open: g.items.filter((i) => i.state === 'open').length, items: g.items.map((i) => ({ ...i, mark: CHECK_STATES[i.state] })) })));
}
