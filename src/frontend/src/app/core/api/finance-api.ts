import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { WealthClass } from './wealth-api';

export type PaymentCategory =
  | 'Housing' | 'Groceries' | 'EatingOut' | 'Transport' | 'Travel' | 'Shopping' | 'Digital' | 'Leisure' | 'Health' | 'Insurance' | 'Education' | 'Government' | 'Cash' | 'Other' | 'Unknown' | 'Gifts' | 'Loans' | 'Pets' | 'Repayment' | 'Income' | 'Moved' | 'Saving' | 'Borrowed';
/** Woran die App die Kategorie erkannt hat; `ThisPayment` und `Merchant` sind eigene Angaben, `Likely` ist aus Zweck, Betrag und Häufigkeit eingeschätzt. */
export type CategoryBasis = 'None' | 'ThisPayment' | 'Merchant' | 'MerchantCode' | 'Name' | 'Ai' | 'Likely';

/** `amount` in Euro, negativ heißt bezahlt; `alike`: Zahlungen beim selben Händler. */
export interface Payment { id: string; accountId: string; day: string; amount: number; merchant: string | null; purpose: string | null; category: PaymentCategory; basis: CategoryBasis; alike: number; /** Laden über alle Filialen. */ shop?: Shop | null; /** Eigene Überweisung. */ move?: OwnMove | null; /** Trägt einen eigenen Namen. */ named?: boolean; /** An einen Menschen: Jede Zahlung steht für sich. */ private?: boolean; /** Reihe gleicher Beträge an denselben Menschen; eine Antwort genügt. */ series?: boolean }
/** `other`: das andere eigene Konto; `otherDay`: Buchungstag dort; `likely`: nur Betrag und Zeitraum passen. */
export interface OwnMove { other: string | null; otherDay: string | null; basis: 'Iban' | 'SameDay' | 'Later'; likely: boolean }
/** Bankkonto, auf dem das Einkommen ankommt; `chosen`: vom Nutzer festgelegt, sonst erkannt. */
export interface MainAccount { accountId: string; chosen: boolean; banks: string[] }
/** `service`: nur der Zahlungsdienst ist bekannt, nicht der Laden dahinter. */
export interface Shop { key: string; name: string; service?: boolean }
/** `month` ist sein erster Tag; `spent` positiv, Erstattungen schon abgezogen; `saved`: zur Seite gelegt, abzüglich Zurückgeholtem. */
export interface SpendingMonth { month: string; spent: Partial<Record<PaymentCategory, number>>; income: number; saved?: number }
/** `knownUntil`: bis dahin fehlt keine Zahlung; `bankSince`: erster Umsatz eines verbundenen Bankkontos; `withoutValue`: Umsätze in fremder Währung, sie zählen nicht mit. */
export interface SpendingView {
  months: SpendingMonth[]; payments: Payment[]; knownUntil: string; bankSince: string | null; withoutValue: number;
  regular: RegularPayment[]; doubles: DoublePayment[]; /** Ausgeblendetes: `regular:…`, `raised:…`, `double:…`. */ dismissed: string[]; main?: MainAccount | null; /** `null` ohne Bankumsätze. */ saving?: SavingView | null;
}

