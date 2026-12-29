import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { WealthClass } from './wealth-api';

export type PaymentCategory =
  | 'Housing' | 'Groceries' | 'EatingOut' | 'Transport' | 'Travel' | 'Shopping' | 'Digital' | 'Leisure' | 'Health' | 'Insurance' | 'Education' | 'Government' | 'Cash' | 'Other' | 'Unknown' | 'Income' | 'Moved' | 'Saving';
/** Woran die App die Kategorie erkannt hat; `ThisPayment` und `Merchant` sind eigene Angaben. */
export type CategoryBasis = 'None' | 'ThisPayment' | 'Merchant' | 'MerchantCode' | 'Name';

/** `amount` in Euro, negativ heißt bezahlt; `alike`: Zahlungen beim selben Händler. */
export interface Payment { id: string; accountId: string; day: string; amount: number; merchant: string | null; purpose: string | null; category: PaymentCategory; basis: CategoryBasis; alike: number; /** Laden über alle Filialen. */ shop?: Shop | null; /** Eigene Überweisung. */ move?: OwnMove | null }
/** `other`: das andere eigene Konto; `otherDay`: Buchungstag dort; `likely`: nur Betrag und Zeitraum passen. */
export interface OwnMove { other: string | null; otherDay: string | null; basis: 'Iban' | 'SameDay' | 'Later'; likely: boolean }
/** Bankkonto, auf dem das Einkommen ankommt; `chosen`: vom Nutzer festgelegt, sonst erkannt. */
export interface MainAccount { accountId: string; chosen: boolean; banks: string[] }
export interface Shop { key: string; name: string }
/** `month` ist sein erster Tag; `spent` positiv, Erstattungen schon abgezogen; `saved`: zur Seite gelegt, abzüglich Zurückgeholtem. */
export interface SpendingMonth { month: string; spent: Partial<Record<PaymentCategory, number>>; income: number; saved?: number }
/** `knownUntil`: bis dahin fehlt keine Zahlung; `bankSince`: erster Umsatz eines verbundenen Bankkontos; `withoutValue`: Umsätze in fremder Währung, sie zählen nicht mit. */
export interface SpendingView {
  months: SpendingMonth[]; payments: Payment[]; knownUntil: string; bankSince: string | null; withoutValue: number;
  regular: RegularPayment[]; doubles: DoublePayment[]; /** Ausgeblendetes: `regular:…`, `raised:…`, `double:…`. */ dismissed: string[]; main?: MainAccount | null; /** `null` ohne Bankumsätze. */ saving?: SavingView | null;
}

/** Vom Schlechtesten zum Besten. */
export type SavingLevel = 'Missed' | 'Under' | 'Close' | 'Kept';
/** `left`: nicht ausgegeben; `rate` und Ziel `target` sind `null` ohne Einkommen oder Vereinbarung; `rate` 0,2 = 20 %. */
export interface SavingMonth { month: string; income: number; spent: number; left: number; rate: number | null; target: number | null; level: SavingLevel | null }
/** Laufender Monat. `end`: geschätzt am Monatsende; `due`: Verträge, die noch kommen; `room`: darf es noch sein, negativ heißt schon darüber; `before`: bis zum selben Tag im Monat davor. */
export interface SavingNow { until: string; spent: number; due: number; everyday: number; end: SavingMonth; room: number | null; daysLeft: number; /** Bis `until`, vergleichbar mit `before`. */ spentUntil: number; before: number | null }
/** Vereinbarte Sparrate in `percent` oder `eur`. `usual`: Schnitt der vollen Monate; `limit`: so viel darf ein üblicher Monat kosten; `drift`: letztes halbes Jahr gegen das davor; `savesAfter`: Tage vom Gehalt bis zum Sparen. */
export interface SavingView {
  percent: number | null; eur: number | null; income: number | null; usual: number | null; limit: number | null; months: SavingMonth[]; now: SavingNow | null; fixed: number | null;
  drift: { incomeBefore: number; incomeNow: number; spentBefore: number; spentNow: number } | null; savesAfter: number | null;
}
export interface SavingAgreement { percent: number | null; eur: number | null }

export type Rhythm = 'Weekly' | 'Monthly' | 'Quarterly' | 'HalfYearly' | 'Yearly';
/** Kommt in festem Abstand wieder. `amount` und `perYear` negativ heißt bezahlt; `fixed`: immer derselbe Betrag; `next`: voraussichtlich; `step`: letzte Preisänderung. */
export interface RegularPayment {
  id: string; merchant: string; category: PaymentCategory; rhythm: Rhythm; amount: number; perYear: number; fixed: boolean; count: number; first: string; last: string; next: string; ended: boolean;
  step: { from: number; to: number; since: string } | null;
}
export interface DoublePayment { id: string; merchant: string; amount: number; first: string; second: string }

