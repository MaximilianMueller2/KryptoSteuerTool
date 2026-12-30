import { Component, computed, input, output } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatRadioModule } from '@angular/material/radio';
import { CoupleView } from '../../../../core/api/models';

/** Gemeinsame oder einzelne Erklärung: beide Ergebnisse nebeneinander, die Wahl gilt für das Paar. */
@Component({
  selector: 'ks-couple-choice',
  imports: [DecimalPipe, MatRadioModule],
  templateUrl: './couple-choice.html',
  styleUrl: './couple-choice.scss',
})
export class CoupleChoice {
  readonly couple = input.required<CoupleView>();
  readonly name = input.required<string>();
  readonly busy = input(false);
  readonly separate = output<boolean>();

  /** Beide einzelnen Ergebnisse zusammen; null, solange eines fehlt. */
  protected readonly alone = computed(() => {
    const c = this.couple();
    return c.ownRefund === null || c.partnerRefund === null ? null : c.ownRefund + c.partnerRefund;
  });
  protected readonly difference = computed(() => {
    const [joint, alone] = [this.couple().joint, this.alone()];
    return joint && alone !== null ? Math.round(joint.refund - alone) : null;
  });

  protected readonly abs = Math.abs;
}
