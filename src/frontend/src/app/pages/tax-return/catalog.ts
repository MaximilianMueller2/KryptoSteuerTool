import { ReturnArea, ReturnInputs, WageField } from '../../core/api/models';

export type InputKey = Exclude<keyof ReturnInputs, 'commuteByCar' | 'monthsWithoutJob' | 'answers' | 'progress' | 'otherIncomeKinds'>;

export interface InputField {
  key: InputKey;
  label: string;
  hint?: string;
  /** Ganze Zahl (Tage, Kilometer) statt Eurobetrag. */
  unit?: 'Tage' | 'km';
  signed?: boolean;
}

export interface InputGroup {
  area: ReturnArea;
  title: string;
  lead: string;
  fields: InputField[];
}

export const AREAS: Record<ReturnArea, { title: string; icon: string }> = {
  CryptoSpot: { title: 'Krypto: Käufe und Verkäufe', icon: 'currency_bitcoin' },
  Futures: { title: 'Krypto-Futures', icon: 'candlestick_chart' },
  CryptoIncome: { title: 'Staking, Lending, Boni', icon: 'savings' },
  Securities: { title: 'Aktien und ETF', icon: 'show_chart' },
  Employment: { title: 'Job', icon: 'work' },
  Expenses: { title: 'Private Ausgaben', icon: 'receipt' },
};

/** Reihenfolge der Bereiche auf der Seite. */
export const AREA_ORDER = Object.keys(AREAS) as ReturnArea[];

