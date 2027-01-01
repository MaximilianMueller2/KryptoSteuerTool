import { CrashResult, PastCrash, ReviewState, RiskArea, RiskLevel, RiskScenario, RiskSign, RiskTopic, RiskView, SignRecord } from '../../core/api/risk-api';

/** Worte und Grenzen der Stufen; `from` und `to` sind Vielfache des Üblichen und entsprechen `CrashModel.LevelOf`. */
export const LEVELS: { id: RiskLevel; word: string; css: string; icon: string; from: number; to: number }[] = [
  { id: 'Calm', word: 'ruhig', css: 'calm', icon: 'check_circle', from: 0, to: 0.5 },
  { id: 'Usual', word: 'üblich', css: 'usual', icon: 'remove_circle_outline', from: 0.5, to: 1.5 },
  { id: 'Raised', word: 'erhöht', css: 'raised', icon: 'warning', from: 1.5, to: 3 },
  { id: 'High', word: 'hoch', css: 'high', icon: 'error', from: 3, to: 8 },
];

export const levelOf = (id: RiskLevel) => LEVELS.find((l) => l.id === id)!;

/** Stelle auf dem Tacho von 0 bis 1. Jede Stufe nimmt ein Viertel ein, sonst drängten sich die üblichen Werte am linken Rand. */
export function dialPosition(chance: number, usual: number): number {
  const times = Math.max(0, chance / usual);
  const i = Math.max(0, LEVELS.findIndex((l) => times < l.to || l.id === 'High'));
  return Math.min(1, (i + (times - LEVELS[i].from) / (LEVELS[i].to - LEVELS[i].from)) / LEVELS.length);
}

/** Anteil als Prozent; kleine Werte mit ganzer Zahl, weil mehr eine Genauigkeit vortäuschte. */
export const percent = (share: number): string => (share > 0 && share < 0.01 ? 'unter 1 %' : `${Math.round(share * 100)} %`);

export function headline(view: RiskView): string {
  const [chance, usual] = [view.chance!, view.app!.usual];
  const times = chance / usual;
  const word = times < 0.5 ? 'viel kleiner als sonst' : times < 0.8 ? 'etwas kleiner als sonst' : times <= 1.25 ? 'etwa so groß wie sonst' : times < 1.5 ? 'etwas größer als sonst' : times < 3 ? 'deutlich größer als sonst' : 'viel größer als sonst';
  return `Die Gefahr eines Absturzes ist ${word}: ${percent(chance)}, üblich sind ${percent(usual)}.`;
}

/** Namen der Zeichen, die anschlagen oder kurz davor stehen. */
export const active = (app: CrashResult): string => app.signs.filter((s) => s.active).map((s) => s.name).join(', ');
export const close = (app: CrashResult): string => app.signs.filter((s) => s.close).map((s) => s.name).join(', ');

export const signState = (s: RiskSign): { word: string; css: string; icon: string } =>
  s.active ? { word: 'schlägt an', css: 'on', icon: 'warning' } : s.close ? { word: 'knapp davor', css: 'near', icon: 'schedule' } : { word: 'ruhig', css: 'off', icon: 'check_circle' };

export const AREAS: Record<RiskArea, { name: string; icon: string }> = {
  credit: { name: 'Schulden', icon: 'credit_card' }, valuation: { name: 'Bewertung der Aktien', icon: 'sell' }, stress: { name: 'Stress an den Märkten', icon: 'speed' }, banks: { name: 'Banken', icon: 'account_balance' },
  state: { name: 'Staat und Zinsen', icon: 'request_quote' }, economy: { name: 'Wirtschaft', icon: 'factory' }, world: { name: 'Politik und Welt', icon: 'public' }, investors: { name: 'Verhalten der Anleger', icon: 'groups' },
};

/** Bilanz eines Anzeichens in einem Satz, samt dem, was sie einschränkt. */
export function recordText(r: SignRecord): string {
  const phases = r.phases === 1 ? 'einer Phase' : `${r.phases} Phasen`;
  const verdict = r.after <= r.else ? 'Geholfen hat es nicht.' : r.steady ? 'Das galt in beiden Hälften der Zeit.' : 'Das galt aber nicht in beiden Hälften der Zeit.';
  return `Seit ${r.since} schlug es in ${phases} an. Danach folgte in ${percent(r.after)} der Monate ein Absturz, sonst in ${percent(r.else)}. ${verdict}`;
}

const month = (day: string): string => new Date(`${day}T00:00:00Z`).toLocaleDateString('de-DE', { month: 'short', year: 'numeric', timeZone: 'UTC' });

