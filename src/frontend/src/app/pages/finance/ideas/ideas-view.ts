import { AcceptedIdea, Idea, IdeaKind } from '../../../core/api/finance-api';
import { formatEur } from '../../../core/charts/scales';

/** Link mit Beschriftung; `fragment` ist ein Abschnitt der Zielseite. */
export interface IdeaLink { label: string; path: string; view?: string; fragment?: string }
export interface IdeaText {
  icon: string; title: string;
  /** Betrag rechts und wofür er steht. */
  value: string; unit: string;
  fact: string; advice: string;
  /** Stellt den Betrag in Frage und bleibt sichtbar. */
  caution: string | null;
  link: IdeaLink | null;
}

/** Vorschläge, deren Wirkung sich an späteren Zahlungen ablesen lässt. */
const MEASURED: IdeaKind[] = ['Subscription', 'Compare', 'BankFees', 'TradingFees', 'Funding'];
export const isMeasured = (kind: IdeaKind): boolean => MEASURED.includes(kind);

const CONTRACTS: IdeaLink = { label: 'Regelmäßige Zahlungen', path: '/finanzplan', view: 'regelmaessig' };
const STOCK: IdeaLink = { label: 'Bestand mit Haltefristen', path: '/cockpit', fragment: 'bestand' };
const FINDER: IdeaLink = { label: 'Gebühren im Börsen-Finder vergleichen', path: '/konten/finden' };
const NO_ADVICE = 'Das ist ein Hinweis, keine Empfehlung zu verkaufen. Im Zweifel hilft eine Steuerberatung.';
const OPEN_POINTS = 'Vorläufig: Beim Prüfen deiner Krypto-Buchungen sind noch Punkte offen, der Gewinn kann sich ändern.';

const TITLES: Record<IdeaKind, (name: string) => string> = {
  Subscription: (n) => `Brauchst du ${n} noch?`,
  Compare: (n) => `${n} vergleichen`,
  BankFees: () => 'Gebühren und Zinsen deiner Bank',
  TradingFees: (n) => `Handelsgebühren bei ${n}`,
  Funding: (n) => `Funding bei ${n}`,
  TaxAllowance: () => 'Freistellungsauftrag prüfen',
  LossSale: () => 'Verluste mit Gewinnen verrechnen',
  FreeLimit: () => 'Freigrenze ausnutzen',
};
export const titleOf = (i: Pick<Idea, 'kind' | 'name'>): string => TITLES[i.kind](i.name || 'diesem Konto');

/** Angenommen ist die Frage beantwortet; dann genügt der Name. */
export const acceptedTitle = (a: AcceptedIdea): string => ((a.kind === 'Subscription' || a.kind === 'Compare') && a.name) || titleOf(a);

