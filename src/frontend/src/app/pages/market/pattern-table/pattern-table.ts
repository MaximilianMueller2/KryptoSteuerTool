import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { PatternStats } from '../../../core/api/forecast-api';
import { formatDay, formatNumber } from '../../../core/charts/scales';
import { PATTERNS, patternSummary } from '../forecast-readings';

/** Chartmuster mit ihrer bisherigen Trefferquote bei Bitcoin. */
@Component({
  selector: 'ks-pattern-table',
  imports: [MatIconModule],
  templateUrl: './pattern-table.html',
  styleUrl: './pattern-table.scss',
})
export class PatternTable {
  readonly patterns = input.required<PatternStats[]>();

  protected readonly summary = computed(() => patternSummary(this.patterns()));
  protected readonly rows = computed(() => this.patterns().map((p) => ({
    id: `${p.kind}-${p.up}`, name: PATTERNS[p.kind].name, up: p.up, day: formatDay(p.last.day), active: p.last.change === null,
    right: p.cases === 0 ? '–' : `${p.right} von ${p.cases}`.replaceAll(' ', '\u00a0'), usual: p.cases === 0 ? '–' : `${formatNumber(p.usual * p.cases)} von ${p.cases}`.replaceAll(' ', '\u00a0'),
  })));
  protected readonly about = Object.values(PATTERNS);
}
