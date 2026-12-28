import { Component, computed } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { RiskCard } from '../risk-card/risk-card';
import { riskFeed } from '../risk-feed';
import { RiskProof } from '../risk-proof/risk-proof';
import { RiskReviewPanel } from '../risk-review/risk-review';
import { RiskSigns } from '../risk-signs/risk-signs';

/** Wie der Black-Swan-Tacho zu seiner Zahl kommt: Warnzeichen, Weltlage und die Bilanz seit 1961. */
@Component({
  selector: 'ks-risk-page',
  imports: [MatButtonModule, MatIconModule, MatProgressBarModule, RiskCard, RiskProof, RiskReviewPanel, RiskSigns, RouterLink],
  templateUrl: './risk-page.html',
  styleUrl: './risk-page.scss',
})
export class RiskPage {
  private readonly feed = riskFeed();
  protected readonly view = this.feed.view;
  protected readonly failed = this.feed.failed;
  protected readonly odd = computed(() => this.view()?.app?.context.filter((s) => s.active).length ?? 0);

  protected load(): void {
    this.feed.load();
  }
}
