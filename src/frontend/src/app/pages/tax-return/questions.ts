import { Answer, ProfileData, Receipt, ReturnArea, ReturnInputs, TaxReturnView } from '../../core/api/models';
import { FlagKey, InputKey, PICKS, PickKey, field, wageField } from './catalog';
import { formatAmount } from './money';

export type QuestionKind = 'income' | 'wages' | 'yesno' | 'profile' | 'crypto' | 'children';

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
  rareTitle?: string;
  /** Angaben mit fester Auswahl. */
  picks?: PickKey[];
  /** Hier genügt Ja oder Nein, es gibt nichts einzutragen. */
  flag?: FlagKey;
  /** Arbeitstage je Woche lassen sich antippen statt ausrechnen. */
  weekly?: InputKey;
  /** Kosten für den Job: zeigt, wie weit sie vom Pauschbetrag entfernt sind. */
  jobCost?: boolean;
  profile?: (keyof ProfileData)[];
  /** Auswahl aus einer Liste als große Knöpfe statt als Feld. */
  tiles?: boolean;
  /** Kurze Aussage für die Sammelfrage des Kapitels („Was davon trifft auf dich zu?“). Fehlt sie, wird immer einzeln gefragt. */
  tick?: { label: string; text: string };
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

const filled = (value: unknown): boolean => value !== null && value !== undefined && value !== '';
const amount = (c: Situation, k: InputKey): number | null => c.inputs[k] ?? c.view.wages.values[wageField(k)] ?? null;
const has = (area: ReturnArea) => (c: Situation) => c.areas.has(area);
const pensioner = (c: Situation) => (c.inputs.otherIncomeKinds ?? []).includes('Pension');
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
    title: 'Familie', icon: 'family_restroom',
    questions: [
      {
        id: 'children', kind: 'children', title: 'Hast du Kinder?', short: 'Kinder', lead: 'Alle Kinder, für die es {jahr} Kindergeld gab: bis 18 immer, danach bis 25 in Schule, Ausbildung oder Studium.',
        more: { title: 'Was bringt das?', points: ['Das Finanzamt prüft von selbst, ob das Kindergeld oder der Kinderfreibetrag mehr bringt', 'Betreuung in Kita, Hort oder bei Tageseltern und Schulgeld zählen extra', 'Die Steuer-ID deines Kindes steht im Brief, der nach der Geburt kam, und im Bescheid der Familienkasse'] },
      },
      { id: 'singleparent', kind: 'yesno', flag: 'singleParent', title: 'Lebst du mit deinem Kind ohne eine andere erwachsene Person?', short: 'Alleinerziehend', lead: 'Dann gibt es einen Entlastungsbetrag. Erwachsene Kinder in Ausbildung stören dabei nicht.', when: (c) => (c.inputs.children ?? []).length > 0 && c.profile.maritalStatus !== 'married' },
    ],
  },
  {
    title: 'Job und Rente', icon: 'work',
    questions: [
      { id: 'wages', kind: 'wages', title: 'Was hast du {jahr} im Job verdient?', short: 'Lohn', when: has('Employment'), fields: ['grossWage', 'wageTax', 'wageSoli', 'wageChurchTax', 'pensionEmployee', 'healthEmployee', 'careEmployee', 'unemploymentEmployee'], rare: ['pensionEmployer', 'wageReplacement', 'commuteTaxFree', 'commuteFlatTaxed', 'healthSubsidy', 'careSubsidy'] },
      { id: 'commute', kind: 'yesno', tick: { label: 'Ich bin zur Arbeit gefahren', text: 'Mit Auto, Bahn oder Rad, auch zu Fuß' }, jobCost: true, title: 'Bist du {jahr} zur Arbeit gefahren?', short: 'Weg zur Arbeit', lead: 'Jeder Kilometer zählt, egal ob mit Auto, Bahn, Rad oder zu Fuß.', fields: ['commuteKilometres', 'commuteDays'], needsAll: true, weekly: 'commuteDays', when: has('Employment') },
      { id: 'homeoffice', kind: 'yesno', tick: { label: 'Ich habe zu Hause gearbeitet', text: 'Auch einzelne Tage zählen' }, jobCost: true, title: 'Hast du von zu Hause aus gearbeitet?', short: 'Homeoffice', lead: 'Je Tag zählen 6 €, höchstens 210 Tage im Jahr. Ein eigenes Arbeitszimmer ist dafür nicht nötig.', fields: ['homeOfficeDays'], weekly: 'homeOfficeDays', rare: ['homeStudy'], rareTitle: 'Eigenes Arbeitszimmer als Mittelpunkt deiner Arbeit', when: has('Employment') },
      {
        id: 'equipment', kind: 'yesno', tick: { label: 'Ich habe etwas für die Arbeit gekauft', text: 'Laptop, Bürostuhl, Fachbücher, Arbeitskleidung' }, jobCost: true, title: 'Hast du etwas für die Arbeit gekauft?', short: 'Arbeitsmittel', lead: 'Nur, was dein Arbeitgeber nicht erstattet hat. Bei gemischter Nutzung zählt der berufliche Anteil.', fields: ['workEquipment'], when: has('Employment'),
        more: { title: 'Was zählt dazu?', points: ['Laptop, Bildschirm, Drucker, Software', 'Schreibtisch, Stuhl, Lampe', 'Fachbücher und Werkzeug', 'Typische Arbeitskleidung, etwa Kittel oder Sicherheitsschuhe'] },
      },
      {
        id: 'training', kind: 'yesno', tick: { label: 'Ich habe eine Fortbildung bezahlt', text: 'Kurse, Prüfungen, Seminare' }, jobCost: true, title: 'Hast du eine Fortbildung selbst bezahlt?', short: 'Fortbildung', lead: 'Kurse, Prüfungen und Seminare für deinen Beruf.', fields: ['training'], when: has('Employment'),
        more: { title: 'Was zählt dazu?', points: ['Kurs- und Prüfungsgebühren', 'Fahrten und Übernachtungen dafür', 'Bücher und Unterlagen zum Kurs'] },
      },
      { id: 'union', kind: 'yesno', tick: { label: 'Ich zahle an eine Gewerkschaft', text: 'Oder an einen Berufsverband' }, jobCost: true, title: 'Zahlst du Beiträge an eine Gewerkschaft oder einen Berufsverband?', short: 'Gewerkschaft', fields: ['unionFees'], when: has('Employment') },
      {
        id: 'otherwork', kind: 'yesno', tick: { label: 'Ich hatte andere Kosten für den Job', text: 'Bewerbungen, Dienstreisen, Umzug' }, jobCost: true, title: 'Hattest du noch andere Kosten für den Job?', short: 'Weitere Jobkosten', lead: 'Nur, was dein Arbeitgeber nicht erstattet hat.', fields: ['travelCosts', 'otherWorkExpenses'], when: has('Employment'),
        more: { title: 'Was zählt dazu?', points: ['Bewerbungen: Mappen, Fotos, Fahrten zum Gespräch', 'Dienstreisen: Fahrt, Hotel, Parken', 'Umzug aus beruflichen Gründen', 'Gebühren für das Gehaltskonto'] },
      },
      { id: 'savingsbonus', kind: 'yesno', tick: { label: 'Ich bekomme vermögenswirksame Leistungen', text: 'Steht als „VL“ auf der Gehaltsabrechnung' }, flag: 'savingsBonus', title: 'Zahlt dein Arbeitgeber vermögenswirksame Leistungen?', short: 'Sparzulage', lead: 'Steht auf der Gehaltsabrechnung als „VL“. Bis zu einer Einkommensgrenze gibt es dafür die Arbeitnehmer-Sparzulage.', when: has('Employment') },
      {
        id: 'benefits', kind: 'yesno', tick: { label: 'Ich habe Geld statt Lohn bekommen', text: 'Elterngeld, Krankengeld, Arbeitslosengeld' }, title: 'Hast du {jahr} Elterngeld, Krankengeld oder Arbeitslosengeld bekommen?', short: 'Lohnersatz', lead: 'Das ist steuerfrei, ändert aber den Steuersatz für alles andere. Kurzarbeitergeld vom Arbeitgeber steht schon beim Lohn.', fields: ['transferPayments'],
        more: { title: 'Was zählt dazu?', points: ['Elterngeld und Mutterschaftsgeld', 'Krankengeld der gesetzlichen Krankenkasse, Verletztengeld', 'Arbeitslosengeld, nicht aber Bürgergeld oder Grundsicherung', 'Den Betrag nennt der Jahresbescheid der Stelle, die gezahlt hat'] },
      },
      {
        id: 'pension', kind: 'yesno', title: 'Hast du {jahr} eine gesetzliche Rente bekommen?', short: 'Rente', lead: 'Das Jahr, in dem sie begann, entscheidet, welcher Teil steuerpflichtig ist. Private Renten rechnet die App nicht mit.', fields: ['pensionGross', 'pensionStartYear'], needsAll: true, rare: ['pensionIncrease'], rareTitle: 'Rentenanpassungsbetrag', when: pensioner,
        more: { title: 'Wo steht das?', points: ['Im Brief „Information über die Meldung an die Finanzverwaltung“, den die Rentenversicherung auf Antrag jedes Jahr schickt', 'Das Jahr des Beginns steht im Rentenbescheid', 'Ohne den Rentenanpassungsbetrag fällt die Schätzung etwas zu günstig aus'] },
      },
    ],
  },
  {
    title: 'Versicherungen', icon: 'shield',
    questions: [
      {
        id: 'healthself', kind: 'yesno', tick: { label: 'Ich zahle meine Krankenversicherung selbst', text: 'Freiwillig, privat oder in der Rente, nicht über den Lohn' }, title: 'Hast du deine Krankenversicherung selbst bezahlt?', short: 'Krankenversicherung', lead: 'Zum Beispiel in der Rente, freiwillig oder privat versichert. Beiträge vom Lohn kennt die App schon.', fields: ['healthSelf', 'careSelf', 'healthSelfSubsidy'], rare: ['privateHealth', 'privateCare', 'privateSubsidy'], rareTitle: 'Privat versichert',
        when: (c) => pensioner(c) || !((amount(c, 'healthEmployee') ?? 0) > 0),
        more: { title: 'Wo steht das?', points: ['Gesetzlich: in der Beitragsbescheinigung deiner Krankenkasse', 'Rente: im Brief „Information über die Meldung an die Finanzverwaltung“', 'Privat: in der Jahresbescheinigung der Versicherung, dort der Basisbeitrag'] },
      },
      {
        id: 'insurance', kind: 'yesno', tick: { label: 'Ich habe andere Versicherungen', text: 'Haftpflicht, Auto, Unfall, Berufsunfähigkeit, Zahnzusatz' }, title: 'Hast du noch andere Versicherungen für dich?', short: 'Andere Versicherungen', lead: 'Sie zählen, soweit die Krankenversicherung den Höchstbetrag nicht schon verbraucht.', fields: ['liabilityInsurance', 'disabilityInsurance', 'healthExtra'],
        when: (c) => (c.view.estimate?.provisionsRoom ?? 1) > 0 || (['liabilityInsurance', 'disabilityInsurance', 'healthExtra'] as const).some((k) => filled(c.inputs[k])),
        more: { title: 'Was zählt dazu?', points: ['Privathaftpflicht, Kfz-Haftpflicht, Tierhaftpflicht', 'Unfall, Berufsunfähigkeit, Risikoleben', 'Zahnzusatz, Krankenhaus, Krankentagegeld', 'Nicht: Kasko, Hausrat, Rechtsschutz'] },
      },
      { id: 'basicpension', kind: 'yesno', tick: { label: 'Ich zahle in eine Rürup-Rente ein', text: 'Heißt auch Basisrente, nicht Riester' }, title: 'Zahlst du in eine Rürup-Rente ein?', short: 'Rürup-Rente', lead: 'Sie heißt auch Basisrente. Riester und Betriebsrente gehören nicht hierher.', fields: ['basicPension'] },
    ],
  },
  {
    title: 'Haushalt und Gesundheit', icon: 'home',
    questions: [
      {
        id: 'household', kind: 'yesno', tick: { label: 'Ich hatte Hilfe im Haushalt', text: 'Auch Hausmeister und Reinigung in der Nebenkostenabrechnung' }, title: 'Hat dir jemand im Haushalt geholfen?', short: 'Hilfe im Haushalt', lead: 'Auch bei Mietern: Hausmeister, Treppenhausreinigung und Winterdienst stehen in der Nebenkostenabrechnung.', fields: ['householdServices'],
        more: { title: 'Was zählt dazu?', points: ['Putzhilfe, Fensterputzer, Gärtner', 'Hausmeister, Reinigung, Winterdienst laut Nebenkostenabrechnung', 'Pflegedienst zu Hause', 'Umzugsfirma bei privatem Umzug', 'Nur per Rechnung und Überweisung bezahlt, bar zählt nicht'] },
      },
      {
        id: 'craftsmen', kind: 'yesno', tick: { label: 'Bei mir waren Handwerker', text: 'Reparatur, Renovierung, Schornsteinfeger, Wartung' }, title: 'Waren Handwerker bei dir?', short: 'Handwerker', lead: 'Es zählen Lohn, Fahrt und Maschinen, nicht das Material. Die Beträge stehen auf der Rechnung.', fields: ['craftsmenLabour'],
        more: { title: 'Was zählt dazu?', points: ['Reparaturen und Renovierung in der Wohnung', 'Schornsteinfeger, Heizungswartung', 'Wartung von Aufzug oder Heizung laut Nebenkostenabrechnung', 'Nicht: Neubau', 'Nur per Rechnung und Überweisung bezahlt, bar zählt nicht'] },
      },
      {
        id: 'medical', kind: 'yesno', tick: { label: 'Ich habe Krankheitskosten selbst bezahlt', text: 'Brille, Zahnersatz, Medikamente, Zuzahlungen' }, title: 'Hast du Krankheitskosten selbst bezahlt?', short: 'Krankheitskosten', lead: 'Sie zählen erst über einer Grenze, die von deinem Einkommen abhängt. Die App rechnet das aus.', fields: ['medicalCosts', 'medicalReimbursed'],
        more: { title: 'Was zählt dazu?', points: ['Brille, Zahnersatz, Hörgerät', 'Zuzahlungen und Medikamente auf Rezept', 'Krankenhaus, Kur, Physiotherapie auf Verordnung', 'Fahrten zu Behandlungen'] },
      },
      {
        id: 'disability', kind: 'yesno', tick: { label: 'Ich habe eine anerkannte Behinderung', text: 'Ab einem Grad von 20' }, title: 'Hast du eine anerkannte Behinderung?', short: 'Behinderung', lead: 'Ab einem Grad von 20 gibt es einen Pauschbetrag, ganz ohne Belege über Kosten.', picks: ['disabilityGrade', 'disabilityMark'],
        more: { title: 'Wo steht das?', points: ['Im Schwerbehindertenausweis oder im Bescheid des Versorgungsamts', 'Bei Pflegegrad 4 oder 5 im Bescheid der Pflegekasse'] },
      },
      { id: 'care', kind: 'yesno', tick: { label: 'Ich pflege jemanden', text: 'Ohne Bezahlung, ab Pflegegrad 2' }, title: 'Pflegst du jemanden, ohne Geld dafür zu bekommen?', short: 'Pflege', lead: 'Zu Hause bei dir oder bei der gepflegten Person, ab Pflegegrad 2. Pflegegeld, das du bekommst und behältst, schließt den Pauschbetrag aus.', picks: ['careGrade'] },
      {
        id: 'burdens', kind: 'yesno', tick: { label: 'Ich hatte andere große Ausgaben, die sein mussten', text: 'Pflegeheim, Bestattung, Schäden durch Brand oder Hochwasser' }, title: 'Hattest du andere große Ausgaben, die unvermeidbar waren?', short: 'Große Ausgaben', lead: 'Nach Abzug von allem, was dir jemand erstattet hat.', fields: ['careCosts', 'funeralCosts', 'otherBurdens'],
        more: { title: 'Was zählt dazu?', points: ['Pflegeheim oder Pflegedienst, für dich oder nahe Angehörige', 'Bestattung, wenn der Nachlass nicht reicht', 'Schäden durch Brand oder Hochwasser an Notwendigem'] },
      },
      { id: 'donations', kind: 'yesno', tick: { label: 'Ich habe gespendet', text: 'An anerkannte Organisationen' }, title: 'Hast du gespendet?', short: 'Spenden', lead: 'An anerkannte Organisationen, auch Mitgliedsbeiträge für wohltätige Zwecke. Beiträge zum Sportverein zählen nicht.', fields: ['donations'] },
      { id: 'churchtax', kind: 'yesno', tick: { label: 'Ich habe Kirchensteuer nachgezahlt oder zurückbekommen', text: 'Laut Steuerbescheid, nicht die vom Lohn' }, title: 'Hast du {jahr} Kirchensteuer nachgezahlt oder zurückbekommen?', short: 'Kirchensteuer', lead: 'Steht auf dem Steuerbescheid, den du {jahr} bekommen hast. Die Kirchensteuer vom Lohn zählt hier nicht.', fields: ['churchTaxPaid', 'churchTaxRefunded'], when: (c) => !!c.profile.religion && c.profile.religion !== 'VD' },
    ],
  },
  {
    title: 'Geldanlage und Krypto', icon: 'show_chart',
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
      { id: 'othersales', kind: 'yesno', title: 'Hast du außerhalb deiner Konten etwas innerhalb eines Jahres gekauft und verkauft?', short: 'Andere Verkäufe', lead: 'Zum Beispiel Goldmünzen oder Coins auf einem Konto, das hier fehlt. Was auf deinen Konten in der App liegt, zählt schon. Auto und Möbel zählen nicht.', fields: ['otherPrivateSales'], when: has('CryptoSpot') },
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

/** Ob alle Stammdaten einer Frage vorhanden sind. */
export const profileComplete = (q: Question, p: ProfileData): boolean => (q.profile ?? []).every((k) => filled(p[k]));

/** Welche Fragen zur Person passen. Was beim Öffnen schon im Profil stand, wird nicht noch einmal gefragt. */
export function stepsFor(c: Situation, known: ReadonlySet<string>): Step[] {
  return ALL.filter(({ question: q }) => (q.when?.(c) ?? true) && !(q.kind === 'profile' && known.has(q.id) && !c.inputs.answers?.[q.id]));
}

/** Fragen zu Stammdaten, die im Profil schon vollständig beantwortet sind. */
export const knownFrom = (p: ProfileData): ReadonlySet<string> => new Set(ALL.filter(({ question: q }) => q.kind === 'profile' && profileComplete(q, p)).map((s) => s.question.id));

/** Alle Angaben, die zu einer Frage gehören; ein „Nein“ leert sie. */
export const keysOf = (q: Question): (keyof ReturnInputs)[] => [...(q.fields ?? []), ...(q.rare ?? []), ...(q.picks ?? []), ...(q.flag ? [q.flag] : []), ...(q.kind === 'children' ? ['children' as const] : [])];

export const hasValues = (q: Question, c: Situation): boolean =>
  [...(q.fields ?? []), ...(q.rare ?? [])].some((k) => amount(c, k) !== null) || (q.picks ?? []).some((k) => filled(c.inputs[k])) || (!!q.flag && c.inputs[q.flag] === true)
  || (q.kind === 'children' && (c.inputs.children ?? []).length > 0);

/** Ob genug eingetragen ist, damit die Antwort zählt. */
export const hasEnough = (q: Question, c: Situation): boolean => (q.kind === 'children' ? hasValues(q, c) && c.inputs.children!.every((k) => !!k.name && !!k.birthDate) : q.needsAll ? (q.fields ?? []).every((k) => amount(c, k) !== null) : hasValues(q, c));

/** Gespeicherte Antwort. Wer Beträge schon anders eingetragen hat, etwa über Belege, muss sie nicht noch einmal bestätigen. */
export function answerOf(q: Question, c: Situation): Answer | null {
  const saved = c.inputs.answers?.[q.id];
  if (saved === 'carried') return saved;
  if (q.kind === 'wages') return amount(c, 'grossWage') !== null ? (saved === 'later' ? 'later' : 'done') : saved === 'later' ? 'later' : null;
  // Ein Ja mit halben Angaben bleibt vorgemerkt, sonst fehlte der Betrag unbemerkt.
  if (['yesno', 'children'].includes(q.kind) && saved !== 'no' && hasValues(q, c)) return hasEnough(q, c) ? (saved ?? 'yes') : 'later';
  return saved ?? null;
}

export const isOpen = (q: Question, c: Situation): boolean => [null, 'later', 'carried'].includes(answerOf(q, c));

/** Ab so vielen offenen Ja-Nein-Fragen eines Kapitels fragt die App zuerst gesammelt. */
const ENOUGH_TO_BUNDLE = 3;

/** Die noch unberührten Ja-Nein-Fragen im Kapitel dieser Frage, wenn sich eine Sammelfrage dafür rechnet; sonst leer. */
export function bundleOf(steps: Step[], id: string, c: Situation): Step[] {
  const at = steps.find((s) => s.question.id === id);
  if (!at?.question.tick || answerOf(at.question, c) !== null) return [];
  const same = steps.filter((s) => s.chapter === at.chapter && s.question.tick && answerOf(s.question, c) === null);
  return same.length >= ENOUGH_TO_BUNDLE ? same : [];
}

/** Anteil der beantworteten Fragen; Vorgemerktes zählt nicht als beantwortet. */
export function progressOf(steps: Step[], c: Situation): number {
  return steps.length === 0 ? 0 : Math.round((steps.filter((s) => !isOpen(s.question, c)).length / steps.length) * 100);
}

/** Kurze Antwort für die Übersicht: „Nein“, „25 km, 220 Tage“ oder „Später“. */
export function shortAnswer(q: Question, c: Situation): string {
  const answer = answerOf(q, c);
  if (answer === 'later') return 'Für später';
  if (answer === 'carried') return 'Vorjahr, bitte prüfen';
  if (answer === null) return 'Offen';
  if (answer === 'no') return 'Nein';
  if (q.kind === 'income') {
    const n = [...c.areas].filter((a) => a !== 'Expenses').length + (c.inputs.otherIncomeKinds ?? []).length;
    return `${n} ausgewählt`;
  }
  if (q.kind === 'wages') return `${formatAmount(amount(c, 'grossWage'))} € brutto`;
  if (q.kind === 'children') return (c.inputs.children ?? []).map((k) => k.name).join(', ');
  if (q.flag) return 'Ja';
  if (q.picks) return q.picks.filter((k) => filled(c.inputs[k]) && c.inputs[k] !== 'None').map((k) => k === 'careGrade' ? `Pflegegrad ${c.inputs[k]}` : k === 'disabilityGrade' ? `Grad ${c.inputs[k]}` : PICKS[k].options!.find((o) => o[0] === c.inputs[k])![1]).join(', ');
  const values = (q.fields ?? []).map((k) => ({ f: field(k), value: c.inputs[k] ?? null })).filter((x) => x.value !== null);
  return values.length ? values.slice(0, 2).map(({ f, value }) => f.unit === 'Jahr' ? `seit ${value}` : `${formatAmount(value, !!f.unit)} ${f.unit ?? '€'}`).join(', ') : 'Erledigt';
}

/** Hier gibt es keinen Beleg: Die Tage stehen im eigenen Kalender. Kinder und Lohnersatz kennt das Finanzamt. */
const WITHOUT_PROOF: ReadonlySet<string> = new Set(['commute', 'homeoffice', 'children', 'benefits']);

/** Ob sich zu einer Frage Belege aufheben lassen. */
export const takesReceipts = (q: Question): boolean => ['yesno', 'children'].includes(q.kind) && !q.flag;

/** Fragen mit Beträgen, zu denen noch kein Beleg aufgehoben ist. */
export const withoutReceipt = (steps: Step[], c: Situation, receipts: Receipt[]): Question[] =>
  steps.map((s) => s.question).filter((q) => takesReceipts(q) && !WITHOUT_PROOF.has(q.id) && answerOf(q, c) !== 'no' && hasValues(q, c) && !receipts.some((r) => r.question === q.id));

export const inYear = (text: string, year: number): string => text.replaceAll('{jahr}', String(year));

/** Übliche Arbeitswochen im Jahr: 52 abzüglich Urlaub, Feiertage und Krankheit. */
export const WORK_WEEKS = 46;