/** Vom Schlechtesten zum Besten. */
export type SavingLevel = 'Missed' | 'Under' | 'Close' | 'Kept';
/** `left`: nicht ausgegeben; `rate` und Ziel `target` sind `null` ohne Einkommen oder Ziel; `rate` 0,2 = 20 %. */
export interface SavingMonth { month: string; income: number; spent: number; left: number; rate: number | null; target: number | null; level: SavingLevel | null }
/** Laufender Monat. `end`: geschätzt am Monatsende; `due`: Verträge, die noch kommen; `room`: darf es noch sein, negativ heißt schon darüber; `before`: bis zum selben Tag im Monat davor. */
export interface SavingNow { until: string; spent: number; due: number; everyday: number; end: SavingMonth; room: number | null; daysLeft: number; /** Bis `until`, vergleichbar mit `before`. */ spentUntil: number; before: number | null }
/** Sparziel in `percent` oder `eur`. `usual`: Schnitt der vollen Monate; `limit`: so viel darf ein üblicher Monat kosten; `drift`: letztes halbes Jahr gegen das davor; `savesAfter`: Tage vom Gehalt bis zum Sparen. */
export interface SavingView {
  percent: number | null; eur: number | null; income: number | null; usual: number | null; limit: number | null; months: SavingMonth[]; now: SavingNow | null; fixed: number | null;
  drift: { incomeBefore: number; incomeNow: number; spentBefore: number; spentNow: number } | null; savesAfter: number | null; /** Feste Überweisungen auf eigene Konten, größter Betrag zuerst. */ standing?: StandingSaving[];
  /** `eur` stammt aus `standing`, nicht vom Nutzer. */ automatic?: boolean; /** Der Nutzer will kein Ziel. */ off?: boolean;
}
/** `Fixed`: immer derselbe Betrag; `Share`: immer derselbe Anteil vom Einkommen; `Varying`: fast jeden Monat, aber verschieden viel. */
export type SavingPattern = 'Fixed' | 'Share' | 'Varying';
/** Seit `since` regelmäßig zurückgelegt, umgerechnet auf den Monat. `each`: je Mal, bei `Share` der Anteil. `kept`: davon nicht wieder ausgegeben oder zurückgeholt; `bookedUntil`: so weit reichen die Buchungen dort; `use`: was daraus wurde, `left` negativ heißt, es wurde auch früheres Guthaben verwendet. */
/** `regular`: gehört zum festen Betrag. */
export interface SavingTransfer { day: string; amount: number; regular: boolean }
export interface StandingSaving {
  pattern?: SavingPattern; rhythm?: Rhythm; each?: number;
  /** Im Schnitt je Monat einzeln dazu überwiesen und dort wieder ausgegeben. */ extra?: number; returned?: number; /** Die letzten Überweisungen, neueste zuerst. */ transfers?: SavingTransfer[];
  accountId: string | null; name: string | null; since: string; perMonth: number; kept: number; bookedUntil: string | null;
  use: { until: string; paidIn: number; invested: number; spent: number; back: number; left: number } | null;
}
/** Woraus die Kosten bestehen, je Monat. `trips` und `largeCount`: Anzahl in `months` Monaten. */
export interface CostMakeup { fixed: number; everyday: number; travel: number; trips: number; large: number; largeCount: number; months: number; /** Ab hier ist eine Zahlung für diesen Haushalt groß. */ largeFrom: number }
/** `off`: gar kein Ziel, auch kein erkanntes. Ohne alles gilt, was die App erkennt. */
export interface SavingAgreement { percent: number | null; eur: number | null; off?: boolean }

