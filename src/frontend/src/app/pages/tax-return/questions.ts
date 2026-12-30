import { Answer, ProfileData, ReturnArea, ReturnInputs, TaxReturnView } from '../../core/api/models';
import { InputKey, field, wageField } from './catalog';
import { formatAmount } from './money';

export type QuestionKind = 'income' | 'wages' | 'yesno' | 'profile' | 'crypto';

/** Eine Frage der geführten Strecke, immer genau eine je Bildschirm. `{jahr}` steht für das Steuerjahr. */
export interface Question {
  /** Wird gespeichert und von Hinweisen des Servers benutzt: nie ändern. */
  id: string;
  title: string;
  /** Kurz, für die Übersicht der Antworten. */
  short: string;
  /** Ein einfacher Satz, der beim Antworten hilft. */
  lead?: string;
  /** Aufklappbar: was dazugehört oder wo etwas steht. */
  more?: { title: string; points: string[] };
  kind: QuestionKind;
  fields?: InputKey[];
  /** Erst mit allen Feldern vollständig: Kilometer ohne Tage ergeben keinen Betrag. */
  needsAll?: boolean;
  /** Selten gebraucht, zum Aufklappen. */
  rare?: InputKey[];
  /** Arbeitstage je Woche lassen sich antippen statt ausrechnen. */
  weekly?: InputKey;
  /** Kosten für den Job: zeigt, wie weit sie vom Pauschbetrag entfernt sind. */
  jobCost?: boolean;
  profile?: (keyof ProfileData)[];
  /** Auswahl aus einer Liste als große Knöpfe statt als Feld. */
  tiles?: boolean;
  when?: (c: Situation) => boolean;
}

export interface Chapter {
  title: string;
  icon: string;
  questions: Question[];
}

/** Was die App über Person und Jahr schon weiß; danach richtet sich, was gefragt wird. */
export interface Situation {
  view: TaxReturnView;
  inputs: ReturnInputs;
  areas: ReadonlySet<ReturnArea>;
  profile: ProfileData;
}

const has = (area: ReturnArea) => (c: Situation) => c.areas.has(area);
const crypto = (c: Situation) => (['CryptoSpot', 'CryptoIncome', 'Futures'] as ReturnArea[]).some((a) => c.areas.has(a));

