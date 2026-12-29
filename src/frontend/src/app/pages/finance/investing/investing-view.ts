import { AllocationRow, ConductView, GoalForm, InvestingView, MarketNote, MixLevel, MixRecord, MoneyKind, RiskAnswers, RiskQuestion } from '../../../core/api/finance-api';
import { KINDS } from '../balance/balance-sheet';
import { euros, monthOf } from '../budget/budget-view';
import { spanText } from '../protection/protection-view';

export const LEVELS: { id: MixLevel; label: string; about: string }[] = [
  { id: 'Savings', label: 'Nur Tagesgeld', about: 'Kein Risiko, aber mit der Zeit frisst die Teuerung einen Teil auf.' }, { id: 'Cautious', label: 'Vorsichtig', about: 'Das meiste liegt sicher, ein kleiner Teil wächst mit den Aktien.' },
  { id: 'Balanced', label: 'Ausgewogen', about: 'Sicheres und Schwankendes halten sich die Waage.' }, { id: 'Growth', label: 'Wachstum', about: 'Mehr als die Hälfte steckt in Aktien. Dafür brauchst du Zeit und Geduld.' },
  { id: 'Bold', label: 'Offensiv', about: 'Fast alles steckt in Aktien. Zwischendurch kann fast die Hälfte weg sein.' },
];
export const levelOf = (id: MixLevel) => LEVELS.find((l) => l.id === id)!;

interface Choice { key: keyof RiskAnswers; question: string; limit: string; options: { id: RiskAnswers[keyof RiskAnswers]; label: string }[] }
export const QUESTIONS: Choice[] = [
  { key: 'horizon', question: 'Wann brauchst du das Geld?', limit: 'wann du das Geld brauchst', options: [{ id: 'Short', label: 'in weniger als 3 Jahren' }, { id: 'Middle', label: 'in 3 bis 7 Jahren' }, { id: 'Long', label: 'in 7 bis 15 Jahren' }, { id: 'VeryLong', label: 'später' }] },
  { key: 'reaction', question: 'Aus 10.000 € sind 7.500 € geworden. Was tust du?', limit: 'wie du auf Verluste reagierst', options: [{ id: 'SellAll', label: 'alles verkaufen' }, { id: 'SellSome', label: 'einen Teil verkaufen' }, { id: 'Wait', label: 'abwarten' }, { id: 'BuyMore', label: 'nachkaufen' }] },
  { key: 'bearable', question: 'Wie viel dürfte zwischendurch weg sein, ohne dass du schlecht schläfst?', limit: 'welchen Rückschlag du aushältst', options: [{ id: 'Nothing', label: 'nichts' }, { id: 'Tenth', label: '10 %' }, { id: 'Fifth', label: '20 %' }, { id: 'Third', label: '35 %' }, { id: 'Half', label: 'die Hälfte' }] },
  { key: 'experience', question: 'Wie viel Erfahrung hast du mit Aktien oder Fonds?', limit: 'deine Erfahrung', options: [{ id: 'Nothing', label: 'keine' }, { id: 'Some', label: 'etwas' }, { id: 'Years', label: 'viele Jahre' }] },
  { key: 'income', question: 'Wie sicher ist dein Einkommen?', limit: 'dein Einkommen', options: [{ id: 'Shaky', label: 'schwankt oder ist unsicher' }, { id: 'Solid', label: 'ziemlich sicher' }, { id: 'Safe', label: 'sehr sicher' }] },
];

export const percent = (v: number, digits = 0): string => `${(v * 100).toLocaleString('de-DE', { minimumFractionDigits: digits, maximumFractionDigits: digits }).replace('-', '−')} %`;
const list = (names: string[]): string => (names.length < 2 ? names.join('') : `${names.slice(0, -1).join(', ')} und ${names.at(-1)}`);

/** Was die Stufe begrenzt; `null`, wenn nichts bremst. */
export const limitText = (limits: RiskQuestion[]): string | null => (limits.length ? `Entscheidend war: ${list(limits.map((l) => QUESTIONS.find((q) => q.key.toLowerCase() === l.toLowerCase())!.limit))}.` : null);

/** Was die Stufe früher bedeutet hätte, an 10.000 € gezeigt. */
export function pastText(m: MixRecord): string {
  if (m.fall < 0.005) return `Früher kamen im Schnitt ${percent(m.growth, 1)} im Jahr dazu, ohne Rückschlag.`;
  const loss = m.losses[2];
  return `Früher kamen im Schnitt ${percent(m.growth, 1)} im Jahr dazu. In der schlimmsten Zeit wurden aus 10.000 € vorübergehend ${euros(Math.round((1 - m.fall) * 100) * 100)}. ${loss < 0.005 ? 'Nach fünf Jahren stand nie weniger da als am Anfang.' : `Nach fünf Jahren stand in ${percent(loss)} der Fälle weniger da als am Anfang.`}`;
}