/** Sparziel. `by`: Termin; mit `accountId` zählt der Stand des Kontos statt `saved`. */
export interface GoalInput { id: string | null; name: string; target: number; by: string | null; saved: number; accountId: string | null }
/** `missing` und `saved` sind `null`, wenn der Stand des Kontos nicht bekannt ist; `perMonth`: nötig bis zum Termin; `fits`: ob das freie Geld reicht; `reached`: ohne Termin voraussichtlich ab diesem Monat. */
export interface GoalState { goal: GoalInput & { id: string; savedOn: string }; saved: number | null; missing: number | null; done: boolean; perMonth: number | null; fits: boolean | null; reached: string | null; overdue: boolean }
/** Guthaben am Ende eines Monats; in acht von zehn Fällen zwischen `low` und `high`; `due`: Verträge, die dann fällig werden. */
export interface LiquidityMonth { day: string; expected: number; low: number; high: number; due: number }
/** `months`: der laufende Monat und zwölf weitere; `checks`: nachgerechnete frühere Prognosen, wie viele in der Spanne lagen. */
export interface LiquidityView { today: string; cash: number; months: LiquidityMonth[]; checks: { count: number; hits: number } | null }
export interface ReserveState { cash: number; forGoals: number; available: number; months: number | null; targetMonths: number; target: number | null; missing: number | null }
export type MoneyStepKind = 'Cushion' | 'Debt' | 'DatedGoal' | 'Reserve' | 'Goal' | 'Invest';
/** Schritt, in den das freie Geld der Reihe nach geht. `missing`: 0 heißt erledigt; `perMonth` gilt im ersten Monat `from`; `from` ist `null`, wenn er erledigt ist oder nie an die Reihe kommt. */
export interface MoneyStep { kind: MoneyStepKind; name: string | null; missing: number | null; perMonth: number; from: string | null; doneFrom: string | null; late: boolean; goalId: string | null; rate: number | null }
/** Weltweit gestreute Aktien in Euro. `growth` und `swing` im Jahr (0,06 = 6 %); `worst`: größter Rückschlag, `back` ist `null`, solange er nicht aufgeholt ist; `inflation` in Prozent im Jahr. */
export interface LongRun { from: string; to: string; months: number; growth: number; swing: number; worst: { peak: string; low: string; fall: number; back: string | null }; inflation: number | null }
/** `securities`: Wertpapiere heute; `invested`: im Schnitt der letzten zwölf Monate im Monat angelegt. */
export interface GrowthView { run: LongRun; securities: number | null; invested: number | null; refreshing: boolean }

