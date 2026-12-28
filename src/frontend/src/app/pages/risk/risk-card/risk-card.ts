import { Component, computed, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { RiskView } from '../../../core/api/risk-api';
import { RiskDial } from '../risk-dial/risk-dial';
import { active, close, headline, percent } from '../risk-readings';
import { WARNING } from '../warning-readings';

/** Tacho mit den drei wichtigsten Aussagen: welche Zeichen anschlagen, welche knapp davor sind und was die KI meint. */
@Component({
  selector: 'ks-risk-card',
  imports: [MatButtonModule, MatIconModule, RiskDial, RouterLink],
  templateUrl: './risk-card.html',
  styleUrl: './risk-card.scss',
})
export class RiskCard {
  readonly view = input.required<RiskView>();
  /** Auf der Detailseite führt kein Verweis dorthin. */
  readonly linked = input(true);

  protected readonly app = computed(() => this.view().app);
  protected readonly headline = computed(() => headline(this.view()));
  protected readonly active = computed(() => active(this.app()!));
  protected readonly close = computed(() => close(this.app()!));
  protected readonly score = computed(() => {
    const w = this.app()?.warning;
    return w ? { ...WARNING[w.level], value: Math.round(w.value) } : null;
  });
  protected readonly ai = computed(() => {
    const { ai } = this.view();
    if (ai.running) return { icon: 'hourglass_top', text: 'Eine KI prüft gerade die Weltlage.' };
    if (ai.state !== 'Active') return { icon: 'public_off', text: ai.state ? 'Die letzte Prüfung der Weltlage ist überholt und zählt nicht mehr.' : 'Kriege, Drohungen und Politik sind noch nicht geprüft. Das kann eine KI übernehmen.' };
    return { icon: 'public', text: `Weltlage laut KI: ${percent(ai.reviews[0].chance)}. Das ist im Tacho zum Teil eingerechnet, die App allein käme auf ${percent(this.app()!.chance)}.` };
  });
}
