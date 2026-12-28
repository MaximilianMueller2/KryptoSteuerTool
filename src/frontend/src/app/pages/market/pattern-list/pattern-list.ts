import { Component, computed, input, model } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { MatIconModule } from '@angular/material/icon';
import { ChartPattern, ChartStudy, ChartView } from '../../../core/api/chart-api';
import { PATTERNS, STATES, VERDICTS, hitRate, isOpen, patternReading, studyRow } from '../chart-readings';

const PAST = 8;

/** Erkannte Muster einer Zeitebene mit ihrer bisherigen Trefferquote; ein Klick zeigt das Muster im Schaubild. */
@Component({
  selector: 'ks-pattern-list',
  imports: [MatIconModule, NgTemplateOutlet],
  templateUrl: './pattern-list.html',
  styleUrl: './pattern-list.scss',
})
export class PatternList {
  readonly view = input.required<ChartView>();
  readonly study = input.required<ChartStudy | null>();
  readonly selected = model<ChartPattern | null>(null);

  protected readonly open = computed(() => this.rows([...this.view().patterns].filter(isOpen).reverse()));
  protected readonly past = computed(() => this.rows([...this.view().patterns].filter((p) => !isOpen(p)).reverse().slice(0, PAST)));

  protected toggle(p: ChartPattern): void {
    this.selected.set(this.selected() === p ? null : p);
  }

  private rows(list: ChartPattern[]) {
    return list.map((p) => {
      const record = studyRow(this.study(), this.view().timeframe, p.id, p.up);
      const verdict = record?.verdict ?? 'few';
      return { p, name: PATTERNS[p.id].name, about: PATTERNS[p.id].about, state: STATES[p.state], reading: patternReading(p, this.view().unit), rate: verdict === 'few' ? '' : hitRate(record), verdict, verdictName: VERDICTS[verdict].name, verdictAbout: VERDICTS[verdict].about };
    });
  }
}
