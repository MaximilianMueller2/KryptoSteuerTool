import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { TaxReturnView } from '../../../../core/api/models';
import { germanDay } from '../../../../core/dates';

/** Wie es nach der Abgabe steht: abgegeben, Bescheid da, Einspruchsfrist. */
@Component({
  selector: 'ks-return-progress',
  imports: [MatIconModule],
  templateUrl: './return-progress.html',
  styleUrl: './return-progress.scss',
})
export class ReturnProgress {
  readonly view = input.required<TaxReturnView>();

  protected readonly steps = computed(() => {
    const { submittedAtUtc, notice } = this.view();
    const period = notice?.objection;
    return [
      { title: 'Abgegeben', text: `am ${germanDay(submittedAtUtc!)}`, done: true },
      { title: 'Steuerbescheid', text: notice ? (notice.notice.issuedOn ? `vom ${germanDay(notice.notice.issuedOn)}` : 'ist da') : 'Kommt per Post oder in Mein ELSTER, oft nach einigen Wochen bis Monaten', done: !!notice },
      {
        title: 'Einspruchsfrist',
        text: !period ? 'Ein Monat, sobald der Bescheid da ist' : period.passed ? `endete am ${germanDay(period.until)}` : `endet am ${germanDay(period.until)}`,
        done: !!period?.passed,
      },
    ];
  });
}
