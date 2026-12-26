import { Component, input, output } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ReturnCheck, TaxReturnView } from '../../../../core/api/models';

/** Ergebnis: Hinweise zum Klären, Zusammensetzung der Schätzung und was die App zugunsten des Nutzers ansetzt. */
@Component({
  selector: 'ks-return-result',
  imports: [DecimalPipe, RouterLink, MatButtonModule, MatIconModule],
  templateUrl: './return-result.html',
  styleUrl: './return-result.scss',
})
export class ReturnResult {
  readonly view = input.required<TaxReturnView>();
  /** Springt zu einem Schritt der Strecke. */
  readonly goTo = output<number>();

  protected readonly abs = Math.abs;

  protected tone(c: ReturnCheck): string {
    return c.severity === 'Error' ? 'error' : c.severity === 'Warning' ? 'warn' : 'info';
  }
}