export const CHAPTERS: Chapter[] = [
  {
    title: 'Über dich', icon: 'person',
    questions: [
      { id: 'income', kind: 'income', title: 'Womit hast du {jahr} Geld verdient?', short: 'Einnahmen', lead: 'Tippe alles an, was zutrifft. Was die App aus deinen Konten kennt, ist schon ausgewählt.' },
      { id: 'person', kind: 'profile', title: 'Wie heißt du, und wann bist du geboren?', short: 'Name und Geburtstag', profile: ['firstName', 'lastName', 'birthDate'] },
      { id: 'address', kind: 'profile', title: 'Wo wohnst du?', short: 'Anschrift', lead: 'Dorthin schickt das Finanzamt den Steuerbescheid.', profile: ['street', 'houseNumber', 'postalCode', 'city', 'state'] },
      { id: 'marital', kind: 'profile', tiles: true, title: 'Wie ist dein Familienstand?', short: 'Familienstand', lead: 'Bei Verheirateten und eingetragenen Lebenspartnern rechnet die App beide Personen zusammen.', profile: ['maritalStatus'] },
      { id: 'religion', kind: 'profile', tiles: true, title: 'Gehörst du einer Kirche an?', short: 'Kirche', lead: 'Davon hängt nur die Kirchensteuer ab.', profile: ['religion'] },
    ],
  },
  {
    title: 'Dein Job', icon: 'work',
    questions: [
      { id: 'wages', kind: 'wages', title: 'Was hast du {jahr} im Job verdient?', short: 'Lohn', when: has('Employment'), fields: ['grossWage', 'wageTax', 'wageSoli', 'wageChurchTax', 'pensionEmployee', 'healthEmployee', 'careEmployee', 'unemploymentEmployee'], rare: ['pensionEmployer', 'wageReplacement', 'commuteTaxFree', 'commuteFlatTaxed', 'healthSubsidy', 'careSubsidy'] },
      { id: 'commute', kind: 'yesno', jobCost: true, title: 'Bist du {jahr} zur Arbeit gefahren?', short: 'Weg zur Arbeit', lead: 'Jeder Kilometer zählt, egal ob mit Auto, Bahn, Rad oder zu Fuß.', fields: ['commuteKilometres', 'commuteDays'], needsAll: true, weekly: 'commuteDays', when: has('Employment') },
      { id: 'homeoffice', kind: 'yesno', jobCost: true, title: 'Hast du von zu Hause aus gearbeitet?', short: 'Homeoffice', lead: 'Je Tag zählen 6 €, höchstens 210 Tage im Jahr. Ein eigenes Arbeitszimmer ist dafür nicht nötig.', fields: ['homeOfficeDays'], weekly: 'homeOfficeDays', when: has('Employment') },
      {
        id: 'equipment', kind: 'yesno', jobCost: true, title: 'Hast du etwas für die Arbeit gekauft?', short: 'Arbeitsmittel', lead: 'Nur, was dein Arbeitgeber nicht erstattet hat. Bei gemischter Nutzung zählt der berufliche Anteil.', fields: ['workEquipment'], when: has('Employment'),
        more: { title: 'Was zählt dazu?', points: ['Laptop, Bildschirm, Drucker, Software', 'Schreibtisch, Stuhl, Lampe', 'Fachbücher und Werkzeug', 'Typische Arbeitskleidung, etwa Kittel oder Sicherheitsschuhe'] },
      },
      {
        id: 'training', kind: 'yesno', jobCost: true, title: 'Hast du eine Fortbildung selbst bezahlt?', short: 'Fortbildung', lead: 'Kurse, Prüfungen und Seminare für deinen Beruf.', fields: ['training'], when: has('Employment'),
        more: { title: 'Was zählt dazu?', points: ['Kurs- und Prüfungsgebühren', 'Fahrten und Übernachtungen dafür', 'Bücher und Unterlagen zum Kurs'] },
      },
      { id: 'union', kind: 'yesno', jobCost: true, title: 'Zahlst du Beiträge an eine Gewerkschaft oder einen Berufsverband?', short: 'Gewerkschaft', fields: ['unionFees'], when: has('Employment') },
      {
        id: 'otherwork', kind: 'yesno', jobCost: true, title: 'Hattest du noch andere Kosten für den Job?', short: 'Weitere Jobkosten', lead: 'Nur, was dein Arbeitgeber nicht erstattet hat.', fields: ['otherWorkExpenses'], when: has('Employment'),
        more: { title: 'Was zählt dazu?', points: ['Bewerbungen: Mappen, Fotos, Fahrten zum Gespräch', 'Dienstreisen', 'Umzug aus beruflichen Gründen', 'Gebühren für das Gehaltskonto'] },
      },
    ],
  },
  {
    title: 'Haushalt und Gesundheit', icon: 'home',
    questions: [
      {
        id: 'household', kind: 'yesno', title: 'Hat dir jemand im Haushalt geholfen?', short: 'Hilfe im Haushalt', lead: 'Auch bei Mietern: Hausmeister, Treppenhausreinigung und Winterdienst stehen in der Nebenkostenabrechnung.', fields: ['householdServices'],
        more: { title: 'Was zählt dazu?', points: ['Putzhilfe, Fensterputzer, Gärtner', 'Hausmeister, Reinigung, Winterdienst laut Nebenkostenabrechnung', 'Pflegedienst zu Hause', 'Umzugsfirma bei privatem Umzug', 'Nur per Rechnung und Überweisung bezahlt, bar zählt nicht'] },
      },
      {
        id: 'craftsmen', kind: 'yesno', title: 'Waren Handwerker bei dir?', short: 'Handwerker', lead: 'Es zählen Lohn, Fahrt und Maschinen, nicht das Material. Die Beträge stehen auf der Rechnung.', fields: ['craftsmenLabour'],
        more: { title: 'Was zählt dazu?', points: ['Reparaturen und Renovierung in der Wohnung', 'Schornsteinfeger, Heizungswartung', 'Wartung von Aufzug oder Heizung laut Nebenkostenabrechnung', 'Nicht: Neubau', 'Nur per Rechnung und Überweisung bezahlt, bar zählt nicht'] },
      },
      {
        id: 'medical', kind: 'yesno', title: 'Hast du Krankheitskosten selbst bezahlt?', short: 'Krankheitskosten', lead: 'Sie zählen erst über einer Grenze, die von deinem Einkommen abhängt. Die App rechnet das aus.', fields: ['medicalCosts', 'medicalReimbursed'],
        more: { title: 'Was zählt dazu?', points: ['Brille, Zahnersatz, Hörgerät', 'Zuzahlungen und Medikamente auf Rezept', 'Krankenhaus, Kur, Physiotherapie auf Verordnung', 'Fahrten zu Behandlungen'] },
      },
      { id: 'donations', kind: 'yesno', title: 'Hast du gespendet?', short: 'Spenden', lead: 'An anerkannte Organisationen, auch Mitgliedsbeiträge für wohltätige Zwecke. Beiträge zum Sportverein zählen nicht.', fields: ['donations'] },
      { id: 'churchtax', kind: 'yesno', title: 'Hast du {jahr} Kirchensteuer nachgezahlt oder zurückbekommen?', short: 'Kirchensteuer', lead: 'Steht auf dem Steuerbescheid, den du {jahr} bekommen hast. Die Kirchensteuer vom Lohn zählt hier nicht.', fields: ['churchTaxPaid', 'churchTaxRefunded'], when: (c) => !!c.profile.religion && c.profile.religion !== 'VD' },
    ],
  },
  {
    title: 'Geldanlage und Krypto', icon: 'savings',
    questions: [
      {
        id: 'broker', kind: 'yesno', title: 'Hast du eine Jahressteuerbescheinigung von Bank oder Broker?', short: 'Zinsen, Aktien, ETF', lead: 'Sie liegt nach dem Jahresende bei deinen Dokumenten. Die Zeilen stehen auf der Bescheinigung; bei mehreren bitte addieren.', when: has('Securities'),
        fields: ['domesticIncome', 'domesticStockGains', 'allowanceUsed', 'withheldTax', 'withheldSoli'],
        rare: ['withheldChurchTax', 'domesticLossesOther', 'domesticLossesStocks', 'creditedForeignTax', 'creditableForeignTax', 'allowanceUsedElsewhere'],
      },
      {
        id: 'foreign', kind: 'yesno', title: 'Hattest du ein Depot, das keine deutsche Steuer abzieht?', short: 'Depot im Ausland', lead: 'Etwa bei einem Broker im Ausland. Aus deinen Buchungen füllt die App das selbst; was du hier einträgst, geht vor.', when: has('Securities'),
        fields: ['foreignIncome', 'foreignStockGains', 'foreignStockLosses', 'foreignFundDistributions', 'foreignFundGains'],
      },
      { id: 'crypto', kind: 'crypto', title: 'Deine Coins {jahr}', short: 'Krypto', lead: 'Käufe, Verkäufe und Erträge kommen aus deinen Konten. Eintragen musst du hier nichts.', when: crypto },
      { id: 'losscarry', kind: 'yesno', title: 'Hat das Finanzamt bei dir einen Verlustvortrag festgestellt?', short: 'Verlustvortrag', lead: 'Gemeint ist ein eigener Bescheid über Verluste aus privaten Veräußerungsgeschäften, etwa mit Coins, aus einem früheren Jahr.', fields: ['assessedLossCarry'], when: has('CryptoSpot') },
      { id: 'othersales', kind: 'yesno', title: 'Hast du noch etwas innerhalb eines Jahres gekauft und verkauft?', short: 'Andere Verkäufe', lead: 'Zum Beispiel Gold. Alltagsgegenstände wie Auto oder Möbel zählen nicht.', fields: ['otherPrivateSales'], when: has('CryptoSpot') },
      { id: 'stakingcosts', kind: 'yesno', title: 'Hattest du Kosten für Staking oder Lending?', short: 'Kosten für Staking', lead: 'Nur Kosten, die direkt mit diesen Erträgen zusammenhängen.', fields: ['section22Expenses'], when: has('CryptoIncome') },
    ],
  },
  {
    title: 'Zum Schluss', icon: 'flag',
    questions: [
      {
        id: 'taxid', kind: 'profile', title: 'Wie lautet deine Steuer-ID?', short: 'Steuer-ID', lead: 'Elf Ziffern, die ein Leben lang gleich bleiben.', profile: ['taxId'],
        more: { title: 'Wo finde ich sie?', points: ['Auf der Lohnsteuerbescheinigung und meist auch auf der Gehaltsabrechnung', 'Auf jedem Steuerbescheid', 'Nicht gefunden: Das Bundeszentralamt für Steuern teilt sie auf Antrag noch einmal mit, aus Datenschutzgründen nur per Brief. Das Formular steht auf bzst.de.'] },
      },
      { id: 'iban', kind: 'profile', title: 'Wohin soll eine Erstattung gehen?', short: 'Bankverbindung', lead: 'Dein eigenes Konto. Die App überweist und bucht nie etwas.', profile: ['iban'] },
    ],
  },
];

