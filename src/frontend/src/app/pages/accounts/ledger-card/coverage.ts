import { AccountLedgerStatus } from '../../../core/api/models';

/** Abschnitt des Zeitstrahls: `covered` = Buchungen vollständig, `gap` = hier fehlt etwas, `open` = seit der letzten Datei noch nichts geladen. */
export interface CoveragePart {
  kind: 'covered' | 'gap' | 'open';
  /** Anteil an der Breite in Prozent. */
  percent: number;
}

export interface Coverage {
  from: string;
  parts: CoveragePart[];
}

/** So breit ist der Abschnitt „davor fehlt etwas“; wie lang diese Zeit war, weiß die App nicht. */
const BEFORE = 8;

/** Zeitstrahl eines Kontos von der ersten Buchung bis heute; `null` ohne Buchungen. */
export function coverage(s: AccountLedgerStatus, now: number): Coverage | null {
  const from = s.historyMissingBeforeUtc ?? s.firstTransactionUtc;
  if (!from || !s.completeUntilUtc) return null;
  const start = Date.parse(from);
  const known = Math.min(now, Math.max(Date.parse(s.completeUntilUtc), Date.parse(s.lastTransactionUtc ?? s.completeUntilUtc)));
  const total = now - start;
  if (total <= 0) return { from, parts: [{ kind: 'covered', percent: 100 }] };

  const room = s.historyMissingBeforeUtc ? 100 - BEFORE : 100;
  const parts: CoveragePart[] = s.historyMissingBeforeUtc ? [{ kind: 'gap', percent: BEFORE }] : [];
  let at = start;
  const until = (end: number, kind: CoveragePart['kind']) => {
    const to = Math.min(end, now);
    if (to <= at) return;
    parts.push({ kind, percent: ((to - at) / total) * room });
    at = to;
  };
  for (const gap of [...s.gaps].sort((a, b) => Date.parse(a.fromUtc) - Date.parse(b.fromUtc))) {
    until(Date.parse(gap.fromUtc), 'covered');
    until(Date.parse(gap.toUtc), 'gap');
  }
  until(known, 'covered');
  until(now, 'open');
  return { from, parts };
}
