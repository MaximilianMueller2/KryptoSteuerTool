import { Component, computed } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { PageView, currentParts, currentView, grouped } from '../../../core/navigation/current-view';
import { ViewPart } from '../../../core/navigation/view-part/view-part';
import { ViewTabs } from '../../../core/navigation/view-tabs/view-tabs';
import { RiskCard } from '../risk-card/risk-card';
import { RiskChecklist } from '../risk-checklist/risk-checklist';
import { RiskCombos } from '../risk-combos/risk-combos';
import { RiskCompare } from '../risk-compare/risk-compare';
import { riskFeed } from '../risk-feed';
import { RiskProof } from '../risk-proof/risk-proof';
import { RiskReviewPanel } from '../risk-review/risk-review';
import { RiskScore } from '../risk-score/risk-score';
import { RiskSigns } from '../risk-signs/risk-signs';
import { RiskStress } from '../risk-stress/risk-stress';
import { PageInfo } from '../../../core/navigation/page-info/page-info';

const VIEWS: PageView[] = [
  ...grouped('Überblick', [
    { id: 'ueberblick', label: 'Überblick' },
    { id: 'checkliste', label: 'Checkliste', question: 'Was wird geprüft und was fehlt?' },
  ], 'Was ist gerade auffällig?'),
  ...grouped('Krisen', [
    { id: 'krisen', label: 'Frühere Krisen', question: 'Was zeigten die Messwerte vor früheren Abstürzen?' },
    { id: 'kombinationen', label: 'Kombinationen', question: 'Welche Warnungen treffen zusammen?' },
    { id: 'stresstest', label: 'Stresstest', question: 'Wie schlimm könnte es werden?' },
  ]),
  { id: 'weltlage', label: 'Weltlage', question: 'Welche Gefahren lassen sich nicht messen?' },
];

/** Krisen-Barometer mit Frühwarn-Score, Vergleich mit früheren Krisen, Kombinationen, Weltlage und Stresstest. */
@Component({
  selector: 'ks-risk-page',
  imports: [PageInfo, MatButtonModule, MatIconModule, MatProgressBarModule, RiskCard, RiskChecklist, RiskCombos, RiskCompare, RiskProof, RiskReviewPanel, RiskScore, RiskSigns, RiskStress, ViewPart, ViewTabs],
  templateUrl: './risk-page.html',
  styleUrl: './risk-page.scss',
})
export class RiskPage {
  private readonly feed = riskFeed();
  protected readonly view = this.feed.view;
  protected readonly failed = this.feed.failed;
  protected readonly views = VIEWS;
  protected readonly current = currentView(() => VIEWS);
  protected readonly parts = currentParts(() => VIEWS);
  /** Ohne Score stehen die übrigen Anzeichen unter den vier des Tachos. */
  protected readonly odd = computed(() => this.view()?.app?.context.filter((s) => s.active).length ?? 0);

  protected load(): void {
    this.feed.load();
  }
}