export const GROUPS: InputGroup[] = [
  {
    area: 'Employment',
    title: 'Lohn, Steuern und Versicherungen',
    lead: 'Füllt sich aus deinen Belegen. Ohne Upload: Die Nummern stehen links auf der Lohnsteuerbescheinigung.',
    fields: [
      { key: 'grossWage', label: 'Bruttolohn', hint: 'Nr. 3' },
      { key: 'wageTax', label: 'Lohnsteuer', hint: 'Nr. 4' },
      { key: 'wageSoli', label: 'Solidaritätszuschlag', hint: 'Nr. 5' },
      { key: 'wageChurchTax', label: 'Kirchensteuer', hint: 'Nr. 6' },
      { key: 'pensionEmployee', label: 'Rentenversicherung', hint: 'Nr. 23, dein Anteil' },
      { key: 'healthEmployee', label: 'Krankenversicherung', hint: 'Nr. 25' },
      { key: 'careEmployee', label: 'Pflegeversicherung', hint: 'Nr. 26' },
      { key: 'unemploymentEmployee', label: 'Arbeitslosenversicherung', hint: 'Nr. 27' },
    ],
  },
  {
    area: 'Employment',
    title: 'Was dich der Job gekostet hat',
    lead: 'Bis 1.230 € im Jahr zieht das Finanzamt von selbst den Pauschbetrag ab. Darüber zählen deine tatsächlichen Kosten.',
    fields: [
      { key: 'commuteDays', label: 'Tage im Betrieb', unit: 'Tage' },
      { key: 'commuteKilometres', label: 'Entfernung', hint: 'Einfache Strecke, volle Kilometer', unit: 'km' },
      { key: 'homeOfficeDays', label: 'Tage im Homeoffice', hint: '6 € je Tag, höchstens 210 Tage', unit: 'Tage' },
      { key: 'workEquipment', label: 'Arbeitsmittel', hint: 'Laptop, Schreibtisch, Fachbücher (beruflicher Anteil)' },
      { key: 'training', label: 'Fortbildung' },
      { key: 'unionFees', label: 'Gewerkschaftsbeitrag' },
      { key: 'otherWorkExpenses', label: 'Weitere Kosten', hint: 'Bewerbungen, Dienstreisen, beruflicher Umzug' },
    ],
  },
  {
    area: 'Employment',
    title: 'Seltene Beträge auf der Lohnsteuerbescheinigung',
    lead: 'Nur, wenn dort etwas steht.',
    fields: [
      { key: 'pensionEmployer', label: 'Rente, Arbeitgeberanteil', hint: 'Nr. 22; leer heißt: so viel wie dein Anteil' },
      { key: 'wageReplacement', label: 'Kurzarbeitergeld', hint: 'Nr. 15, auch Zuschuss zum Mutterschaftsgeld' },
      { key: 'commuteTaxFree', label: 'Fahrtkostenzuschuss, steuerfrei', hint: 'Nr. 17' },
      { key: 'commuteFlatTaxed', label: 'Fahrtkostenzuschuss, pauschal', hint: 'Nr. 18' },
      { key: 'healthSubsidy', label: 'Zuschuss Krankenversicherung', hint: 'Nr. 24 a' },
      { key: 'careSubsidy', label: 'Zuschuss Pflegeversicherung', hint: 'Nr. 24 c' },
    ],
  },
  {
    area: 'Expenses',
    title: 'Private Ausgaben',
    lead: 'Trage nur ein, was du belegen kannst.',
    fields: [
      { key: 'craftsmenLabour', label: 'Handwerker', hint: 'Nur Lohn- und Fahrtkosten, per Überweisung bezahlt' },
      { key: 'householdServices', label: 'Hilfe im Haushalt', hint: 'Auch Hausmeister und Reinigung aus der Nebenkostenabrechnung' },
      { key: 'donations', label: 'Spenden' },
      { key: 'medicalCosts', label: 'Krankheitskosten', hint: 'Brille, Zahnersatz, Medikamente auf Rezept' },
      { key: 'medicalReimbursed', label: 'davon erstattet', hint: 'Von Krankenkasse oder Versicherung' },
      { key: 'churchTaxPaid', label: 'Kirchensteuer nachgezahlt', hint: 'Laut Steuerbescheid, nicht vom Lohn' },
      { key: 'churchTaxRefunded', label: 'Kirchensteuer erstattet', hint: 'Laut Steuerbescheid' },
    ],
  },
  {
    area: 'Securities',
    title: 'Jahressteuerbescheinigung deines Brokers',
    lead: 'Dein Broker stellt sie nach dem Jahresende bei deinen Dokumenten bereit. Die Zeilen stehen auf der Bescheinigung; bei mehreren Brokern bitte addieren.',
    fields: [
      { key: 'domesticIncome', label: 'Kapitalerträge', hint: 'Zeile 7' },
      { key: 'domesticStockGains', label: 'darin Aktiengewinne', hint: 'Zeile 8' },
      { key: 'domesticLossesOther', label: 'Verluste ohne Aktien', hint: 'Zeile 12, ohne Minuszeichen' },
      { key: 'domesticLossesStocks', label: 'Verluste aus Aktien', hint: 'Zeile 13, ohne Minuszeichen' },
      { key: 'allowanceUsed', label: 'Sparer-Pauschbetrag', hint: 'Zeile 16, genutzter Betrag' },
      { key: 'withheldTax', label: 'Kapitalertragsteuer', hint: 'Zeile 37' },
      { key: 'withheldSoli', label: 'Solidaritätszuschlag', hint: 'Zeile 38' },
      { key: 'withheldChurchTax', label: 'Kirchensteuer', hint: 'Zeile 39' },
      { key: 'creditedForeignTax', label: 'Quellensteuer', hint: 'Zeile 40, schon angerechnet' },
      { key: 'creditableForeignTax', label: 'Quellensteuer offen', hint: 'Zeile 41, noch nicht angerechnet' },
      { key: 'allowanceUsedElsewhere', label: 'Pauschbetrag anderswo', hint: 'Bei Banken genutzt, deren Erträge du hier nicht einträgst' },
    ],
  },
  {
    area: 'Securities',
    title: 'Depot im Ausland (ohne deutschen Steuerabzug)',
    lead: 'Füllt sich aus deinen Buchungen, zu sehen unter „Aktien und Fonds“. Was du hier einträgst, geht vor.',
    fields: [
      { key: 'foreignIncome', label: 'Dividenden und Zinsen' },
      { key: 'foreignStockGains', label: 'Gewinne aus Aktien' },
      { key: 'foreignStockLosses', label: 'Verluste aus Aktien', hint: 'Ohne Minuszeichen' },
      { key: 'foreignFundDistributions', label: 'ETF-Ausschüttungen', hint: 'Nur Aktien-ETF' },
      { key: 'foreignFundGains', label: 'ETF-Verkäufe', hint: 'Ergebnis; Verlust mit Minuszeichen', signed: true },
    ],
  },
  {
    area: 'CryptoSpot',
    title: 'Krypto: Verluste aus Vorjahren und andere Verkäufe',
    lead: 'Alle Käufe und Verkäufe kommen aus deinen Importen. Hier fehlt nur, was die App nicht wissen kann.',
    fields: [
      { key: 'assessedLossCarry', label: 'Verlustvortrag', hint: 'Laut Bescheid, private Veräußerungsgeschäfte. Kein Bescheid: 0' },
      { key: 'otherPrivateSales', label: 'Andere private Verkäufe', hint: 'Innerhalb eines Jahres, z. B. Gold; Verlust mit Minuszeichen', signed: true },
    ],
  },
  {
    area: 'CryptoIncome',
    title: 'Kosten für Staking und Lending',
    lead: 'Nur Kosten, die direkt mit diesen Erträgen zusammenhängen.',
    fields: [{ key: 'section22Expenses', label: 'Werbungskosten' }],
  },
];

