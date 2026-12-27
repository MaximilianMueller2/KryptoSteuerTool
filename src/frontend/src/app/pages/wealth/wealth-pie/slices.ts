import { WealthClass, WealthPosition, WealthView } from '../../../core/api/wealth-api';

/** Ein Coin, eine Aktie, ein Fonds oder ein eigener Eintrag, über alle Konten zusammengefasst. */
export interface Holding { key: string; name: string; short: string; value: number; share: number }

/** So viele Teile bekommen eine eigene Farbe, der Rest wird „Übrige“. */
export const MAX_SLICES = 7;
const SHORT = 12;

/** Besitz mit bekanntem Wert, größter zuerst. Schulden sind kein Teil des Kreises. */
export function holdingsOf(view: WealthView, pick: WealthClass | 'all'): Holding[] {
  const merged = new Map<string, Holding>();
  for (const p of view.groups.filter((g) => g.class !== 'Debt' && (pick === 'all' || g.class === pick)).flatMap((g) => g.positions)) {
    if (p.valueEur === null || p.valueEur <= 0) continue;
    const key = keyOf(p);
    const known = merged.get(key);
    merged.set(key, known ? { ...known, value: known.value + p.valueEur } : { key, name: p.name, short: shortName(p), value: p.valueEur, share: 0 });
  }
  const all = [...merged.values()].sort((a, b) => b.value - a.value);
  const total = all.reduce((s, h) => s + h.value, 0);
  return all.map((h) => ({ ...h, share: (h.value / total) * 100 }));
}

export function split(all: Holding[]): { main: Holding[]; rest: Holding[] } {
  return { main: all.slice(0, MAX_SLICES), rest: all.slice(MAX_SLICES) };
}

/**
 * Verteilt die Farbplätze. Wer schon einen hatte, behält ihn, auch wenn sich mit den laufenden Kursen die Reihenfolge ändert
 * oder zwischendurch ein anderer Bereich gewählt war.
 */
export function assignSlots(keys: string[], before: ReadonlyMap<string, number>): Map<string, number> {
  const slots = new Map(before);
  const taken = new Set<number>();
  const open: string[] = [];
  for (const key of keys) {
    const slot = slots.get(key);
    if (slot === undefined || taken.has(slot)) open.push(key);
    else taken.add(slot);
  }
  const free = Array.from({ length: MAX_SLICES }, (_, i) => i).filter((i) => !taken.has(i));
  open.forEach((key, i) => slots.set(key, free[i]));
  return slots;
}

function keyOf(p: WealthPosition): string {
  return p.basis === 'Manual' ? `eigen:${p.possessionId ?? p.name}` : `${p.class}:${(p.symbol ?? p.assetId ?? p.name).toUpperCase()}`;
}

function shortName(p: WealthPosition): string {
  if (p.basis !== 'Manual' && p.symbol && (p.class === 'Crypto' || p.class === 'Cash')) return p.symbol;
  return p.name.length > SHORT ? `${p.name.slice(0, SHORT - 1).trimEnd()}…` : p.name;
}
