import { CheckId, CheckQuestion, CheckReading, CheckWarning, CompanyCheck, CompanyNumbers, CompanyPeriod, NumbersState } from '../../core/api/equities-api';

interface Question { title: string; icon: string; words: [string, string, string]; ends: [string, string] }

export const QUESTIONS: Record<CheckId, Question> = {
  Growth: { title: 'Wächst es?', icon: 'trending_up', words: ['wächst kaum', 'wächst ordentlich', 'wächst stark'], ends: ['kaum', 'stark'] },
  Profit: { title: 'Verdient es gut?', icon: 'payments', words: ['verdient wenig', 'verdient ordentlich', 'verdient sehr gut'], ends: ['wenig', 'viel'] },
  Price: { title: 'Ist es teuer?', icon: 'sell', words: ['teuer', 'mittel', 'günstig'], ends: ['teuer', 'günstig'] },
  Solid: { title: 'Ist es solide?', icon: 'account_balance', words: ['angreifbar', 'ordentlich', 'solide'], ends: ['angreifbar', 'solide'] },
  Calm: { title: 'Wie stark schwankt es?', icon: 'show_chart', words: ['schwankt stark', 'schwankt normal', 'schwankt wenig'], ends: ['stark', 'wenig'] },
};

const number = (v: number, digits = 1) => v.toLocaleString('de-DE', { maximumFractionDigits: digits });
const percent = (v: number, digits = 0) => `${number(v, digits)}\u00a0%`;
const signed = (v: number) => (Math.round(v) > 0 ? '+' : '') + percent(v);

export function money(value: number, currency: string): string {
  return value.toLocaleString('de-DE', { style: 'currency', currency, notation: 'compact', minimumFractionDigits: 0, maximumFractionDigits: 1 });
}

/** Ab so vielen Jahren gelten die Schulden als nicht rückzahlbar; das Backend nennt 99, wenn kein Geld hereinkommt. */
const NEVER = 99;

const NO_NUMBERS: Record<NumbersState, string> = {
  Ready: 'Dazu hat das Unternehmen nichts Auswertbares gemeldet.',
  Loading: 'Die Zahlen werden gerade geladen.',
  NoContact: 'Dafür braucht die App einmal deine E-Mail-Adresse, siehe unten.',
  NotListed: 'Das Unternehmen meldet nicht an die US-Börsenaufsicht. Andere freie Quellen gibt es nicht.',
  Unreachable: 'Die US-Börsenaufsicht antwortet gerade nicht. Die App versucht es in ein paar Minuten wieder.',
};

function reason(q: CheckQuestion, state: NumbersState): string {
  switch (q.missing) {
    case 'Loss': return 'Das Unternehmen macht Verlust. Der Kurs lässt sich deshalb nicht am Gewinn messen.';
    case 'Bank': return 'Bei Banken und Versicherern gehören Schulden zum Geschäft, die üblichen Maße passen nicht.';
    case 'Shares': return 'Die gemeldete Zahl der Aktien passt nicht zum Kurs, etwa nach einem Aktiensplit. Eine Bewertung wäre geraten.';
    case 'NoPrice': return 'Für diese Aktie fehlt ein Kurs.';
    case 'NoPrices': return 'Noch zu wenige Tageskurse. Die App zeichnet sie ab jetzt auf, nach etwa drei Monaten reicht es.';
    case 'NoRate': return 'Für die Währung des Berichts fehlt ein Wechselkurs.';
    default: return NO_NUMBERS[state];
  }
}

function sentence(id: CheckId, of: (id: string) => number | undefined): string {
  const [revenue, profit, margin, net, roe, pe, debt, volatility, fall] = ['revenueGrowth', 'profitGrowth', 'operatingMargin', 'netMargin', 'roe', 'pe', 'debtYears', 'volatility', 'worstFall'].map(of);
  switch (id) {
    case 'Growth': return [revenue !== undefined && `Umsatz ${signed(revenue)} je Jahr`, profit !== undefined && `Gewinn ${signed(profit)} je Jahr`].filter(Boolean).join(', ') + '.';
    case 'Profit':
      if (margin !== undefined) return margin < 0 ? 'Das laufende Geschäft macht Verlust.' : `Von 100 Umsatz bleiben ${number(margin, 0)} im laufenden Geschäft.`;
      if (net !== undefined && roe === undefined) return `Von 100 Umsatz bleiben ${number(net, 0)} als Gewinn.`;
      return roe !== undefined ? `Auf 100 eigenes Geld kommen ${number(roe, 0)} Gewinn im Jahr.` : '';
    case 'Price': return pe !== undefined ? `Kostet ${number(pe, 0)} Jahresgewinne.` : '';
    case 'Solid':
      if (of('netCash') !== undefined) return 'Mehr Geld als Schulden.';
      if (debt === undefined) return '';
      return debt >= NEVER ? 'Es gibt Schulden, aber aus dem Geschäft kommt kein Geld herein.' : `Die Schulden wären in ${number(debt)} Jahren bezahlt, wenn alles Geld dorthin ginge.`;
    case 'Calm': return `Übliche Schwankung ${percent(volatility ?? 0)} im Jahr, größter Rückgang ${percent(Math.abs(fall ?? 0))}.`;
  }
}

