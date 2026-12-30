import { Component, computed, input, output } from '@angular/core';
import { DecimalPipe, NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ReturnCheck, TaxReturnView } from '../../../../core/api/models';

/** Ergebnis: Hinweise zum Klären, Zusammensetzung der Schätzung und was die App zugunsten des Nutzers ansetzt. */
@Component({
  selector: 'ks-return-result',
  imports: [DecimalPipe, NgTemplateOutlet, RouterLink, MatButtonModule, MatIconModule],
  templateUrl: './return-result.html',
  styleUrl: './return-result.scss',
})
export class ReturnResult {
  readonly view = input.required<TaxReturnView>();
  /** Öffnet die Frage, die einen Punkt klärt. */
  readonly ask = output<string>();
  /** Öffnet die Angaben der anderen Person eines Paares. */
  readonly partner = output<void>();

  protected readonly abs = Math.abs;
  /** Alle Steuern des Jahres zusammen: was gezahlt wurde, minus Erstattung. */
  protected readonly due = computed(() => (this.view().estimate ? this.view().estimate!.withheld - this.view().estimate!.refund : 0));

  /** Breite im Vergleich zum größeren der beiden Beträge. */
  protected share(value: number): number {
    const max = Math.max(this.view().estimate?.withheld ?? 0, this.due());
    return max > 0 ? (value / max) * 100 : 0;
  }

  /** Was das Ergebnis in Frage stellt, steht offen; reine Hinweise klappen auf. */
  protected readonly open = computed(() => this.view().checks.filter((c) => c.severity !== 'Info'));
  protected readonly hints = computed(() => this.view().checks.filter((c) => c.severity === 'Info'));

  protected tone(c: ReturnCheck): string {
    return c.severity === 'Error' ? 'error' : c.severity === 'Warning' ? 'warn' : 'info';
  }
}
