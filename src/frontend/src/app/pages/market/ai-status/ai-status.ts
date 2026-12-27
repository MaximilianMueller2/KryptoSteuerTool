import { DOCUMENT, DatePipe } from '@angular/common';
import { Component, booleanAttribute, computed, inject, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { AiBlend, AiFreshness } from '../../../core/api/forecast-api';
import { formatNumber } from '../../../core/charts/scales';

const REASONS: Record<Exclude<AiFreshness, 'Active'>, string> = {
  Old: 'Sie ist älter als eine Woche.',
  Event: 'Ein wichtiger Termin ist seitdem vorbei',
  Moved: 'Der Kurs hat sich seitdem zu weit bewegt.',
  Worse: 'Diese KI lag bisher weiter daneben als die App allein.',
};

/** Eine Zeile: Steckt die Korrektur der KI in der Prognose, und wenn nicht, warum? */
@Component({
  selector: 'ks-ai-status',
  imports: [DatePipe, MatIconModule],
  templateUrl: './ai-status.html',
  styleUrl: './ai-status.scss',
})
export class AiStatus {
  private readonly document = inject(DOCUMENT);

  readonly blend = input.required<AiBlend>();
  /** Verweis zum Abschnitt mit der Analyse. */
  readonly link = input(false, { transform: booleanAttribute });

  protected readonly active = computed(() => this.blend().state === 'Active');
  protected readonly weight = computed(() => formatNumber(Math.max(1, this.blend().weight * 100)));
  /** Mit Termin endet sie um Mitternacht (UTC) danach; genannt wird der Tag des Termins selbst. */
  protected readonly until = computed(() => Date.parse(this.blend().endsAtUtc) - (this.blend().event ? 12 * 3_600_000 : 0));
  protected readonly reason = computed(() => {
    const { state, event } = this.blend();
    if (state === 'Active') return '';
    return state === 'Event' ? `${REASONS.Event}${event ? `: ${event}` : ''}.` : REASONS[state];
  });

  protected jump(): void {
    this.document.getElementById('ki')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }
}