export type Rhythm = 'Weekly' | 'TwoWeekly' | 'FourWeekly' | 'Monthly' | 'TwoMonthly' | 'Quarterly' | 'HalfYearly' | 'Yearly';
/** Kommt in festem Abstand wieder. `amount` und `perYear` negativ heißt bezahlt; `fixed`: immer derselbe Betrag; `next`: voraussichtlich; `step`: letzte Preisänderung. */
export interface RegularPayment {
  id: string; merchant: string; category: PaymentCategory; rhythm: Rhythm; amount: number; perYear: number; fixed: boolean; count: number; first: string; last: string; next: string; ended: boolean;
  step: { from: number; to: number; since: string } | null;
  /** So viele Raten fehlen noch, bis Geliehenes zurückgezahlt ist. */ left?: number | null;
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
export type MoneyStepKind = 'Cushion' | 'Debt' | 'DatedGoal' | 'Reserve' | 'Goal' | 'Rest';
/** Schritt, in den das freie Geld der Reihe nach geht. `missing`: 0 heißt erledigt; `perMonth` gilt im ersten Monat `from`; `from` ist `null`, wenn er erledigt ist oder nie an die Reihe kommt. */
export interface MoneyStep { kind: MoneyStepKind; name: string | null; missing: number | null; perMonth: number; from: string | null; doneFrom: string | null; late: boolean; goalId: string | null; rate: number | null }
/** Voraussichtlicher Monat, wenn alles bleibt wie bisher. `due`: Verträge, die dann fällig werden; in acht von zehn Fällen bleibt zwischen `low` und `high` übrig. */
export interface ForecastMonth { month: string; income: number; due: number; spent: number; left: number; low: number; high: number }
/** `months`: zwölf volle Monate ab dem nächsten; `basis`: aus so vielen vollen Monaten gelernt; `checks`: nachgerechnete frühere Monate, wie viele in der Spanne lagen. */
export interface SavingForecast { months: ForecastMonth[]; basis: number; checks: { count: number; hits: number } | null }

/** Euro im Monat; `null` heißt unbekannt. `months`: volle Monate, aus denen gerechnet ist; `readyFrom`: ab dann sind es voraussichtlich genug; `saving` ist in `free` enthalten. */
export interface BudgetView {
  months: number; from: string | null; to: string | null; readyFrom: string | null; income: number | null; incomeStated: boolean; measuredIncome: number | null;
  fixed: number | null; everyday: number | null; rare: number | null; costs: number | null; free: number | null; saving: number; reserveMonths: number; /** Von der App bemessen. */ reserveAutomatic?: boolean; reserve: ReserveState | null; goals: GoalState[]; refreshing: boolean;
  /** `null`, solange Einkommen, Kosten oder Guthaben fehlen. */ outlook: LiquidityView | null; steps: MoneyStep[]; makeup?: CostMakeup | null; /** `null` ohne Einkommen oder mit weniger als drei vollen Monaten. */ forecast?: SavingForecast | null;
}
export type IdeaKind = 'Subscription' | 'Compare' | 'BankFees' | 'TradingFees' | 'Funding' | 'TaxAllowance' | 'Habit' | 'OwnHabit' | 'Rise' | 'Cheaper';
/** Früher angenommen; neu entstehen diese Vorschläge nicht mehr. */
export type FormerIdeaKind = 'LossSale' | 'FreeLimit';
/** Vorschlag aus eigenen Zahlen. `amount`: worum es geht; `gain`: höchstens zu holen, `null`, wenn das vorab niemand wissen kann; `count`: Zahl der Gebühren. */
export interface Idea { id: string; kind: IdeaKind; name: string | null; amount: number; gain: number | null; year: number | null; accountId: string | null; count: number | null; category?: PaymentCategory | null; proof?: IdeaProof | null }
/** Welche Monate, Läden und Tage hinter einem Vorschlag stecken. `marked`: beim Anstieg die letzten drei Monate, sonst die eigenen günstigen; `more`: weitere Läden, die weniger ausmachen. */
export interface IdeaProof { months: { month: string; spent: number; marked: boolean }[]; shops: ProofShop[]; more: number }
/** `now` und `before`: im Monat; `before` ist `null`, wo es nichts zu vergleichen gibt. `payments`: die neuesten von `count`. */
export interface ProofShop { name: string | null; now: number; before: number | null; count: number; payments: { day: string; amount: number }[] }
/** `perYear`: Kosten im Jahr, als der Vorschlag angenommen wurde; `gain`: was damals höchstens zu holen war; `saved`: seitdem weniger bezahlt. `Done` lässt sich nicht nachmessen. */
export interface AcceptedIdea { id: string; kind: IdeaKind | FormerIdeaKind; name: string | null; on: string; perYear: number; outcome: 'Unknown' | 'TooEarly' | 'Unchanged' | 'Saved' | 'Done'; saved: number | null; gain?: number | null; category?: PaymentCategory | null }
export interface IdeasView { open: Idea[]; accepted: AcceptedIdea[]; hidden: Idea[]; refreshing: boolean }
export type HintKind = 'Shortfall' | 'Double' | 'Due' | 'Raised' | 'GoalLate' | 'Idea' | 'IncomeLow' | 'Slipping' | 'ReviewDue';
/** `amount`: was fehlt, abgebucht wird, im Jahr mehr kostet oder je Monat nötig wäre; `likely`: das Guthaben reicht voraussichtlich nicht, sonst nur möglicherweise. */
export interface Hint { id: string; kind: HintKind; name: string | null; amount: number | null; day: string | null; likely: boolean; idea: Idea | null }
/** `last`: letzter voller Monat; `hints`: höchstens drei, das Dringendste zuerst. */
export interface HintsView { /** Ausgaben, die nur der Nutzer zuordnen kann. */ unclear?: { count: number; spent: number } | null; bank: boolean; free: number | null; readyFrom: string | null; last: { month: string; left: number } | null; hints: Hint[]; refreshing: boolean; /** Laufender Monat; `null` ohne vereinbarte Sparrate. */ saving?: SavingMonth | null }
/** Klassen der Beratung; `Cash` umfasst auch Geldmarktfonds, `Gold` alle Edelmetalle. */
export type MoneyKind = 'Cash' | 'Bonds' | 'Stocks' | 'Gold' | 'Crypto';
/** `cash`: sofort verfügbar; `tied`: Immobilien und sonstiger Besitz; `debts` positiv; `unpriced`: ohne Wert, nicht mitgezählt. */
export interface BalanceView { cash: number; invested: number; tied: number; debts: number; net: number; kinds: { kind: MoneyKind; value: number }[]; unpriced: string[] }
export type CheckTopic = 'Standing' | 'Surplus' | 'Safety' | 'Goals' | 'Routine' | 'Growth';
/** `Open`: Es fehlt eine Angabe, oder die App weiß es noch nicht. */
export type CheckState = 'Good' | 'Open' | 'Watch' | 'Urgent';
export type CheckReason =
  | 'Fine' | 'NotKnown' | 'DebtsExceed' | 'NothingLeft' | 'BelowAgreement' | 'FromSavings' | 'LowRate' | 'HighFixed' | 'NoCushion' | 'DearDebt' | 'ReserveShort' | 'NoGoals' | 'GoalLate' | 'NoRoutine' | 'SavesLate' | 'Creep' | 'IncomeBehind';
/** `value` und `target` je nach Grund in Euro, Monaten, Tagen oder als Anteil. */
export interface Check { topic: CheckTopic; state: CheckState; reason: CheckReason; value: number | null; target: number | null; name: string | null; readyFrom: string | null }
/** `next`: was am meisten bringt, das Wichtigste zuerst, höchstens drei. */
export interface CheckupView { checks: Check[]; next: CheckTopic[] }
export type CoverKind = 'Liability' | 'Disability' | 'TermLife' | 'Health' | 'Building' | 'Car' | 'Household';
/** `stated`: eigene Angabe; `seen`: letzter erkannter Beitrag; `perYear`: in zwölf Monaten bezahlt. */
export interface Cover { kind: CoverKind; state: 'Has' | 'Missing' | 'Unknown'; stated: boolean; seen: string | null; perYear: number | null }
export interface OpenDebt { name: string; remaining: number; rate: number; payment: number }
/** `small`: kleine Zusatzversicherungen; `perYear`: alle erkannten Beiträge in zwölf Monaten. */
export interface ProtectionView { covers: Cover[]; small: { name: string; perYear: number }[]; perYear: number; debts: OpenDebt[] }
export type ReviewSpan = 'Month' | 'Quarter' | 'Year';
export type ReviewTopic = 'Saved' | 'Reserve' | 'Goals' | 'Raised' | 'Income' | 'Covers';
/** `ok`: `null` heißt, das weiß nur der Nutzer; `value` und `target` je nach Punkt in Euro, Monaten, als Anzahl oder Anteil. */
export interface ReviewPoint { topic: ReviewTopic; ok: boolean | null; value: number | null; target: number | null; name: string | null }
/** Reinvermögen damals und heute. `saved`: davon selbst übrig behalten; `new`: damals noch nicht erfasst, also kein echter Zuwachs. */
export interface WorthChange { since: string; before: number; now: number; saved: number | null; new: WealthClass[] }
/** `next`: `null`, solange es noch nie erledigt wurde. */
export interface ReviewSlot { span: ReviewSpan; last: string | null; next: string | null; due: boolean; points: ReviewPoint[]; worth: WorthChange | null }
/** Fahrplan, Bilanz, Versicherungen und Schulden, Prüftermine; nur mit Bankumsätzen. */
export interface AdviceView { checkup: CheckupView; balance: BalanceView; protection: ProtectionView; reviews: ReviewSlot[]; refreshing: boolean }

/** Ohne `income` gelten die gemessenen Einnahmen. */
/** `reserveMonths` `null`: Die App bemisst die Reserve selbst. */
export interface PlanSettings { income: number | null; reserveMonths: number | null }

/** Finanzplan: Ausgaben mit Kategorien. Nur Anzeige, geht nie in Steuer oder Report ein. */
@Injectable({ providedIn: 'root' })
export class FinanceApi {
  private readonly http = inject(HttpClient);

  /** `null` ohne Zahlungen. */
  spending(): Observable<SpendingView | null> {
    return this.http.get<SpendingView | null>('/api/finance/spending');
  }

  /** `all`: für alle Zahlungen bei diesem Händler, auch künftige; ohne Kategorie gilt wieder, was die App erkennt. */
  assign(paymentId: string, category: PaymentCategory | null, all: boolean, name?: string, same?: boolean): Observable<unknown> {
    return this.http.put('/api/finance/categories', { paymentId, category, all, name, same });
  }

  /** `null` ohne Bankumsätze. */
  plan(): Observable<BudgetView | null> {
    return this.http.get<BudgetView | null>('/api/finance/plan');
  }

  savePlan(settings: PlanSettings): Observable<unknown> {
    return this.http.put('/api/finance/plan', settings);
  }

  /** Ohne Prozentsatz und Betrag gilt, was die App selbst erkennt. */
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

  /** Ohne `has` gilt wieder, was die Umsätze sagen. */
  saveCover(kind: CoverKind, has: boolean | null): Observable<unknown> {
    return this.http.put('/api/finance/advice/covers', { kind, has });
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
