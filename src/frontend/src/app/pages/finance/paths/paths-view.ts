import { MixLevel, MixesView } from '../../../core/api/finance-api';
import { euros } from '../budget/budget-view';
import { Pace, about, valueAfter } from '../growth/growth-view';
import { LEVELS, levelOf } from '../investing/investing-view';

/** Vom zusätzlichen Einkommen bleibt so viel übrig; der Rest geht erfahrungsgemäß mit. */
export const KEPT = 0.5;
export type PathId = 'now' | 'save' | 'earn' | 'mix' | 'all';
export interface PathInput { start: number; monthly: number; level: MixLevel; save: number; earn: number; other: MixLevel; years: number }
export interface Path { id: PathId; icon: string; name: string; how: string; value: number; low: number; high: number; /** Mehr als „wie bisher“. */ gain: number; /** Breite im Balken in Prozent. */ width: number }

export function paceOf(mixes: MixesView, level: MixLevel): Pace {
  const { growth, swing } = mixes.mixes.find((m) => m.level === level)!;
  return { growth, swing, months: mixes.months };
}

/** Vorgabe für „anders anlegen“: eine Stufe weiter, von der höchsten eine zurück. */
export function nextLevel(level: MixLevel): MixLevel {
  const i = LEVELS.findIndex((l) => l.id === level);
  return (LEVELS[i + 1] ?? LEVELS[i - 1]).id;
}

/** Derselbe Anfang, verschiedene Wege. Alle Werte sind übliche Verläufe der Vergangenheit, keine Zusage. */
export function pathsOf(mixes: MixesView, x: PathInput): Path[] {
  const [base, other, months] = [paceOf(mixes, x.level), paceOf(mixes, x.other), x.years * 12];
  const make = (id: PathId, icon: string, name: string, how: string, pace: Pace, more: number) => {
    const at = (luck: -1 | 0 | 1) => valueAfter(pace, x.start, x.monthly + more, months, luck);
    return { id, icon, name, how, value: at(0), low: at(-1), high: at(1) };
  };
  const kept = x.earn * KEPT;
  const list = [
    make('now', 'trending_flat', 'Wie bisher', `${euros(x.monthly)} im Monat, Stufe „${levelOf(x.level).label}“`, base, 0),
    make('save', 'savings', 'Weniger ausgeben', `${euros(x.save)} im Monat mehr zurücklegen`, base, x.save),
    make('earn', 'work', 'Mehr verdienen', `${euros(x.earn)} netto mehr im Monat, die Hälfte davon bleibt`, base, kept),
    make('mix', 'donut_small', 'Anders anlegen', `Stufe „${levelOf(x.other).label}“ statt „${levelOf(x.level).label}“`, other, 0),
    make('all', 'rocket_launch', 'Alles zusammen', 'die drei Schritte gleichzeitig', other, x.save + kept),
  ];
  const most = Math.max(...list.map((p) => p.value), 1);
  return list.map((p) => ({ ...p, gain: about(p.value) - about(list[0].value), width: (p.value / most) * 100 }));
}

/** Was am meisten bringt, in einem Satz; `null`, wenn nichts davon etwas ändert. */
export function lesson(paths: Path[], years: number): string | null {
  const single = paths.filter((p) => p.id === 'save' || p.id === 'earn' || p.id === 'mix').sort((a, b) => b.gain - a.gain);
  const [best, next] = single;
  if (!best || best.gain <= 0) return null;
  const close = next.gain > 0.85 * best.gain;
  return `Über ${years} Jahre bringt ${close ? `„${best.name}“ und „${next.name}“ etwa gleich viel` : `„${best.name}“ am meisten`}${best.id === 'mix' ? ', dafür schwankt der Wert unterwegs stärker und kann auch darunter liegen' : ', und das hängt nicht von Kursen ab'}.`;
}

/** Was regelmäßige Ausgaben über Jahre kosten: ausgegeben und stattdessen angelegt. */
export function costOver(mixes: MixesView | null, level: MixLevel | null, monthly: number, once: number, years: number): { paid: number; grown: number | null } {
  const paid = once + monthly * years * 12;
  return { paid, grown: mixes && level ? valueAfter(paceOf(mixes, level), once, monthly, years * 12, 0) : null };
}
