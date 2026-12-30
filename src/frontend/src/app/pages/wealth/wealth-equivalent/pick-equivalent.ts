import { EQUIVALENTS, Equivalent } from './equivalents';

/** Darunter und weit darüber gäbe es nichts, was sich ehrlich vergleichen ließe. */
export const LOWEST_EUR = EQUIVALENTS[0].eur / 2;
export const HIGHEST_EUR = EQUIVALENTS.at(-1)!.eur * 5;

/** So weit darf der Wert über die Grenze zum Nachbarn hinausgehen, bevor die Auswahl wechselt; Kurse schwanken täglich um ein paar Prozent. */
const SLACK = 1.1;
/** So viele bekannte Preise stehen neben dem Vermögen. */
const SHOWN = 3;

/** Grenze zwischen zwei Nachbarn: gleich weit entfernt, gemessen in Vielfachen statt in Euro. */
const border = (a: Equivalent, b: Equivalent): number => Math.sqrt(a.eur * b.eur);

/** Der Preis, der dem Wert am nächsten liegt. Der bisherige bleibt, solange der Wert seinen Bereich nicht deutlich verlässt. */
export function equivalentOf(eur: number, before: Equivalent | null): Equivalent | null {
  if (!(eur >= LOWEST_EUR && eur <= HIGHEST_EUR)) return null;
  const i = before ? EQUIVALENTS.indexOf(before) : -1;
  if (i >= 0) {
    const from = i === 0 ? 0 : border(EQUIVALENTS[i - 1], EQUIVALENTS[i]) / SLACK;
    const to = i === EQUIVALENTS.length - 1 ? Infinity : border(EQUIVALENTS[i], EQUIVALENTS[i + 1]) * SLACK;
    if (eur >= from && eur <= to) return EQUIVALENTS[i];
  }
  return EQUIVALENTS.find((e, n) => n === EQUIVALENTS.length - 1 || eur < border(e, EQUIVALENTS[n + 1])) ?? null;
}

/** Spielt die letzten Tage nach. So bleibt die Auswahl auch nach dem Neuladen dieselbe, ohne dass der Browser sich etwas über das Vermögen merkt. */
export const replay = (days: readonly (number | null)[]): Equivalent | null =>
  days.reduce<Equivalent | null>((before, eur) => (eur === null ? before : equivalentOf(eur, before)), null);

/** Der nächste Preis mit seinen Nachbarn; am Rand der Liste rückt das Fenster nach innen. */
export function around(nearest: Equivalent): Equivalent[] {
  const from = Math.max(0, Math.min(EQUIVALENTS.indexOf(nearest) - 1, EQUIVALENTS.length - SHOWN));
  return EQUIVALENTS.slice(from, from + SHOWN);
}

export interface Bar { id: string; name: string; eur: number; width: number; own: boolean }

/** Vermögen und bekannte Preise der Größe nach, auf einer gemeinsamen Skala ab null. */
export function barsOf(eur: number, prices: readonly Equivalent[]): Bar[] {
  const all = [{ id: 'eigenes', name: 'Dein Vermögen', eur, own: true }, ...prices.map((e) => ({ id: e.id, name: e.name, eur: e.eur, own: false }))];
  const top = Math.max(...all.map((b) => b.eur));
  return all.sort((a, b) => a.eur - b.eur).map((b) => ({ ...b, width: (b.eur / top) * 100 }));
}