/** `word`: Einordnung, `null` ohne Skala; `text`: der wichtigste Beleg oder der Grund, warum die Skala fehlt. */
export function answerOf(q: CheckQuestion, state: NumbersState): { word: string | null; text: string } {
  if (q.position === null) return { word: null, text: reason(q, state) };
  const of = (id: string) => q.readings.find((r) => r.id === id)?.value;
  const zone = q.position < 100 / 3 ? 0 : q.position < 200 / 3 ? 1 : 2;
  const word = q.id === 'Growth' && zone === 0 && (of('revenueGrowth') ?? 0) < 0 ? 'schrumpft' : q.id === 'Profit' && (of('operatingMargin') ?? 0) < 0 ? 'macht Verlust' : QUESTIONS[q.id].words[zone];
  return { word, text: sentence(q.id, of) };
}

/** Englischer Fachbegriff, deutsche Erklärung und Schreibweise je Messwert. */
const READINGS: Record<string, { term: string; about: string; text: (v: number, currency: string) => string }> = {
  revenueGrowth: { term: 'Revenue Growth', about: 'Umsatz je Jahr, über bis zu fünf Jahre', text: signed },
  profitGrowth: { term: 'Earnings Growth', about: 'Gewinn je Jahr, über bis zu fünf Jahre', text: signed },
  revenueLately: { term: 'Revenue YoY', about: 'Umsatz zuletzt gegenüber dem Vorjahr', text: signed },
  operatingMargin: { term: 'Operating Margin', about: 'Was vom Umsatz im laufenden Geschäft bleibt', text: (v) => percent(v, 1) },
  operatingMarginAverage: { term: 'Operating Margin, Ø 5 Jahre', about: 'Zum Vergleich: der Schnitt der letzten Jahre', text: (v) => percent(v, 1) },
  netMargin: { term: 'Net Margin', about: 'Was vom Umsatz als Gewinn bleibt', text: (v) => percent(v, 1) },
  grossToAssets: { term: 'Gross Profitability', about: 'Rohgewinn gemessen an allem, was die Firma besitzt', text: (v) => percent(v, 1) },
  fcfMargin: { term: 'Free Cash Flow Margin', about: 'Was vom Umsatz nach Investitionen als Geld übrig bleibt', text: (v) => percent(v, 1) },
  roe: { term: 'Return on Equity', about: 'Gewinn gemessen am eigenen Geld der Firma', text: (v) => percent(v, 1) },
  pe: { term: 'P/E Ratio', about: 'Kurs geteilt durch den Gewinn je Aktie (KGV)', text: (v) => number(v) },
  fcfYield: { term: 'Free Cash Flow Yield', about: 'Freier Geldzufluss gemessen am Börsenwert', text: (v) => percent(v, 1) },
  evEbit: { term: 'EV/EBIT', about: 'Börsenwert samt Schulden, geteilt durch den Betriebsgewinn', text: (v) => number(v) },
  ps: { term: 'P/S Ratio', about: 'Börsenwert geteilt durch den Umsatz', text: (v) => number(v) },
  pb: { term: 'P/B Ratio', about: 'Börsenwert geteilt durch das eigene Geld der Firma', text: (v) => number(v) },
  netCash: { term: 'Net Cash', about: 'Geld nach Abzug aller Schulden', text: money },
  debtYears: { term: 'Net Debt / Cash Flow', about: 'Jahre, bis die Schulden bezahlt wären', text: (v) => (v >= NEVER ? 'nie' : number(v)) },
  interestCover: { term: 'Interest Coverage', about: 'So oft deckt der Betriebsgewinn die Zinsen', text: (v) => number(v) },
  currentRatio: { term: 'Current Ratio', about: 'Schnell verfügbares Geld je 1 kurzfristiger Schuld', text: (v) => number(v, 2) },
  equityRatio: { term: 'Equity Ratio', about: 'Anteil des eigenen Geldes an allem Vermögen', text: (v) => percent(v, 1) },
  volatility: { term: 'Volatility', about: 'Übliche Schwankung im Jahr', text: (v) => percent(v) },
  worstFall: { term: 'Max. Drawdown', about: 'Größter Rückgang seit einem Hoch', text: (v) => percent(v) },
};

