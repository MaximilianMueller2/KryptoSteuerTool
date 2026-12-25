import { ReturnArea, ReturnInputs } from '../api/models';

export type InputKey = Exclude<keyof ReturnInputs, 'commuteByCar'>;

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
  /** Zugeklappt, weil die meisten es nicht brauchen. */
  optional?: boolean;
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
    title: 'Lohnsteuerbescheinigung',
    lead: 'Dein Arbeitgeber schickt sie dir zum Jahreswechsel. Die Nummern stehen links auf dem Ausdruck.',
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
    lead: 'Lohnt sich ab 1.230 € im Jahr. Darunter zieht das Finanzamt automatisch den Pauschbetrag ab.',
    fields: [
      { key: 'commuteDays', label: 'Tage im Betrieb', unit: 'Tage' },
      { key: 'commuteKilometres', label: 'Entfernung zur Arbeit', hint: 'Einfache Strecke, volle Kilometer', unit: 'km' },
      { key: 'homeOfficeDays', label: 'Tage im Homeoffice', hint: '6 € je Tag, höchstens 210 Tage', unit: 'Tage' },
      { key: 'workEquipment', label: 'Arbeitsmittel', hint: 'Laptop, Schreibtisch, Fachbücher (beruflicher Anteil)' },
      { key: 'training', label: 'Fortbildung' },
      { key: 'unionFees', label: 'Gewerkschaftsbeitrag' },
      { key: 'otherWorkExpenses', label: 'Weitere Kosten', hint: 'Bewerbungen, Dienstreisen, beruflicher Umzug' },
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
    lead: 'Nur nötig, wenn dein Broker keine deutsche Steuer abführt.',
    optional: true,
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
    optional: true,
    fields: [
      { key: 'assessedLossCarry', label: 'Verlustvortrag', hint: 'Laut Bescheid, private Veräußerungsgeschäfte. Kein Bescheid: 0' },
      { key: 'otherPrivateSales', label: 'Andere private Verkäufe', hint: 'Innerhalb eines Jahres, z. B. Gold; Verlust mit Minuszeichen', signed: true },
    ],
  },
  {
    area: 'CryptoIncome',
    title: 'Kosten für Staking und Lending',
    lead: 'Nur Kosten, die direkt mit diesen Erträgen zusammenhängen.',
    optional: true,
    fields: [{ key: 'section22Expenses', label: 'Werbungskosten' }],
  },
];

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