/** Euro im Monat; `null` heißt unbekannt. `months`: volle Monate, aus denen gerechnet ist; `readyFrom`: ab dann sind es voraussichtlich genug; `saving` ist in `free` enthalten. */
export interface BudgetView {
  months: number; from: string | null; to: string | null; readyFrom: string | null; income: number | null; incomeStated: boolean; measuredIncome: number | null;
  fixed: number | null; everyday: number | null; rare: number | null; costs: number | null; free: number | null; saving: number; reserveMonths: number; reserve: ReserveState | null; goals: GoalState[]; refreshing: boolean;
  /** `null`, solange Einkommen, Kosten oder Guthaben fehlen. */ outlook: LiquidityView | null; steps: MoneyStep[];
}
export type IdeaKind = 'Subscription' | 'Compare' | 'BankFees' | 'TradingFees' | 'Funding' | 'TaxAllowance' | 'LossSale' | 'FreeLimit' | 'Habit' | 'OwnHabit' | 'Rise' | 'Cheaper';
/** Vorschlag aus eigenen Zahlen. `amount`: worum es geht; `gain`: höchstens zu holen, `null`, wenn das vorab niemand wissen kann; `part`: Teil, der sich mit dem Bestand nutzen ließe; `count`: Zahl der Gebühren. */
export interface Idea { id: string; kind: IdeaKind; name: string | null; amount: number; gain: number | null; part: number | null; year: number | null; accountId: string | null; count: number | null; uncertain: boolean; category?: PaymentCategory | null }
/** `perYear`: Kosten im Jahr, als der Vorschlag angenommen wurde; `saved`: seitdem weniger bezahlt. `Done` lässt sich nicht nachmessen. */
export interface AcceptedIdea { id: string; kind: IdeaKind; name: string | null; on: string; perYear: number; outcome: 'Unknown' | 'TooEarly' | 'Unchanged' | 'Saved' | 'Done'; saved: number | null; category?: PaymentCategory | null }
export interface IdeasView { open: Idea[]; accepted: AcceptedIdea[]; hidden: Idea[]; refreshing: boolean }
export type HintKind = 'Shortfall' | 'Double' | 'Due' | 'Raised' | 'GoalLate' | 'Idea' | 'IncomeLow' | 'Slipping' | 'ReviewDue';
/** `amount`: was fehlt, abgebucht wird, im Jahr mehr kostet oder je Monat nötig wäre; `likely`: das Guthaben reicht voraussichtlich nicht, sonst nur möglicherweise. */
export interface Hint { id: string; kind: HintKind; name: string | null; amount: number | null; day: string | null; likely: boolean; idea: Idea | null }
/** `last`: letzter voller Monat; `hints`: höchstens drei, das Dringendste zuerst. */
export interface HintsView { bank: boolean; free: number | null; readyFrom: string | null; last: { month: string; left: number } | null; hints: Hint[]; refreshing: boolean; /** Laufender Monat; `null` ohne vereinbarte Sparrate. */ saving?: SavingMonth | null }
/** Klassen der Beratung; `Cash` umfasst auch Geldmarktfonds, `Gold` alle Edelmetalle. */
export type MoneyKind = 'Cash' | 'Bonds' | 'Stocks' | 'Gold' | 'Crypto';
/** `cash`: sofort verfügbar; `tied`: Immobilien und sonstiger Besitz; `debts` positiv; `lump`: größte einzelne Aktie oder größter Coin mit Anteil an Geld und Angelegtem; `unpriced`: ohne Wert, nicht mitgezählt. */
export interface BalanceView { cash: number; invested: number; tied: number; debts: number; net: number; kinds: { kind: MoneyKind; value: number }[]; lump: { name: string; kind: MoneyKind; value: number; share: number } | null; unpriced: string[] }
export type CheckTopic = 'Standing' | 'Surplus' | 'Safety' | 'Goals' | 'Investing' | 'Routine' | 'Growth';
/** `Open`: Es fehlt eine Angabe, oder die App weiß es noch nicht. */
export type CheckState = 'Good' | 'Open' | 'Watch' | 'Urgent';
export type CheckReason =
  | 'Fine' | 'NotKnown' | 'DebtsExceed' | 'NothingLeft' | 'BelowAgreement' | 'LowRate' | 'HighFixed' | 'NoCushion' | 'DearDebt' | 'CoverMissing' | 'ReserveShort' | 'CoversOpen' | 'NoGoals' | 'GoalLate' | 'Lump' | 'Idle' | 'OffPlan' | 'NoProfile' | 'NoRoutine' | 'SavesLate' | 'Creep' | 'IncomeBehind';