const FIELDS = new Map(GROUPS.flatMap((g) => g.fields).map((f) => [f.key, f]));
export const field = (key: InputKey): InputField => FIELDS.get(key)!;

export const STATES: [string, string][] = [
  ['BW', 'Baden-Württemberg'], ['BY', 'Bayern'], ['BE', 'Berlin'], ['BB', 'Brandenburg'], ['HB', 'Bremen'], ['HH', 'Hamburg'], ['HE', 'Hessen'],
  ['MV', 'Mecklenburg-Vorpommern'], ['NI', 'Niedersachsen'], ['NW', 'Nordrhein-Westfalen'], ['RP', 'Rheinland-Pfalz'], ['SL', 'Saarland'],
  ['SN', 'Sachsen'], ['ST', 'Sachsen-Anhalt'], ['SH', 'Schleswig-Holstein'], ['TH', 'Thüringen'],
];

/** Schlüssel wie im Hauptvordruck. */
export const RELIGIONS: [string, string][] = [
  ['VD', 'Keine Kirchensteuer'], ['EV', 'Evangelisch'], ['RK', 'Römisch-katholisch'], ['AK', 'Altkatholisch'], ['SO', 'Andere Kirche mit Kirchensteuer'],
];

export const MARITAL: [string, string][] = [
  ['single', 'Ledig'], ['married', 'Verheiratet oder verpartnert'], ['separated', 'Dauernd getrennt lebend'], ['divorced', 'Geschieden'], ['widowed', 'Verwitwet'],
];

export const MONTHS = ['Januar', 'Februar', 'März', 'April', 'Mai', 'Juni', 'Juli', 'August', 'September', 'Oktober', 'November', 'Dezember'];

/** „Januar bis März und Mai“. */
export function monthList(months: readonly number[]): string {
  const spans: [number, number][] = [];
  for (const m of months) {
    const last = spans.at(-1);
    if (last && last[1] === m - 1) last[1] = m;
    else spans.push([m, m]);
  }
  const names = spans.flatMap(([a, b]) => (b - a >= 2 ? [`${MONTHS[a - 1]} bis ${MONTHS[b - 1]}`] : a === b ? [MONTHS[a - 1]] : [MONTHS[a - 1], MONTHS[b - 1]]));
  return names.length < 2 ? names.join('') : `${names.slice(0, -1).join(', ')} und ${names.at(-1)}`;
}

/** Felder der Lohnbelege heißen wie die Angaben, nur mit großem Anfangsbuchstaben. */
export const wageField = (key: InputKey): WageField => (key[0].toUpperCase() + key.slice(1)) as WageField;

/** Beträge, die auf jeder Abrechnung und Bescheinigung stehen. */
export const WAGE_FIELDS: InputField[] = GROUPS[0].fields.map(({ key, label }) => ({ key, label, signed: true }));
