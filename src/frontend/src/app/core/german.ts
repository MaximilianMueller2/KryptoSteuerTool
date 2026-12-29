import localeDe from '@angular/common/locales/de';

const SYMBOLS = 13;
const MINUS = 5;

/** Deutsche Zahlen mit dem richtigen Minuszeichen (−) statt des Bindestrichs, wie überall sonst in der App. */
export const GERMAN = (localeDe as unknown[]).map((part, i) => (i === SYMBOLS ? (part as string[]).map((s, k) => (k === MINUS ? '−' : s)) : part));
