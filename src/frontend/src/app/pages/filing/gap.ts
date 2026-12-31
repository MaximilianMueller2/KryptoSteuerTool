import { Params } from '@angular/router';
import { Holding } from '../../core/api/models';
import { KINDS } from './filing-wizard/review-step/review-kinds';

/** Worum es bei einem Coin geht, in zwei Worten. */
export function gapText(h: Pick<Holding, 'asset' | 'gap'>): string {
  const what = KINDS[h.gap?.kind ?? '']?.short ?? 'Punkt offen';
  return h.gap && h.gap.asset !== h.asset ? `wartet auf ${h.gap.asset}, ${what}` : what;
}
/** Adresse, die genau zu diesem Punkt führt: das richtige Jahr, der Schritt „Prüfen“ und der Coin. */
export const gapQuery = (h: Pick<Holding, 'asset' | 'gap'>): Params => ({ schritt: 'pruefen', coin: h.gap?.asset ?? h.asset, ...(h.gap?.year ? { jahr: h.gap.year } : {}) });
