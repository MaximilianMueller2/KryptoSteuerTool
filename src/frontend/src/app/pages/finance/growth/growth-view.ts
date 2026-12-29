import { LongRun } from '../../../core/api/finance-api';

/** 80 % liegen zwischen minus und plus so vielen Standardabweichungen. */
const EDGE = 1.2816;
export type Luck = -1 | 0 | 1;
/** Gemessene Geschichte; `months`: so viele Monate davon. */
export type Pace = Pick<LongRun, 'growth' | 'swing' | 'months'>;

/** Monatliche Rendite (logarithmisch) über `months` Monate. Auch der gemessene Durchschnitt ist unsicher, deshalb wächst die Spanne mit der Zeit stärker als sonst. */
const rate = (run: Pace, months: number, z: number): number => Math.log(1 + run.growth) / 12 + z * (run.swing / Math.sqrt(12)) * Math.sqrt(1 / months + 1 / run.months);

const grown = (start: number, monthly: number, months: number, perMonth: number): number => {
  const q = Math.exp(perMonth);
  // Eingezahlt wird am Monatsanfang.
  return start * q ** months + (Math.abs(q - 1) < 1e-9 ? monthly * months : (monthly * q * (q ** months - 1)) / (q - 1));
};

export const valueAfter = (run: Pace, start: number, monthly: number, months: number, luck: Luck): number => (months === 0 ? start : grown(start, monthly, months, rate(run, months, luck * EDGE)));

/** Anteil der Fälle, in denen am Ende weniger da ist als eingezahlt. */
export function lossChance(run: Pace, months: number): number {
  // Weniger als eingezahlt heißt: Die Rendite lag im Schnitt unter null.
  const z = -(Math.log(1 + run.growth) / 12) / ((run.swing / Math.sqrt(12)) * Math.sqrt(1 / months + 1 / run.months));
  return normal(z);
}

/** Verteilungsfunktion der Normalverteilung (Abramowitz und Stegun 26.2.17). */
function normal(z: number): number {
  const t = 1 / (1 + 0.2316419 * Math.abs(z));
  const tail = (Math.exp((-z * z) / 2) / Math.sqrt(2 * Math.PI)) * t * (0.31938153 + t * (-0.356563782 + t * (1.781477937 + t * (-1.821255978 + t * 1.330274429))));
  return z > 0 ? 1 - tail : tail;
}

/** Zwei Ziffern genügen: Mehr täuschte eine Genauigkeit vor, die es nicht gibt. */
export function about(v: number): number {
  const step = 10 ** Math.max(0, Math.floor(Math.log10(Math.max(1, v))) - 1);
  return Math.round(v / step) * step;
}

export function chanceText(share: number): string {
  const tenth = Math.round(share * 10);
  return tenth === 0 ? 'in weniger als einem von zehn Fällen' : tenth === 1 ? 'in etwa einem von zehn Fällen' : `in etwa ${tenth} von zehn Fällen`;
}
