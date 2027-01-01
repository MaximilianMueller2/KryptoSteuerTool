import { Component } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { FACTORS, FactorUse } from './factor-list';

const USES: Record<FactorUse, { name: string; icon: string; about: string }> = {
  counts: { name: 'Zählt mit', icon: 'check_circle', about: 'Verschiebt oder formt die Spannen. Wie stark, lernt die App jeden Tag neu.' },
  shape: { name: 'Formt Pfeile und Zonen', icon: 'timeline', about: 'Bestimmt, wo Pfeile drehen oder Zonen liegen. Die Chancen ändert es nicht, weil es sie im Rückblick nicht verbesserte.' },
  tested: { name: 'Geprüft, ohne Nutzen', icon: 'block', about: 'Hätte frühere Prognosen nicht besser gemacht. Es einzurechnen würde nur genauer aussehen.' },
  ai: { name: 'Sieht die KI nach', icon: 'manage_search', about: 'Dafür fehlt eine freie Reihe mit langer Vergangenheit, oder es sind Ereignisse. Wirkt nur, wenn du eine KI verbindest.' },
  missing: { name: 'Fehlt', icon: 'help', about: 'Nicht berücksichtigt.' },
};

/** Welche Einflüsse die Prognose kennt, welche geprüft und verworfen sind und welche nur die KI beurteilen kann. */
@Component({ selector: 'ks-forecast-factors', imports: [MatIconModule], templateUrl: './forecast-factors.html', styleUrl: './forecast-factors.scss' })
export class ForecastFactors {
  protected readonly uses = (Object.keys(USES) as FactorUse[]).map((id) => ({ id, ...USES[id], count: FACTORS.flatMap((g) => g.factors).filter((f) => f.use === id).length }));
  protected readonly groups = FACTORS.map((g) => ({
    name: g.name,
    rows: this.uses.map((u) => ({ ...u, factors: g.factors.filter((f) => f.use === u.id) })).filter((r) => r.factors.length > 0),
  }));
}
