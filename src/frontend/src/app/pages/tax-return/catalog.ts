import { DisabilityMark, ReturnArea, ReturnInputs, WageField } from '../../core/api/models';

/** Angaben, die man aus einer Liste wählt. */
export type PickKey = 'disabilityGrade' | 'disabilityMark' | 'careGrade';
/** Angaben, die nur zutreffen oder nicht. */
export type FlagKey = 'singleParent' | 'savingsBonus';
export type InputKey = Exclude<keyof ReturnInputs, 'commuteByCar' | 'monthsWithoutJob' | 'answers' | 'progress' | 'otherIncomeKinds' | 'children' | PickKey | FlagKey>;

export interface NumberField {
  key: string;
  label: string;
  hint?: string;
  /** Ganze Zahl (Tage, Kilometer) statt Eurobetrag. */
  unit?: 'Tage' | 'km' | 'Monate' | 'Jahr';
  signed?: boolean;
}

export interface InputField extends NumberField {
  key: InputKey;
}

/** Text, Datum oder Auswahl. */
export interface BoxField {
  key: string;
  label: string;
  hint?: string;
  type?: 'date' | 'select';
  options?: [string, string][];
  autocomplete?: string;
}

export interface InputGroup {
  area: ReturnArea;
  title: string;
  lead: string;
  fields: InputField[];
  picks?: PickKey[];
  flags?: { key: FlagKey; label: string }[];
  /** Die Liste der Kinder. */
  children?: boolean;
}

export const AREAS: Record<ReturnArea, { title: string; icon: string }> = {
  CryptoSpot: { title: 'Coins und Gold: Käufe und Verkäufe', icon: 'currency_bitcoin' },
  Futures: { title: 'Krypto-Futures', icon: 'candlestick_chart' },
  CryptoIncome: { title: 'Staking, Lending, Boni', icon: 'payments' },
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
      { key: 'travelCosts', label: 'Dienstreisen', hint: 'Fahrt, Übernachtung, Nebenkosten' },
      { key: 'otherWorkExpenses', label: 'Weitere Kosten', hint: 'Bewerbungen, beruflicher Umzug, Gehaltskonto' },
      { key: 'homeStudy', label: 'Arbeitszimmer', hint: 'Nur als Mittelpunkt deiner Arbeit: 1.260 € im Jahr oder echte Kosten' },
    ],
    flags: [{ key: 'savingsBonus', label: 'Mein Arbeitgeber zahlt vermögenswirksame Leistungen' }],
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
    title: 'Kinder',
    lead: 'Kindergeld, Freibeträge, Betreuung und Schulgeld.',
    fields: [],
    flags: [{ key: 'singleParent', label: 'Ich bin alleinerziehend' }],
    children: true,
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
    area: 'Expenses',
    title: 'Behinderung, Pflege, große Ausgaben',
    lead: 'Pauschbeträge zählen immer, Kosten erst über deiner zumutbaren Belastung.',
    picks: ['disabilityGrade', 'disabilityMark', 'careGrade'],
    fields: [
      { key: 'careCosts', label: 'Pflegekosten', hint: 'Pflegedienst oder Heim, nach Erstattungen' },
      { key: 'funeralCosts', label: 'Bestattung', hint: 'Soweit höher als der Nachlass' },
      { key: 'otherBurdens', label: 'Andere Kosten', hint: 'Zum Beispiel nach Brand oder Hochwasser' },
    ],
  },
  {
    area: 'Expenses',
    title: 'Lohnersatz und Rente',
    lead: 'Elterngeld, Krankengeld, Arbeitslosengeld und die gesetzliche Rente.',
    fields: [
      { key: 'transferPayments', label: 'Lohnersatz', hint: 'Summe laut Bescheinigung, etwa der Elterngeldstelle' },
      { key: 'pensionGross', label: 'Rente im Jahr', hint: 'Brutto, vor Kranken- und Pflegeversicherung' },
      { key: 'pensionStartYear', label: 'Beginn der Rente', hint: 'Zum Beispiel 2019', unit: 'Jahr' },
      { key: 'pensionIncrease', label: 'Rentenanpassungsbetrag', hint: 'In der Rente enthaltene Erhöhungen' },
    ],
  },
  {
    area: 'Expenses',
    title: 'Versicherungen',
    lead: 'Beiträge vom Lohn stehen schon auf der Lohnsteuerbescheinigung.',
    fields: [
      { key: 'liabilityInsurance', label: 'Haftpflicht und Unfall', hint: 'Privat, Kfz-Haftpflicht, Unfall, Risikoleben' },
      { key: 'disabilityInsurance', label: 'Berufsunfähigkeit' },
      { key: 'healthExtra', label: 'Zusatzversicherung', hint: 'Zähne, Krankenhaus, Krankentagegeld' },
      { key: 'basicPension', label: 'Rürup-Rente', hint: 'Basisrente, Beiträge im Jahr' },
      { key: 'healthSelf', label: 'Krankenkasse', hint: 'Selbst gezahlt, nicht vom Lohn' },
      { key: 'careSelf', label: 'Pflegeversicherung', hint: 'Selbst gezahlt, nicht vom Lohn' },
      { key: 'healthSelfSubsidy', label: 'Zuschuss dazu', hint: 'Von der Rentenversicherung' },
      { key: 'privateHealth', label: 'Basisbeitrag, privat', hint: 'Private Krankenversicherung, laut Bescheinigung' },
      { key: 'privateCare', label: 'Pflege, privat', hint: 'Pflege-Pflichtversicherung' },
      { key: 'privateSubsidy', label: 'Zuschuss, privat', hint: 'Vom Arbeitgeber (Nr. 24 b) oder von der Rentenversicherung' },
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
      { key: 'otherPrivateSales', label: 'Andere private Verkäufe', hint: 'Nur außerhalb deiner Konten in der App, innerhalb eines Jahres, z. B. Gold; Verlust mit Minuszeichen', signed: true },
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

export const MARKS: [DisabilityMark, string][] = [
  ['None', 'Keins davon'], ['Walking', 'G'], ['SevereWalking', 'aG'], ['Helpless', 'H, Bl, TBl oder Pflegegrad 4 und 5'],
];
export const GRADES: [string, string][] = [20, 30, 40, 50, 60, 70, 80, 90, 100].map((n) => [String(n), String(n)]);

/** Angaben mit fester Auswahl. */
export const PICKS: Record<PickKey, BoxField> = {
  disabilityGrade: { key: 'disabilityGrade', label: 'Grad der Behinderung', type: 'select', options: GRADES },
  disabilityMark: { key: 'disabilityMark', label: 'Merkzeichen', type: 'select', options: MARKS },
  careGrade: { key: 'careGrade', label: 'Pflegegrad', hint: 'Der gepflegten Person', type: 'select', options: [['2', 'Pflegegrad 2'], ['3', 'Pflegegrad 3'], ['4', 'Pflegegrad 4'], ['5', 'Pflegegrad 5']] },
};
/** Alle Auswahlen liefern Text, nur das Merkzeichen ist auch einer. */
export const pickValue = (key: PickKey, value: string | null): number | string | null => (value === null || key === 'disabilityMark' ? value : Number(value));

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
