import { Holding } from '../../../core/api/models';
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