/** `value` und `target` je nach Grund in Euro, Monaten, Tagen oder als Anteil. */
export interface Check { topic: CheckTopic; state: CheckState; reason: CheckReason; value: number | null; target: number | null; name: string | null; covers: CoverKind[]; readyFrom: string | null }
/** `next`: was am meisten bringt, das Wichtigste zuerst, höchstens drei. */
export interface CheckupView { checks: Check[]; next: CheckTopic[] }
export type WorkKind = 'Employee' | 'CivilServant' | 'SelfEmployed' | 'Student' | 'Retired' | 'None';
export interface LifeFacts { work: WorkKind; dependants: boolean; home: boolean; car: boolean }
export type CoverKind = 'Liability' | 'Disability' | 'TermLife' | 'Health' | 'Building' | 'Car' | 'Household';
/** `stated`: eigene Angabe; `seen`: letzter erkannter Beitrag; `perYear`: in zwölf Monaten bezahlt. */
export interface Cover { kind: CoverKind; need: 'Must' | 'Advised' | 'Optional'; state: 'Has' | 'Missing' | 'Unknown'; stated: boolean; seen: string | null; perYear: number | null }
export interface OpenDebt { name: string; remaining: number; rate: number; payment: number }
/** `small`: kleine Zusatzversicherungen; `perYear`: alle erkannten Beiträge in zwölf Monaten. */
export interface ProtectionView { life: LifeFacts | null; covers: Cover[]; small: { name: string; perYear: number }[]; perYear: number; debts: OpenDebt[] }
/** Stufen der Aufteilung, von sicher bis schwankend. */
export type MixLevel = 'Savings' | 'Cautious' | 'Balanced' | 'Growth' | 'Bold';
export interface RiskAnswers { horizon: 'Short' | 'Middle' | 'Long' | 'VeryLong'; reaction: 'SellAll' | 'SellSome' | 'Wait' | 'BuyMore'; bearable: 'Nothing' | 'Tenth' | 'Fifth' | 'Third' | 'Half'; experience: 'Nothing' | 'Some' | 'Years'; income: 'Shaky' | 'Solid' | 'Safe' }
export type RiskQuestion = 'Horizon' | 'Reaction' | 'Bearable' | 'Experience' | 'Income';
/** `suggested`: aus den Antworten; `own`: selbst gewählt, geht vor; `limits`: was eine höhere Stufe verhindert. */
export interface ProfileView { answers: RiskAnswers | null; suggested: MixLevel | null; limits: RiskQuestion[]; own: MixLevel | null; level: MixLevel | null }
/** Gemessene Geschichte einer Stufe. `losses`: so oft stand nach 1, 3, 5 und 10 Jahren weniger da; `oneOff`: einmal gegen zwölf Raten nach einem Jahr. */
export interface MixRecord { level: MixLevel; weights: { stocks: number; bonds: number; cash: number; gold: number }; growth: number; swing: number; fall: number; losses: number[]; oneOff: { better: number; worstNow: number; worstSplit: number } }
export interface MixesView { from: string; to: string; months: number; mixes: MixRecord[] }
/** Beobachtet in den Buchungen; `contradicts`: passt nicht zur eigenen Antwort. */
export interface ConductView { futuresMonths: number; dipMonths: number; bought: number; sold: number; contradicts: boolean }
export interface AllocationRow { kind: MoneyKind; value: number; share: number; target: number; once: number; perMonth: number }
/** `base`: angelegt oder anlegbar, ohne Reserve; `off`: Klasse, die am weitesten vom Ziel weg ist; `months`: Weg ans Ziel allein über neue Beträge, `null`, wenn er zu lange dauert. */
export interface AllocationView { base: number; rows: AllocationRow[]; simple: boolean; repay: number; forGoals: number; once: number; perMonth: number; from: string | null; off: MoneyKind | null; months: number | null }
export interface GoalForm { id: string; name: string; by: string; months: number; level: MixLevel | null }
/** Kurs gemessen am eigenen Schnitt aus 200 Wochen; `rate`: Zins bei Anleihen und Tagesgeld. */
export interface MarketNote { kind: MoneyKind; mood: 'Cheap' | 'Usual' | 'Far' | null; toAverage: number | null; fromHigh: number | null; year: { low: number; high: number; up: number } | null; rate: number | null }
/** `crypto`: selbst gewählter Anteil; `plan`: `null` ohne Stufe oder ohne bekannte Reserve. */
export interface InvestingView { profile: ProfileView; crypto: number | null; conduct: ConductView | null; mixes: MixesView | null; plan: AllocationView | null; goals: GoalForm[]; markets: MarketNote[] }
export type ReviewSpan = 'Month' | 'Quarter' | 'Year';
export type ReviewTopic = 'Saved' | 'Reserve' | 'Goals' | 'Raised' | 'Mix' | 'Income' | 'Life' | 'Level';
/** `ok`: `null` heißt, das weiß nur der Nutzer; `value` und `target` je nach Punkt in Euro, Monaten, als Anzahl oder Anteil. */
export interface ReviewPoint { topic: ReviewTopic; ok: boolean | null; value: number | null; target: number | null; name: string | null }
/** Reinvermögen damals und heute. `saved`: davon selbst übrig behalten; `new`: damals noch nicht erfasst, also kein echter Zuwachs. */
export interface WorthChange { since: string; before: number; now: number; saved: number | null; new: WealthClass[] }
/** `next`: `null`, solange es noch nie erledigt wurde. */
export interface ReviewSlot { span: ReviewSpan; last: string | null; next: string | null; due: boolean; points: ReviewPoint[]; worth: WorthChange | null }
/** Finanzberater; nur mit Bankumsätzen. */
export interface AdviceView { checkup: CheckupView; balance: BalanceView; protection: ProtectionView; investing: InvestingView; reviews: ReviewSlot[]; refreshing: boolean }

