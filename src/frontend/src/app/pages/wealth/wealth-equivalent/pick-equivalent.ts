import { EQUIVALENTS, Equivalent } from './equivalents';

/** Darunter gäbe es nichts, was sich ehrlich vergleichen ließe. */
export const LOWEST_EUR = EQUIVALENTS[0].eur / 2;

/** So weit darf der Wert über die Grenze zum Nachbarn hinausgehen, bevor der Gegenstand wechselt; Kurse schwanken täglich um ein paar Prozent. */
const SLACK = 1.1;

/** Weitere Gegenstände höchstens um diesen Faktor teurer oder günstiger. */
const REACH = 2.6;

/** Grenze zwischen zwei Nachbarn: gleich weit entfernt, gemessen in Vielfachen statt in Euro. */
const border = (a: Equivalent, b: Equivalent): number => Math.sqrt(a.eur * b.eur);

/** Der Gegenstand zum Wert. Der bisherige bleibt, solange der Wert seinen Bereich nicht deutlich verlässt. */
export function equivalentOf(eur: number, before: Equivalent | null): Equivalent | null {
  if (!(eur >= LOWEST_EUR)) return null;
  const i = before ? EQUIVALENTS.indexOf(before) : -1;
  if (i >= 0) {
    const from = i === 0 ? 0 : border(EQUIVALENTS[i - 1], EQUIVALENTS[i]) / SLACK;
    const to = i === EQUIVALENTS.length - 1 ? Infinity : border(EQUIVALENTS[i], EQUIVALENTS[i + 1]) * SLACK;
    if (eur >= from && eur <= to) return EQUIVALENTS[i];
  }
  return EQUIVALENTS.find((e, n) => n === EQUIVALENTS.length - 1 || eur < border(e, EQUIVALENTS[n + 1])) ?? null;
}

/** Spielt die letzten Tage nach. So bleibt der Gegenstand auch nach dem Neuladen derselbe, ohne dass der Browser sich etwas über das Vermögen merkt. */
export const replay = (days: readonly (number | null)[]): Equivalent | null =>
  days.reduce<Equivalent | null>((before, eur) => (eur === null ? before : equivalentOf(eur, before)), null);

/** Gegenstände in ähnlicher Größe, nach Preis geordnet; der gezeigte ist immer dabei. */
export const choicesFor = (eur: number, shown: Equivalent): Equivalent[] =>
  EQUIVALENTS.filter((e) => e === shown || (eur / e.eur <= REACH && e.eur / eur <= REACH));

export const next = (choices: readonly Equivalent[], shown: Equivalent): Equivalent => choices[(choices.indexOf(shown) + 1) % choices.length];

const times = new Intl.NumberFormat('de-DE', { maximumFractionDigits: 1 });

/** Verhältnis in Worten; danach folgt der Name im Dativ, etwa „einem Konzertflügel“. */
export function ratioText(eur: number, e: Equivalent): string {
  const ratio = eur / e.eur;
  if (ratio >= 0.9 && ratio <= 1.1) return 'Dein Vermögen entspricht ungefähr';
  if (ratio < 1) return `Dein Vermögen entspricht etwa ${Math.max(5, Math.round(ratio * 20) * 5)} % von`;
  return `Dein Vermögen entspricht etwa dem ${times.format(ratio >= 10 ? Math.round(ratio) : ratio)}-Fachen von`;
}
