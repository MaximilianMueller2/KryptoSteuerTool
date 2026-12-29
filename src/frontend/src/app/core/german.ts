import localeDe from '@angular/common/locales/de';

const SYMBOLS = 13;
const MINUS = 5;

/** Deutsche Zahlen mit dem richtigen Minuszeichen (−) statt des Bindestrichs, wie überall sonst in der App. */
export const GERMAN = (localeDe as unknown[]).map((part, i) => (i === SYMBOLS ? (part as string[]).map((s, k) => (k === MINUS ? '−' : s)) : part));

/** Vorzeichen für einen gerundeten Betrag; was auf null rundet, bekommt keins („0,0 %“ statt „−0,0 %“). */
export const signOf = (v: number, digits = 1): string => {
  const rounded = Math.round(v * 10 ** digits);
  return rounded > 0 ? '+' : rounded < 0 ? '−' : '';
};