/** Was die Buchungen zeigen; das Auffälligste zuerst. */
export function conductTexts(c: ConductView | null): { text: string; warn: boolean }[] {
  if (!c) return [];
  const result: { text: string; warn: boolean }[] = [];
  if (c.dipMonths) {
    const amounts = `In ${c.dipMonths} schwachen Börsenmonaten hast du für ${euros(c.bought)} gekauft und für ${euros(c.sold)} verkauft.`;
    result.push(c.contradicts ? { text: `${amounts} Das passt nicht ganz zu deiner Antwort. Eine vorsichtigere Stufe hältst du vielleicht leichter durch.`, warn: true } : { text: c.bought >= c.sold ? `${amounts} Du bleibst also ruhig, wenn es fällt.` : amounts, warn: false });
  }
  if (c.futuresMonths) result.push({ text: `In ${c.futuresMonths === 1 ? 'einem' : c.futuresMonths} der letzten zwölf Monate hattest du gehebelte Geschäfte. Sie können alles kosten, was darin steckt, und gehören zu keiner dieser Stufen.`, warn: true });
  return result;
}

const NOTES: Record<MoneyKind, string> = {
  Cash: 'jederzeit verfügbar, wirft kaum mehr ab als die Teuerung', Bonds: 'Anleihen sicherer Staaten, meist als Fonds', Stocks: 'weltweit gestreut, meist als Fonds über viele Länder', Gold: 'Barren, Münzen oder ein hinterlegtes Papier', Crypto: 'nur so viel, wie du ganz verlieren könntest',
};

export interface PlanRow extends AllocationRow { label: string; note: string; color: string }
export const planRows = (rows: AllocationRow[]): PlanRow[] => rows.map((r) => ({ ...r, ...KINDS[r.kind], ...(r.kind === 'Cash' ? { label: 'Tagesgeld' } : r.kind === 'Stocks' ? { label: 'Aktien' } : {}), note: NOTES[r.kind] }));

/** Ziel ohne eigene Beträge, solange Guthaben oder Kosten fehlen. */
export const targetRows = (m: MixRecord): PlanRow[] => planRows((['Cash', 'Bonds', 'Stocks', 'Gold'] as const).map((kind) => ({ kind, target: m.weights[kind.toLowerCase() as 'cash'], value: 0, share: 0, once: 0, perMonth: 0 })).filter((r) => r.target > 0));

export function monthsNote(v: InvestingView): string | null {
  const p = v.plan;
  if (!p?.off) return null;
  const name = planRows(p.rows).find((r) => r.kind === p.off)!;
  const start = `${name.label}: ${percent(name.share)} statt ${percent(name.target)}.`;
  if (p.months === null) return `${start} Allein über neue Beträge dauert der Weg dorthin sehr lange. Verkaufen kann Steuern kosten; unter „Vermögen“ siehst du, was schon steuerfrei wäre.`;
  return p.months ? `${start} Allein über neue Beträge bist du in etwa ${spanText(p.months, true)} am Ziel, ohne etwas zu verkaufen.` : `${start} Mit dem einmaligen Betrag bist du am Ziel, ohne etwas zu verkaufen.`;
}

export function formText(g: GoalForm): string {
  const time = `noch ${spanText(g.months)}`;
  if (g.level === 'Savings') return `${time}: auf Tagesgeld oder Festgeld lassen, damit es zum Termin sicher da ist`;
  if (g.level === null) return `${time}: Zeit genug zum Anlegen, sobald du eine Stufe hast`;
  return g.level === 'Cautious' ? `${time}: höchstens Stufe „Vorsichtig“` : `${time}: Stufe „${levelOf(g.level).label}“ passt`;
}

const MOODS = { Cheap: { word: 'Günstiger als üblich', icon: 'south_east' }, Usual: { word: 'Wie üblich', icon: 'east' }, Far: { word: 'Weit gelaufen', icon: 'north_east' } };
const PAGES: Partial<Record<MoneyKind, string>> = { Stocks: '/markt/aktien/prognose', Gold: '/markt/rohstoffe/prognose', Crypto: '/markt/krypto/prognose' };
export interface MarketRow { kind: MoneyKind; label: string; word: string; icon: string; text: string; page: string | null }

export function marketRow(m: MarketNote): MarketRow {
  const label = m.kind === 'Stocks' ? 'Aktien weltweit' : m.kind === 'Gold' ? 'Gold' : m.kind === 'Crypto' ? 'Bitcoin' : m.kind === 'Cash' ? 'Tagesgeld' : 'Anleihen';
  if (!m.mood) return { kind: m.kind, label, word: `${(m.rate ?? 0).toLocaleString('de-DE', { maximumFractionDigits: 1 })} %`, icon: 'percent', text: m.kind === 'Cash' ? 'Zins am Geldmarkt. Gute Tagesgeldkonten liegen in der Nähe, viele Girokonten zahlen nichts.' : 'Zins zehnjähriger deutscher Staatsanleihen. Steigt er, fallen die Kurse älterer Anleihen.', page: null };
  const [avg, high] = [m.toAverage ?? 0, m.fromHigh ?? 0];
  const place = `${percent(Math.abs(avg))} ${avg < 0 ? 'unter' : 'über'} dem Schnitt der letzten vier Jahre, ${high > -0.01 ? 'nahe am Höchststand' : `${percent(-high)} unter dem Höchststand`}.`;
  const sign = (v: number): string => `${v > 0 ? '+' : ''}${percent(v)}`;
  return { kind: m.kind, label, ...MOODS[m.mood], page: PAGES[m.kind] ?? null, text: `${place} ${m.year ? `In einem Jahr in acht von zehn Fällen zwischen ${sign(m.year.low)} und ${sign(m.year.high)}.` : 'Eine Spanne für ein Jahr ist hier nicht verlässlich genug.'}` };
}

export { euros, monthOf };
