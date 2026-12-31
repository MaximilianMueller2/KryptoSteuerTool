import { Idea, IdeaKind, ProofShop } from '../../../core/api/finance-api';
import { formatEur } from '../../../core/charts/scales';

const month = (style: 'short' | 'long') => new Intl.DateTimeFormat('de-DE', { month: style, year: style === 'long' ? 'numeric' : undefined, timeZone: 'UTC' });
const [short, long] = [month('short'), month('long')];
const day = new Intl.DateTimeFormat('de-DE', { day: '2-digit', month: '2-digit', year: '2-digit', timeZone: 'UTC' });
const dateOf = (iso: string) => new Date(`${iso}T00:00:00Z`);

export interface ProofBar { key: string; label: string; height: number; marked: boolean; text: string }
export interface ProofRow { name: string; value: string; change: string | null; payments: { day: string; amount: string }[]; more: number }
export interface ProofView {
  bars: ProofBar[];
  /** Zwei Zahlen zum Vergleichen, die frühere zuerst; leer, wo es nichts zu vergleichen gibt. */
  compare: { label: string; value: string; marked: boolean }[];
  title: string; rows: ProofRow[]; rest: string | null;
}

const TITLES: Partial<Record<IdeaKind, string>> = { Rise: 'Hier kam mehr zusammen', Cheaper: 'Das kam in den teureren Monaten dazu', TradingFees: 'Die Tage mit den höchsten Gebühren', Funding: 'Die teuersten Tage' };
/** Bei einem einzigen Laden steht sein Name schon in der Überschrift des Vorschlags. */
const ALONE: IdeaKind[] = ['Subscription', 'Compare', 'BankFees', 'TradingFees', 'Funding'];

function rowOf(s: ProofShop, alone: boolean): ProofRow {
  const compared = s.before !== null;
  return {
    name: alone ? '' : s.name ?? 'Ohne Namen', value: `${formatEur(s.now)} im Monat`,
    change: !compared ? null : s.before! < 1 ? 'vorher nichts' : `vorher ${formatEur(s.before!)}`,
    payments: s.payments.map((p) => ({ day: day.format(dateOf(p.day)), amount: formatEur(p.amount) })), more: s.count - s.payments.length,
  };
}

/** `null`, wenn die App keine einzelnen Zahlungen dazu kennt. */
export function proofOf(i: Idea): ProofView | null {
  const p = i.proof;
  if (!p?.shops.length) return null;
  const most = Math.max(1, ...p.months.map((m) => m.spent));
  // Dieselben üblichen Monate wie im Satz darüber, keine zweite Rechnung.
  const [high, low] = [formatEur(i.amount / 12), formatEur((i.amount - (i.gain ?? 0)) / 12)];
  const pair = i.kind === 'Rise' ? [{ label: 'Davor üblich', value: low, marked: false }, { label: 'Letzte drei Monate', value: high, marked: true }]
    : i.kind === 'Cheaper' ? [{ label: 'Üblicher Monat', value: high, marked: false }, { label: 'Günstige Monate, höchstens', value: low, marked: true }] : [];
  const alone = ALONE.includes(i.kind) && p.shops.length === 1;
  return {
    bars: p.months.filter((m) => m.spent > 0).length < 2 ? [] : p.months.map((m) => ({ key: m.month, label: short.format(dateOf(m.month)).slice(0, 3), height: (Math.max(0, m.spent) / most) * 100, marked: m.marked, text: `${long.format(dateOf(m.month))}: ${formatEur(m.spent)}` })),
    compare: pair, title: TITLES[i.kind] ?? 'Diese Zahlungen stecken dahinter', rows: p.shops.map((s) => rowOf(s, alone)),
    rest: p.more > 0 ? `Dazu ${p.more === 1 ? 'ein weiterer Laden' : `${p.more} weitere Läden`} mit kleineren Beträgen.` : null,
  };
}
