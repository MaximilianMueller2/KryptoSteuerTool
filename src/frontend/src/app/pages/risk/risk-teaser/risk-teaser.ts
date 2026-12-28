import { Component } from '@angular/core';
import { RiskCard } from '../risk-card/risk-card';
import { riskFeed } from '../risk-feed';

/** Black-Swan-Tacho für andere Seiten: holt seinen Stand selbst und führt zur Erklärung. Fehlt er, bleibt der Platz leer. */
@Component({ selector: 'ks-risk-teaser', imports: [RiskCard], templateUrl: './risk-teaser.html', styleUrl: './risk-teaser.scss' })
export class RiskTeaser {
  protected readonly view = riskFeed().view;
}
