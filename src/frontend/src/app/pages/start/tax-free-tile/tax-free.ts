import { Holding } from '../../../core/api/models';
import { formatEur } from '../../../core/charts/scales';
import { HoldingGroup, holdingGroups } from '../../wealth/holdings-table/holding-groups';

/** So viele Coins stehen einzeln da, die wertvollsten zuerst; Reste unter einem Prozent nur als „weitere“. */
export const MAX_COINS = 5;

export interface TaxFree {
  /** Anteil am Wert aller Coins mit Kurs und ohne offene Punkte; `null` ohne Kurse. */
  percent: number | null;
  coins: HoldingGroup[]; more: number;
  /** Coins mit ungeklärten Punkten; sie zählen nicht mit, weil ihre Menge falsch sein kann. */
  open: HoldingGroup[];
  /** Was als Nächstes steuerfrei wird. */
  next: { asset: string; day: string; all: boolean } | null;
}

const dayOf = (iso: string): string => new Date(iso).toLocaleDateString('de-DE', { day: '2-digit', month: '2-digit', year: 'numeric' });
const formatQuantity = (n: number): string => n.toLocaleString('de-DE', { maximumFractionDigits: 8 });

/** Einzelheiten zu einem Coin; sie stehen nur da, wenn es so wenige Coins gibt, dass Platz dafür ist. */
export function detailsOf(g: HoldingGroup, now: number): { label: string; value: string }[] {
  const days = g.parts.filter((h) => h.quantity > 0);
  const next = days.map((h) => h.nextTaxFreeFrom).filter((d) => Date.parse(d) > now).sort()[0];
  const last = days.map((h) => h.allTaxFreeFrom).sort().at(-1);
  const free = days.reduce((s, h) => s + h.taxFreeQuantity, 0);
  return [
    { label: 'Bestand', value: `${formatQuantity(g.quantity)}${g.valueEur === null ? '' : `, ${formatEur(g.valueEur)}`}` },
    { label: 'Länger als ein Jahr', value: formatQuantity(free) },
    ...(next ? [{ label: 'Nächster Teil ab', value: dayOf(next) }] : []),
    ...(last && Date.parse(last) > now ? [{ label: 'Alles ab', value: dayOf(last) }] : []),
  ];
}

/** Steuerfreier Anteil über alle Coins; `null` ohne Bestand. */
export function taxFree(holdings: Holding[], prices: Record<string, number> | null, now: number): TaxFree | null {
  const groups = holdingGroups(holdings, prices);
  if (groups.length === 0) return null;
  const known = groups.filter((g) => !g.open && g.valueEur !== null);
  const totalEur = known.reduce((s, g) => s + g.valueEur!, 0);
  const freeEur = known.reduce((s, g) => s + (g.valueEur! * g.freePercent) / 100, 0);
  const sure = groups.filter((g) => !g.open && g.quantity > 0);
  const listed = sure.filter((g) => totalEur === 0 || (g.valueEur !== null && g.valueEur >= totalEur / 100)).slice(0, MAX_COINS);
  const coming = sure.flatMap((g) => g.parts.filter((h) => h.quantity > 0).flatMap((h) => [h.nextTaxFreeFrom, h.allTaxFreeFrom].filter((d) => Date.parse(d) > now).map((day) => ({ asset: g.asset, day, all: day === g.parts.map((p) => p.allTaxFreeFrom).sort().at(-1) }))));
  return {
    percent: totalEur > 0 ? (freeEur / totalEur) * 100 : null,
    coins: listed, more: sure.length - listed.length, open: groups.filter((g) => g.open),
    next: coming.sort((a, b) => a.day.localeCompare(b.day))[0] ?? null,
  };
}
