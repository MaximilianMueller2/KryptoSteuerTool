import { PaymentCategory, SpendingMonth, SpendingView } from '../../../core/api/finance-api';
import { CATEGORIES, NOT_SPENT, totalOf } from '../spending-view';

/** Feste Farbe je Gruppe, damit sie in jedem Monat gleich aussieht. Mehr als fünf ließen sich nicht unterscheiden; einzeln stehen die Kategorien in der Liste. */
const GROUPS: { id: string; label: string; color: string; of: PaymentCategory[] }[] = [
  { id: 'home', label: 'Wohnen', color: 'var(--ks-c1)', of: ['Housing'] },
  { id: 'food', label: 'Lebensmittel und Essen gehen', color: 'var(--ks-c2)', of: ['Groceries', 'EatingOut'] },
  { id: 'moving', label: 'Auto, Verkehr und Reisen', color: 'var(--ks-c4)', of: ['Transport', 'Travel'] },
  { id: 'fun', label: 'Einkaufen, Freizeit, Apps', color: 'var(--ks-c5)', of: ['Shopping', 'Leisure', 'Digital'] },
];
const UNKNOWN: (typeof GROUPS)[number] = { id: 'unknown', label: 'Nicht zugeordnet', color: 'color-mix(in srgb, var(--mat-sys-outline) 45%, var(--mat-sys-surface-container))', of: ['Unknown'] };
const REST = { id: 'rest', label: 'Übriges', color: 'var(--mat-sys-outline)', of: CATEGORIES.map((c) => c.id).filter((c) => c !== 'Unknown' && !NOT_SPENT.includes(c) && !GROUPS.some((g) => g.of.includes(c))) };

export interface Share { id: string; label: string; color: string; value: number; /** Anteil an der Bezugsgröße, 0,2 = 20 %. */ share: number }
export interface Shares {
  /** Bezug: Einkommen, sonst die Ausgaben. */ ofIncome: boolean; base: number; parts: Share[]; /** Anteil der Ausgaben am Einkommen. */ spent: number;
  /** So viel wurde über das Einkommen hinaus zur Seite gelegt. */ fromBefore: number;
  /** Anteil einer Kategorie. */ of: (id: PaymentCategory) => number;
  /** Volle Monate, aus denen gerechnet ist, wenn es weniger sind als gewählt. */ months: number;
}

/** Wohin das Einkommen ging. Es zählen nur Monate mit bekanntem Einkommen; gibt es keinen, stehen die Anteile an den Ausgaben. */
export function sharesOf(view: SpendingView, chosen: SpendingMonth[]): Shares | null {
  const incomes = new Map((view.saving?.months ?? []).filter((m) => m.income > 0).map((m) => [m.month, m.income]));
  const now = view.saving?.now?.end;
  // Der laufende Monat hat noch nicht alles ausgegeben und verfälschte jeden Schnitt.
  if (now && chosen.length === 1) incomes.set(now.month, now.income);
  const known = chosen.filter((m) => incomes.has(m.month));
  const months = known.length ? known : chosen;
  const sum = (value: (m: SpendingMonth) => number) => months.reduce((s, m) => s + value(m), 0);
  const [spent, income] = [sum(totalOf), known.reduce((s, m) => s + incomes.get(m.month)!, 0)];
  const base = income || spent;
  if (base <= 0) return null;
  const saved = known.length ? Math.max(0, sum((m) => m.saved ?? 0)) : 0;
  const running = known.length === 1 && known[0].month === now?.month;
  const parts = [
    ...[...GROUPS, REST, UNKNOWN].map((g) => ({ ...g, value: sum((m) => g.of.reduce((s, c) => s + (m.spent[c] ?? 0), 0)) })),
    { id: 'saved', label: 'Zur Seite gelegt', color: 'var(--ks-c3)', value: saved },
    { id: 'left', label: running ? 'Noch nicht ausgegeben' : 'Auf dem Konto geblieben', color: 'color-mix(in srgb, var(--ks-c3) 40%, var(--mat-sys-surface-container))', value: known.length ? income - spent - saved : 0 },
  ].filter((p) => p.value > 0).map(({ id, label, color, value }) => ({ id, label, color, value, share: value / base }));
  return { ofIncome: known.length > 0, base, parts, spent: spent / base, fromBefore: known.length ? Math.max(0, saved - Math.max(0, income - spent)) : 0, of: (id) => sum((m) => m.spent[id] ?? 0) / base, months: months.length };
}

/** „12 %“; Kleines verschwindet nicht als „0 %“. */
export const shareText = (v: number): string => (v > 0 && v < 0.01 ? 'unter 1 %' : `${(Math.round(v * 100) || 0).toString().replace('-', '−')} %`);
