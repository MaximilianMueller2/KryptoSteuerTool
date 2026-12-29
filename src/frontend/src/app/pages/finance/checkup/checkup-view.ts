import { Check, CheckState, CheckTopic, CheckupView, CoverKind, MoneyKind } from '../../../core/api/finance-api';
import { KINDS } from '../balance/balance-sheet';
import { euros, monthOf, monthsText } from '../budget/budget-view';

export const COVERS: Record<CoverKind, string> = {
  Liability: 'Privathaftpflicht', Disability: 'Berufsunfähigkeit', TermLife: 'Risikoleben', Health: 'Krankenversicherung', Building: 'Wohngebäude', Car: 'Kfz-Haftpflicht', Household: 'Hausrat',
};

export const STATES: Record<CheckState, { word: string; icon: string; tone: 'ok' | 'warn' | '' }> = {
  Good: { word: 'In Ordnung', icon: 'check_circle', tone: 'ok' }, Open: { word: 'Noch offen', icon: 'help', tone: '' }, Watch: { word: 'Ansehen', icon: 'visibility', tone: 'warn' }, Urgent: { word: 'Zuerst angehen', icon: 'priority_high', tone: 'warn' },
};

/** `view`: wo es weitergeht. */
const QUESTIONS: Record<CheckTopic, { question: string; view: string }> = {
  Standing: { question: 'Wo stehe ich?', view: 'bilanz' }, Surplus: { question: 'Wie viel bleibt übrig?', view: 'ausgaben' }, Safety: { question: 'Bin ich gut abgesichert?', view: 'absichern' }, Goals: { question: 'Wo möchte ich hin?', view: 'ziele' },
  Investing: { question: 'Arbeitet mein Geld gut verteilt?', view: 'anlegen' }, Routine: { question: 'Läuft das Sparen von selbst?', view: 'ausgaben' }, Growth: { question: 'Komme ich schneller voran?', view: 'ausgaben' },
};

const share = (v: number | null): string => `${((v ?? 0) * 100).toLocaleString('de-DE', { maximumFractionDigits: 0 })} %`;
const list = (names: string[]): string => (names.length < 2 ? names.join('') : `${names.slice(0, -1).join(', ')} und ${names.at(-1)}`);

/** Ein Satz zum Stand, dahinter was hilft. */
export function textOf(c: Check): string {
  const [v, t] = [c.value ?? 0, c.target ?? 0];
  switch (c.reason) {
    case 'DebtsExceed': return `Deine Schulden sind ${euros(-v)} größer als dein Besitz. Jede Tilgung bringt dich näher an null.`;
    case 'NothingLeft': return c.topic === 'Routine' ? 'Erst muss im Monat etwas übrig bleiben.' : v > 0 ? `In einem üblichen Monat fehlen ${euros(v)}. Das ist der wichtigste Punkt: Alles Weitere braucht Geld, das übrig bleibt.` : 'In einem üblichen Monat bleibt nichts übrig. Alles Weitere braucht Geld, das übrig bleibt.';
    case 'BelowAgreement': return `Übrig bleiben ${share(v)} deines Einkommens, vorgenommen hast du dir ${share(t)}.`;
    case 'LowRate': return `Übrig bleiben ${share(v)} deines Einkommens. Ab ${share(t)} kommt spürbar etwas zusammen.`;
    case 'HighFixed': return `${share(v)} deines Einkommens gehen für feste Kosten weg. Bei Verträgen zu kürzen wirkt jeden Monat, ohne dass du verzichten musst.`;
    case 'NoCushion': return 'Deine Reserve reicht keinen Monat. Ein kleines Polster schützt davor, für eine Reparatur Schulden zu machen.';
    case 'DearDebt': return `„${c.name}“ kostet ${v.toLocaleString('de-DE')} % Zinsen, ${euros(t)} sind offen. Tilgen bringt sicher mehr als jede Geldanlage.`;
    case 'CoverMissing': return `Es fehlt: ${list(c.covers.map((k) => COVERS[k]))}. Ein einziger Schaden könnte sonst alles Ersparte kosten.`;
    case 'ReserveShort': return `Deine Reserve reicht ${monthsText(v)}, dein Ziel sind ${monthsText(t)}.`;
    case 'CoversOpen': return 'Ein paar kurze Fragen klären, ob dir eine wichtige Versicherung fehlt.';
    case 'NoGoals': return 'Mit einem Ziel siehst du, wie viel du im Monat brauchst und ob es reicht.';
    case 'GoalLate': return `„${c.name}“ ist bis zum Termin so nicht zu schaffen${c.value === null ? '' : `; nötig wären ${euros(v)} im Monat`}.`;
    case 'Lump': return `${share(v)} deines Geldes stecken allein in ${c.name}. Bricht das ein, trifft es dich hart.`;
    case 'Idle': return `${euros(v)} liegen über deiner Reserve auf dem Konto und verlieren mit der Zeit an Kaufkraft.`;
    case 'OffPlan': return `${KINDS[c.name as MoneyKind].label}: ${share(v)} statt ${share(t)}, wie es zu deiner Stufe passt. Neues Geld kann das ausgleichen.`;
    case 'NoProfile': return 'Fünf kurze Fragen zeigen, welche Aufteilung zu dir passt und wie viel davon wohin gehört.';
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
    case 'Safety': return `Deine Reserve reicht ${monthsText(v)}, und das Wichtigste ist versichert.`;
    case 'Goals': return v === 1 ? 'Dein Ziel ist zu schaffen.' : `Deine ${v} Ziele sind zu schaffen.`;
    case 'Investing': return 'Es liegt nicht zu viel an einer Stelle und nicht zu viel herum.';
    case 'Routine': return v === 0 ? 'Du sparst schon am Tag des Gehalts.' : `Du sparst meist ${v === 1 ? 'einen Tag' : `${v} Tage`} nach dem Gehalt.`;
    case 'Growth': return v > 0.005 ? `Dein Einkommen lag zuletzt ${share(v)} höher als im halben Jahr davor.` : 'Einkommen und Ausgaben entwickeln sich ausgeglichen.';
  }
}

export interface CheckRow { topic: CheckTopic; question: string; view: string; state: CheckState; word: string; icon: string; tone: 'ok' | 'warn' | ''; text: string }

export const rowOf = (c: Check): CheckRow => ({ topic: c.topic, ...QUESTIONS[c.topic], state: c.state, ...STATES[c.state], text: textOf(c) });

/** Alle Fragen der Reihe nach und davon die nächsten Schritte. */
export function rowsOf(view: CheckupView): { all: CheckRow[]; next: CheckRow[]; good: number } {
  const all = view.checks.map(rowOf);
  return { all, next: view.next.map((t) => all.find((r) => r.topic === t)!), good: all.filter((r) => r.state === 'Good').length };
}