const ALL = CHAPTERS.flatMap((chapter) => chapter.questions.map((question) => ({ chapter, question })));
export type Step = (typeof ALL)[number];

const filled = (value: unknown): boolean => value !== null && value !== undefined && value !== '';

/** Ob alle Stammdaten einer Frage vorhanden sind. */
export const profileComplete = (q: Question, p: ProfileData): boolean => (q.profile ?? []).every((k) => filled(p[k]));

/** Welche Fragen zur Person passen. Was beim Öffnen schon im Profil stand, wird nicht noch einmal gefragt. */
export function stepsFor(c: Situation, known: ReadonlySet<string>): Step[] {
  return ALL.filter(({ question: q }) => (q.when?.(c) ?? true) && !(q.kind === 'profile' && known.has(q.id) && !c.inputs.answers?.[q.id]));
}

/** Fragen zu Stammdaten, die im Profil schon vollständig beantwortet sind. */
export const knownFrom = (p: ProfileData): ReadonlySet<string> => new Set(ALL.filter(({ question: q }) => q.kind === 'profile' && profileComplete(q, p)).map((s) => s.question.id));

const amount = (c: Situation, k: InputKey): number | null => c.inputs[k] ?? c.view.wages.values[wageField(k)] ?? null;
export const hasValues = (q: Question, c: Situation): boolean => [...(q.fields ?? []), ...(q.rare ?? [])].some((k) => amount(c, k) !== null);

