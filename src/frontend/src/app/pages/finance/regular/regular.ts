import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { Component, input, linkedSignal, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RegularPayment } from '../../../core/api/finance-api';
import { formatEur } from '../../../core/charts/scales';
import { entryId } from '../../../core/navigation/sub-page';
import { CATEGORIES } from '../spending-view';
import { RHYTHMS, RegularView, doubleKey, raisedKey, regularKey } from './regular-view';

export interface Dismissal { id: string; dismissed: boolean }

const ICONS = new Map(CATEGORIES.map((c) => [c.id, c.icon]));

/** Abos, Verträge und feste Kosten mit nächstem Termin, neuen Preisen und möglichen Doppelzahlungen. */
@Component({ selector: 'ks-regular', imports: [DatePipe, MatButtonModule, MatIconModule, NgTemplateOutlet], templateUrl: './regular.html', styleUrl: './regular.scss' })
export class Regular {
  readonly view = input.required<RegularView>();
  readonly busy = input(false);
  /** Eintrag, um den es laut Adresse geht. */
  readonly wanted = input<string | null>(null);
  readonly dismissed = output<Dismissal>();

  protected readonly entryId = entryId;

  protected readonly regularKey = regularKey;
  protected readonly doubleKey = doubleKey;
  protected readonly raisedKey = raisedKey;
  // Eigene Wahl; neue Daten setzen sie nie zurück.
  protected readonly open = linkedSignal(() => (this.wanted()?.startsWith('regular:') ? this.wanted()!.slice('regular:'.length) : null));

  protected icon(r: RegularPayment): string {
    return ICONS.get(r.category)!;
  }

  protected rhythm(r: RegularPayment): string {
    return RHYTHMS[r.rhythm];
  }

  protected eur(v: number): string {
    return formatEur(Math.abs(v));
  }

  protected follow(id: string, event: Event): void {
    const open = (event.target as HTMLDetailsElement).open;
    if (open) this.open.set(id);
    else if (this.open() === id) this.open.set(null);
  }
}
