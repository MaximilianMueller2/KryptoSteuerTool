import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { KsApi } from '../../../core/api/ks-api';
import { Licence } from '../../../core/api/models';

interface Group {
  readonly id: string;
  readonly title: string;
  readonly rows: readonly Licence[];
}

/** Woher die Marktdaten kommen und wer sie sehen darf. Die Liste führt der Server, denn sie steuert dort auch, was abgerufen wird. */
@Component({
  selector: 'ks-data-licences',
  templateUrl: './data-licences.html',
  styleUrl: './data-licences.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DataLicences {
  private readonly api = inject(KsApi);
  private readonly data = rxResource({ stream: () => this.api.licences() });
  protected readonly view = computed(() => (this.data.hasValue() ? this.data.value() : null));
  protected readonly failed = computed(() => !!this.data.error());

  protected readonly groups = computed<readonly Group[]>(() => {
    const all = this.view()?.sources ?? [];
    return [
      { id: 'No', title: 'Nur für dich selbst', rows: all.filter((s) => s.public === 'No') },
      { id: 'Unclear', title: 'Öffentlich ungeklärt, gilt als nicht erlaubt', rows: all.filter((s) => s.public === 'Unclear') },
      { id: 'Yes', title: 'Auch öffentlich erlaubt', rows: all.filter((s) => s.public === 'Yes') },
    ].filter((g) => g.rows.length > 0);
  });

  /** Nur nennen, wo es von der Überschrift abweicht. */
  protected commercial(s: Licence): string {
    return s.public === 'Yes' && s.commercial !== 'Yes' ? 'Nicht gewerblich.' : '';
  }

  protected basis(s: Licence): string {
    return s.basis === 'Read' ? 'Bedingungen gelesen' : s.basis === 'Excerpt' ? 'nur Auszüge gelesen' : 'Bedingungen nicht gefunden oder nicht gelesen';
  }
}