/** Ob genug eingetragen ist, damit die Antwort zählt. */
export const hasEnough = (q: Question, c: Situation): boolean => (q.needsAll ? (q.fields ?? []).every((k) => amount(c, k) !== null) : hasValues(q, c));

/** Gespeicherte Antwort. Wer Beträge schon anders eingetragen hat, etwa über Belege, muss sie nicht noch einmal bestätigen. */
export function answerOf(q: Question, c: Situation): Answer | null {
  const saved = c.inputs.answers?.[q.id];
  if (q.kind === 'wages') return amount(c, 'grossWage') !== null ? (saved === 'later' ? 'later' : 'done') : saved === 'later' ? 'later' : null;
  // Ein Ja mit halben Angaben bleibt vorgemerkt, sonst fehlte der Betrag unbemerkt.
  if (q.kind === 'yesno' && saved !== 'no' && hasValues(q, c)) return hasEnough(q, c) ? (saved ?? 'yes') : 'later';
  return saved ?? null;
}

export const isOpen = (q: Question, c: Situation): boolean => [null, 'later'].includes(answerOf(q, c));

/** Anteil der beantworteten Fragen; Vorgemerktes zählt nicht als beantwortet. */
export function progressOf(steps: Step[], c: Situation): number {
  return steps.length === 0 ? 0 : Math.round((steps.filter((s) => !isOpen(s.question, c)).length / steps.length) * 100);
}

/** Kurze Antwort für die Übersicht: „Nein“, „25 km, 220 Tage“ oder „Später“. */
export function shortAnswer(q: Question, c: Situation): string {
  const answer = answerOf(q, c);
  if (answer === 'later') return 'Für später';
  if (answer === null) return 'Offen';
  if (answer === 'no') return 'Nein';
  if (q.kind === 'income') {
    const n = [...c.areas].filter((a) => a !== 'Expenses').length + (c.inputs.otherIncomeKinds ?? []).length;
    return `${n} ausgewählt`;
  }
  if (q.kind === 'wages') return `${formatAmount(amount(c, 'grossWage'))} € brutto`;
  const values = (q.fields ?? []).map((k) => ({ f: field(k), value: c.inputs[k] ?? null })).filter((x) => x.value !== null);
  return values.length ? values.slice(0, 2).map(({ f, value }) => `${formatAmount(value, !!f.unit)} ${f.unit ?? '€'}`).join(', ') : 'Erledigt';
}

export const inYear = (text: string, year: number): string => text.replaceAll('{jahr}', String(year));

/** Übliche Arbeitswochen im Jahr: 52 abzüglich Urlaub, Feiertage und Krankheit. */
export const WORK_WEEKS = 46;