/** @param exchange Das Konto liegt bei einer Börse, nicht bei einem Broker. */
export function textOf(i: Idea, exchange = false): IdeaText {
  const eur = (v: number | null) => formatEur(v ?? 0);
  // Aufgerundet wäre die Freigrenze schon gerissen.
  const below = (v: number | null) => eur(Math.floor(v ?? 0));
  const base = { title: titleOf(i), caution: null, link: null };
  switch (i.kind) {
    case 'Subscription':
      return { ...base, icon: 'subscriptions', value: eur(i.amount), unit: 'im Jahr', link: CONTRACTS, fact: `So viel sparst du im Jahr, wenn du darauf verzichtest.`, advice: 'Kündigen musst du selbst beim Anbieter. Bleibt die Abbuchung aus, zählt die App das als gespart.' };
    case 'Compare':
      return { ...base, icon: 'compare_arrows', value: eur(i.amount), unit: 'kostet es im Jahr', link: CONTRACTS, fact: 'Läuft seit mehr als einem Jahr zu diesem Preis oder ähnlich.', advice: 'Preise anderer Anbieter kennt die App nicht. Ob sich ein Wechsel lohnt, zeigt erst ein Vergleich; prüfe vorher Leistung, Laufzeit und Kündigungsfrist.' };
    case 'BankFees':
      return { ...base, icon: 'account_balance', value: eur(i.amount), unit: 'in zwölf Monaten', fact: 'Kontoführung, Karten oder Zinsen für überzogenes Guthaben, erkannt am Verwendungszweck.', advice: 'Frag deine Bank nach einem Konto ohne diese Gebühren oder vergleiche. Zinsen fürs Überziehen fallen weg, sobald das Konto im Plus bleibt.' };
    case 'TradingFees':
      return { ...base, icon: 'receipt_long', value: eur(i.amount), unit: 'in zwölf Monaten', link: exchange ? FINDER : null, fact: `${i.count === 1 ? 'Eine Gebühr' : `${i.count} Gebühren, im Schnitt ${eur(i.amount / (i.count || 1))}`}.`, advice: 'Kostet jeder Auftrag einen festen Betrag, sind wenige größere Käufe günstiger als viele kleine. Wird ein Prozentsatz berechnet, kostet eine Limit-Order oft weniger als ein sofortiger Kauf.' };
    case 'Funding':
      return { ...base, icon: 'schedule', value: eur(i.amount), unit: 'in zwölf Monaten', link: exchange ? FINDER : null, fact: 'Unterm Strich bezahlt; was du an Funding erhalten hast, ist abgezogen.', advice: 'Funding fällt an, solange ein Future offen ist, und richtet sich nach der ganzen Position samt Hebel. Kürzer halten oder kleiner handeln senkt es.' };
    case 'TaxAllowance':
      return { ...base, icon: 'savings', value: `bis ${eur(i.gain)}`, unit: 'zurück', link: { label: 'Zur Steuererklärung', path: '/steuererklaerung' }, fact: `${i.year} wurden ${eur(i.amount)} Steuern einbehalten${i.name ? ` (${i.name})` : ''}.`, advice: 'Bis 1.000 € Kapitalerträge im Jahr sind steuerfrei (Sparer-Pauschbetrag, § 20 Abs. 9 EStG), wenn ein Freistellungsauftrag vorliegt. Schon Einbehaltenes holst du mit der Anlage KAP zurück, soweit der Betrag nicht woanders verbraucht ist.' };
    case 'LossSale':
      return { ...base, icon: 'balance', value: `bis ${eur(i.part)}`, unit: 'weniger Gewinn', link: STOCK, caution: i.uncertain ? OPEN_POINTS : null, fact: `Dein Gewinn aus privaten Verkäufen liegt ${i.year} bei ${eur(i.amount)} und ist damit steuerpflichtig. In deinem Bestand stecken Verluste, die ihn mindern, wenn du sie bis zum 31.12. realisierst.`, advice: `Es zählen nur Coins innerhalb der Haltefrist, je Konto die ältesten zuerst. Bleibt der Gewinn danach unter der Freigrenze, ist er ganz steuerfrei. ${NO_ADVICE}` };
    case 'FreeLimit':
      return { ...base, icon: 'event_available', value: `bis ${below(i.part)}`, unit: 'steuerfrei', link: STOCK, caution: i.uncertain ? OPEN_POINTS : null, fact: `${i.year} kannst du noch ${below(i.amount)} Gewinn aus privaten Verkäufen steuerfrei mitnehmen; so viel davon steckt in deinem Bestand.`, advice: `Die Freigrenze gilt nur, solange der Gewinn im Jahr darunter bleibt; wird sie erreicht, ist alles steuerpflichtig. Andere private Verkäufe wie Gold zählen mit. Nach der Haltefrist wäre der Verkauf ohnehin steuerfrei. ${NO_ADVICE}` };
  }
}

const DAY_MS = 86_400_000;
const date = (day: string) => new Intl.DateTimeFormat('de-DE', { day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'UTC' }).format(new Date(day));

export function outcomeOf(a: AcceptedIdea): string {
  switch (a.outcome) {
    case 'Saved': return `${formatEur(a.saved ?? 0)} gespart seit dem ${date(a.on)}`;
    case 'Unchanged': return `Seit dem ${date(a.on)} noch nichts gespart`;
    case 'TooEarly': return `Messbar ab dem ${date(new Date(Date.parse(a.on) + 90 * DAY_MS).toISOString().slice(0, 10))}`;
    case 'Unknown': return 'Nicht messbar, die Zahlungen dazu fehlen gerade';
    case 'Done': return `Erledigt am ${date(a.on)}`;
  }
}