export function readingOf(r: CheckReading, currency: string): { term: string; about: string; value: string; counts: boolean } | null {
  const known = READINGS[r.id];
  return known ? { term: known.term, about: known.about, value: known.text(r.value, currency), counts: r.score !== null } : null;
}

export const WARNINGS: Record<CheckWarning, string> = {
  Accruals: 'Der Gewinn kommt nicht als Geld an: In den letzten drei Jahren floss deutlich weniger herein, als an Gewinn gemeldet wurde.',
  Dilution: 'Es werden immer mehr Aktien ausgegeben, zuletzt über 3 % im Jahr. Dein Anteil an der Firma schrumpft dadurch.',
  NegativeEquity: 'Die Schulden sind größer als der gesamte Besitz der Firma. Oft liegt das an Aktienrückkäufen, es bleibt ein Risiko.',
};

/** Alle Angaben in Prozent der Höhe des Schaubilds. */
export interface YearBar { label: string; value: string; bottom: number; height: number; negative: boolean }
export interface YearSeries { title: string; zero: number; bars: YearBar[] }

const free = (p: CompanyPeriod) => (p.operatingCash === null || p.capex === null ? null : p.operatingCash - p.capex);

export function yearSeries(n: CompanyNumbers): YearSeries[] {
  const periods = [...n.years.slice(-8).map((p) => ({ p, label: p.end.slice(0, 4) })), ...(n.latest && n.latest.quarters > 0 ? [{ p: n.latest, label: 'zuletzt' }] : [])];
  const of: [string, (p: CompanyPeriod) => number | null][] = [['Umsatz', (p) => p.revenue], ['Gewinn', (p) => p.netIncome], ['Freier Geldzufluss', free]];
  return of.flatMap(([title, read]) => {
    const known = periods.flatMap(({ p, label }) => { const v = read(p); return v === null ? [] : [{ label, v }]; });
    const [low, high] = [Math.min(0, ...known.map((k) => k.v)), Math.max(0, ...known.map((k) => k.v))];
    if (high === low) return [];
    const at = (v: number) => ((v - low) / (high - low)) * 100;
    return [{ title, zero: at(0), bars: known.map(({ label, v }) => ({ label, value: money(v, n.currency), bottom: Math.min(at(v), at(0)), height: Math.abs(at(v) - at(0)), negative: v < 0 })) }];
  });
}

/** Außerhalb dieser Spanne rechnet das Backend nicht. */
const [LEAST, MOST] = [-30, 60];
/** Ab so vielen Prozentpunkten Abstand ist es mehr als eine Unschärfe. */
const CLOSE = 5;

export function impliedOf(i: NonNullable<CompanyCheck['implied']>): { needs: string; past: string | null; verdict: string; bars: { label: string; text: string; width: number }[] } {
  const [g, past] = [i.growthPercent, i.pastPercent];
  const needs = g >= MOST ? `über ${percent(MOST)}` : g <= LEAST ? `unter ${percent(LEAST)}` : percent(g);
  const verdict = past === null ? 'Wie schnell es bisher wuchs, ist nicht bekannt.'
    : g > past + CLOSE ? 'Der Kurs setzt deutlich mehr voraus, als das Unternehmen zuletzt schaffte.'
    : g < past - CLOSE ? 'Der Kurs setzt weniger voraus, als das Unternehmen zuletzt schaffte.' : 'Der Kurs setzt etwa das bisherige Tempo voraus.';
  const top = Math.max(1, g, past ?? 0);
  const width = (v: number) => Math.max(0, (v / top) * 100);
  return {
    needs, past: past === null ? null : percent(past), verdict,
    bars: [{ label: 'Das verlangt der Kurs', text: needs, width: width(g) }, ...(past === null ? [] : [{ label: 'So wuchs der Umsatz zuletzt', text: percent(past), width: width(past) }])],
  };
}
