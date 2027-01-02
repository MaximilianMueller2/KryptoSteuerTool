import { Params } from '@angular/router';
import { Check, CheckState, CheckTopic, CheckupView } from '../../../core/api/finance-api';
import { euros, monthOf, monthsText } from '../budget/budget-view';

/** Ein Wort je Stand; die Farbe wiederholt nur, was es sagt. */
const STATES: Record<CheckState, { word: string; tone: 'ok' | 'warn' | '' }> = {
  Good: { word: 'In Ordnung', tone: 'ok' }, Open: { word: 'Noch offen', tone: '' }, Watch: { word: 'Ausbaufähig', tone: 'warn' }, Urgent: { word: 'Zuerst angehen', tone: 'warn' },
};

/** `path` und `view`: wo es weitergeht. */
const QUESTIONS: Record<CheckTopic, { question: string; /** Ohne Angabe im Finanzplan. */ path?: string; view?: string }> = {
  Standing: { question: 'Wo stehe ich?', path: '/cockpit' }, Surplus: { question: 'Wie viel bleibt übrig?', view: 'sparen' }, Safety: { question: 'Reicht meine Reserve?', view: 'ziele' }, Goals: { question: 'Wo möchte ich hin?', view: 'ziele' },
  Routine: { question: 'Läuft das Sparen von selbst?', view: 'sparrate' }, Growth: { question: 'Wie entwickelt sich mein Einkommen?', view: 'ausgaben' },
};

const share = (v: number | null): string => `${((v ?? 0) * 100).toLocaleString('de-DE', { maximumFractionDigits: 0 })} %`;

/** Ein Satz zum Stand, dahinter was hilft. */
export function textOf(c: Check): string {
  const [v, t] = [c.value ?? 0, c.target ?? 0];
  switch (c.reason) {
    case 'DebtsExceed': return `Deine Schulden sind ${euros(-v)} größer als dein Besitz. Jede Tilgung bringt dich näher an null.`;
    case 'NothingLeft': return c.topic === 'Routine' ? 'Erst muss im Monat etwas übrig bleiben.' : v > 0 ? `In einem üblichen Monat fehlen ${euros(v)}. Das ist der wichtigste Punkt: Alles Weitere braucht Geld, das übrig bleibt.` : 'In einem üblichen Monat bleibt nichts übrig. Alles Weitere braucht Geld, das übrig bleibt.';
    case 'BelowAgreement': return `Übrig bleiben ${share(v)} deines Einkommens, dein Sparziel sind ${share(t)}.`;
    case 'FromSavings': return `Du legst regelmäßig ${euros(t)} im Monat zurück, ${v > 0 ? `übrig bleiben im Schnitt aber nur ${euros(v)}. Der Rest` : 'im Schnitt bleibt aber nichts übrig. Es'} kommt aus Geld, das schon da war.`;
    case 'LowRate': return `Übrig bleiben ${share(v)} deines Einkommens. Bis deine Reserve voll ist, dauert es damit noch etwa ${monthsText(t)}. Unter „Wo kann ich weniger ausgeben?“ siehst du, was sich daran ändern ließe.`;
    case 'HighFixed': return `${share(v)} deines Einkommens gehen für feste Kosten weg, und deine Reserve ist noch nicht voll. Fällt Einkommen aus, lässt sich daran wenig kürzen. Bei Verträgen zu kürzen wirkt jeden Monat, ohne dass du verzichten musst.`;
    case 'NoCushion': return 'Deine Reserve reicht keinen Monat. Ein kleines Polster schützt davor, für eine Reparatur Schulden zu machen.';
    case 'DearDebt': return `„${c.name}“ kostet ${v.toLocaleString('de-DE')} % Zinsen, ${euros(t)} sind offen. Jeder zusätzlich getilgte Euro spart dir diese Zinsen.`;
    case 'ReserveShort': return `Deine Reserve reicht ${monthsText(v)}, dein Ziel sind ${monthsText(t)}.`;
    case 'NoGoals': return 'Mit einem Ziel siehst du, wie viel du im Monat brauchst und ob es reicht.';
    case 'GoalLate': return `„${c.name}“ ist bis zum Termin so nicht zu schaffen${c.value === null ? '' : `; nötig wären ${euros(v)} im Monat`}.`;
    case 'NoRoutine': return 'Auf deinem Konto ist kein regelmäßiges Sparen zu sehen. Ein Dauerauftrag gleich nach dem Gehalt nimmt dir die Entscheidung ab.';
    case 'SavesLate': return `Du sparst meist ${v} Tage nach dem Gehalt. Gleich nach dem Eingang bleibt erfahrungsgemäß mehr übrig.`;
    case 'Creep': return `Dein Einkommen ist um ${euros(v)} gestiegen, deine Ausgaben um ${euros(t)}. Vom Mehr landet wenig bei dir.`;
    case 'IncomeBehind': return 'Dein Einkommen wächst langsamer als die Preise. Du kannst dir davon etwas weniger leisten als vor einem halben Jahr.';
    case 'NotKnown': return unknown(c);
    case 'Fine': return fine(c, v);
  }
}

function unknown(c: Check): string {
  if (c.readyFrom) return `Dafür fehlen noch Monate mit Bankumsätzen, voraussichtlich ab ${monthOf(c.readyFrom)}.`;
  return c.topic === 'Growth' ? 'Das zeigt sich, sobald ein Jahr mit Bankumsätzen da ist.' : c.topic === 'Standing' ? 'Es ist noch nichts eingetragen oder abgerufen.' : 'Dein Guthaben ist gerade nicht bekannt.';
}

function fine(c: Check, v: number): string {
  switch (c.topic) {
    case 'Standing': return `Dir gehören nach Abzug aller Schulden ${euros(v)}.`;
    case 'Surplus': return `${euros(v)} im Monat bleiben frei.`;
    case 'Safety': return `Deine Reserve reicht ${monthsText(v)}.`;
    case 'Goals': return v === 1 ? 'Dein Ziel ist zu schaffen.' : `Deine ${v} Ziele sind zu schaffen.`;
    case 'Routine': return v === 0 ? 'Du sparst schon am Tag des Gehalts.' : `Du sparst meist ${v === 1 ? 'einen Tag' : `${v} Tage`} nach dem Gehalt.`;
    case 'Growth': return v > 0.005 ? `Dein Einkommen lag zuletzt ${share(v)} höher als im halben Jahr davor.` : 'Einkommen und Ausgaben entwickeln sich ausgeglichen.';
  }
}

export interface CheckRow { topic: CheckTopic; question: string; path: string; query: Params; state: CheckState; word: string; tone: 'ok' | 'warn' | ''; text: string }

export const rowOf = (c: Check): CheckRow => {
  const { question, path, view } = QUESTIONS[c.topic];
  return { topic: c.topic, question: c.reason === 'DearDebt' ? 'Was kosten meine Schulden?' : question, path: path ?? '/finanzplan', query: view ? { ansicht: view } : {}, state: c.state, ...STATES[c.state], text: textOf(c) };
};

/** Alle Fragen der Reihe nach und davon die nächsten Schritte. */
export function rowsOf(view: CheckupView): { all: CheckRow[]; next: CheckRow[]; good: number } {
  const all = view.checks.map(rowOf);
  return { all, next: view.next.map((t) => all.find((r) => r.topic === t)!), good: all.filter((r) => r.state === 'Good').length };
}