export interface CrashRow { name: string; depth: string; before: string; warned: string; late: boolean }

/** Was das Barometer vor einem Absturz zeigte und wann es warnte. */
export function crashRow(c: PastCrash, signs: number): CrashRow {
  const early = c.before >= 2;
  const warned = early ? 'schon vor dem Fall' : c.warned && c.lost !== null ? `${month(c.warned)}, da fehlten schon ${percent(-c.lost)}` : 'nie';
  return { name: `${month(c.peak)} bis ${month(c.trough)}`, depth: `−${percent(-c.depth)}`, before: `${c.before} von ${signs}`, warned, late: !early };
}

/** Was das Ergebnis in Frage stellt; bleibt immer sichtbar. */
export function limits(app: CrashResult): string {
  const [all, missed] = [app.crashes.length, app.crashes.filter((c) => c.before < 2).length];
  const { alarms, alarmsRight, skill } = app.record;
  const better = skill >= 0.01 ? `nur um ${percent(skill)} genauer` : 'nicht genauer';
  return `Vor ${missed} von ${all} Abstürzen standen in den Monaten davor weniger als zwei Zeichen auf Warnung. Von ${alarms} Warnungen kam nach ${alarmsRight} wirklich ein Absturz. Insgesamt war die Rechnung ${better} als der bloße Durchschnitt.`;
}

export const TOPICS: Record<RiskTopic, { name: string; icon: string }> = {
  war: { name: 'Krieg', icon: 'military_tech' }, taiwan: { name: 'Taiwan und Ostasien', icon: 'directions_boat' }, trade: { name: 'Handelskrieg', icon: 'local_shipping' }, energy: { name: 'Energie und Seewege', icon: 'oil_barrel' },
  rates: { name: 'Zinsen und Notenbanken', icon: 'account_balance' }, debt: { name: 'Staatsschulden', icon: 'request_quote' }, banks: { name: 'Banken und Immobilien', icon: 'credit_card_off' }, private: { name: 'Private Kredite', icon: 'handshake' }, supply: { name: 'Lieferketten', icon: 'inventory_2' }, bubble: { name: 'Blase bei KI und Technologie', icon: 'bubble_chart' },
  plumbing: { name: 'Hebel und Zwangsverkäufe', icon: 'settings' }, politics: { name: 'Innenpolitik', icon: 'how_to_vote' }, pandemic: { name: 'Pandemie', icon: 'coronavirus' }, cyber: { name: 'Cyberangriff und Ausfall von Banken oder Börsen', icon: 'dns' },
  nature: { name: 'Naturkatastrophe', icon: 'volcano' },
};

export const TRENDS: Record<RiskScenario['trend'], { word: string; icon: string; css: string }> = {
  rising: { word: 'nimmt zu', icon: 'trending_up', css: 'on' }, steady: { word: 'unverändert', icon: 'trending_flat', css: 'off' }, falling: { word: 'nimmt ab', icon: 'trending_down', css: 'fine' },
  unknown: { word: 'nichts gefunden', icon: 'help', css: 'off' },
};

/** Beitrag einer Gefahr in Prozent: dass sie eintritt, mal dass Aktien dann abstürzen. */
export const weightOf = (s: RiskScenario): number => (s.probability * s.crash) / 100;

const day = (iso: string): string => new Date(iso).toLocaleDateString('de-DE', { day: '2-digit', month: '2-digit', year: 'numeric' });

/** Ob und wie die jüngste Prüfung zählt; `null` ohne eine. */
export function reviewText(state: ReviewState | null, weight: number, ends: string | null): string | null {
  if (state === null) return null;
  if (state === 'Old') return 'Die Prüfung ist älter als vier Wochen und zählt nicht mehr.';
  if (state === 'Moved') return 'Die Aktienkurse haben sich seit der Prüfung um mehr als 10 % bewegt. Sie zählt deshalb nicht mehr.';
  return `Zählt zu ${percent(weight)} mit, spätestens bis ${day(ends!)}.`;
}

/** Früherer Verlauf mit einem Wert je Monat als Treppe über Tage. */
export function stepLine(name: string, { days, chances }: { days: number[]; chances: number[] }) {
  if (!days.length) return [];
  const values = new Array<number | null>(days.at(-1)! + 28).fill(null);
  days.forEach((d, i) => values.fill(chances[i], d, days[i + 1] ?? values.length));
  return [{ name, color: 'var(--ks-c1)', values, width: 1.5, step: true }];
}