/** Ohne `income` gelten die gemessenen Einnahmen. */
export interface PlanSettings { income: number | null; reserveMonths: number }

/** Finanzplan: Ausgaben mit Kategorien. Nur Anzeige, geht nie in Steuer oder Report ein. */
@Injectable({ providedIn: 'root' })
export class FinanceApi {
  private readonly http = inject(HttpClient);

  /** `null` ohne Zahlungen. */
  spending(): Observable<SpendingView | null> {
    return this.http.get<SpendingView | null>('/api/finance/spending');
  }

  /** `all`: für alle Zahlungen bei diesem Händler, auch künftige; ohne Kategorie gilt wieder, was die App erkennt. */
  assign(paymentId: string, category: PaymentCategory | null, all: boolean): Observable<unknown> {
    return this.http.put('/api/finance/categories', { paymentId, category, all });
  }

  /** `null` ohne Bankumsätze. */
  plan(): Observable<BudgetView | null> {
    return this.http.get<BudgetView | null>('/api/finance/plan');
  }

  savePlan(settings: PlanSettings): Observable<unknown> {
    return this.http.put('/api/finance/plan', settings);
  }

  /** Ohne Prozentsatz und Betrag gilt keine Vereinbarung. */
  saveRate(agreement: SavingAgreement): Observable<unknown> {
    return this.http.put('/api/finance/saving-rate', agreement);
  }

  /** Eigene Angabe zu etwas, das in keiner Zahlung einzeln steht. */
  addHabit(name: string, perMonth: number): Observable<unknown> {
    return this.http.post('/api/finance/habits', { name, perMonth });
  }

  deleteHabit(id: string): Observable<unknown> {
    return this.http.delete(`/api/finance/habits/${id}`);
  }

  /** Ohne Konto erkennt die App das Hauptkonto wieder selbst. */
  saveMain(accountId: string | null): Observable<unknown> {
    return this.http.put('/api/finance/main-account', { accountId });
  }

  saveGoal(goal: GoalInput): Observable<unknown> {
    return this.http.put('/api/finance/goals', goal);
  }

  deleteGoal(id: string): Observable<unknown> {
    return this.http.delete(`/api/finance/goals/${id}`);
  }

  /** `null`, solange die lange Geschichte fehlt. */
  growth(): Observable<GrowthView | null> {
    return this.http.get<GrowthView | null>('/api/finance/growth');
  }

  hints(): Observable<HintsView> {
    return this.http.get<HintsView>('/api/finance/hints');
  }

  ideas(): Observable<IdeasView> {
    return this.http.get<IdeasView>('/api/finance/ideas');
  }

  /** `null` ohne Bankumsätze. */
  advice(): Observable<AdviceView | null> {
    return this.http.get<AdviceView | null>('/api/finance/advice');
  }

  /** Freiwillig; `null` löscht die Angaben. */
  saveLife(life: LifeFacts | null): Observable<unknown> {
    return this.http.put('/api/finance/advice/life', { life });
  }

  /** Ohne `has` gilt wieder, was die Umsätze sagen. */
  saveCover(kind: CoverKind, has: boolean | null): Observable<unknown> {
    return this.http.put('/api/finance/advice/covers', { kind, has });
  }

  /** `null` löscht die Antworten. */
  saveRisk(answers: RiskAnswers | null): Observable<unknown> {
    return this.http.put('/api/finance/advice/risk', { answers });
  }

  /** Ohne Stufe gilt wieder die aus den Antworten. */
  saveLevel(level: MixLevel | null): Observable<unknown> {
    return this.http.put('/api/finance/advice/level', { level });
  }

  saveCrypto(share: number | null): Observable<unknown> {
    return this.http.put('/api/finance/advice/crypto', { share });
  }

  /** Wer das Jahr erledigt, hat auch Vierteljahr und Monat gesehen; zurück geht es einzeln. */
  saveReview(span: ReviewSpan, done: boolean): Observable<unknown> {
    return this.http.put('/api/finance/advice/reviews', { span, done });
  }

  /** Ab jetzt messen, was ein Vorschlag bringt, oder das zurücknehmen. */
  accept(id: string, accepted: boolean): Observable<unknown> {
    return this.http.put('/api/finance/accepted', { id, accepted });
  }

  /** Blendet einen Hinweis dauerhaft aus oder zeigt ihn wieder. */
  dismiss(id: string, dismissed: boolean): Observable<unknown> {
    return this.http.put('/api/finance/dismissed', { id, dismissed });
  }
}
