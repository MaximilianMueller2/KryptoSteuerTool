import { Component, DestroyRef, computed, effect, inject, signal, untracked } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Observable, Subscription } from 'rxjs';
import { Alert } from '../../../core/alert/alert';
import { AdviceView, BudgetView, FinanceApi, GoalInput, GrowthView, HintsView, IdeasView, LifeFacts, MixLevel, PlanSettings, RiskAnswers, SavingAgreement, SpendingView } from '../../../core/api/finance-api';
import { errorMessage } from '../../../core/api/ks-api';
import { StaleNotice } from '../../../core/freshness/stale-notice/stale-notice';
import { followUp } from '../../../core/live/follow-up';
import { remembered } from '../../../core/live/remembered';
import { OVERVIEW, PageView, currentParts, currentView, grouped } from '../../../core/navigation/current-view';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { ViewPart } from '../../../core/navigation/view-part/view-part';
import { ViewTabs } from '../../../core/navigation/view-tabs/view-tabs';
import { ConnectionStore } from '../../../core/stores/connection-store';
import { OverviewStore } from '../../../core/stores/overview-store';
import { BalanceSheet } from '../balance/balance-sheet';
import { BankStep } from '../bank-step/bank-step';
import { Budget } from '../budget/budget';
import { Assignment } from '../category-list/category-list';
import { CheckIn, ReviewDone } from '../check-in/check-in';
import { Checkup } from '../checkup/checkup';
import { Goals } from '../goals/goals';
import { Growth } from '../growth/growth';
import { Hints } from '../hints/hints';
import { Acceptance, Ideas } from '../ideas/ideas';
import { Investing } from '../investing/investing';
import { NewHabit } from '../levers/levers';
import { MoneyAi } from '../money-ai/money-ai';
import { leversOf } from '../levers/levers-view';
import { Paths } from '../paths/paths';
import { Planning } from '../planning/planning';
import { CoverAnswer, Protection } from '../protection/protection';
import { Dismissal, Regular } from '../regular/regular';
import { regularOf } from '../regular/regular-view';
import { Review } from '../review/review';
import { RiskProfile } from '../risk-profile/risk-profile';
import { reviewable } from '../review/review-view';
import { Spending } from '../spending/spending';
import { MoneySteps } from '../steps/money-steps';

/** Finanzplan: was frei ist und wohin das Geld geht. Grundlage sind die Bankkonten; ohne sie steht zuerst der Weg dorthin. */
@Component({
  selector: 'ks-finance-page',
  imports: [Alert, BalanceSheet, BankStep, Budget, CheckIn, Checkup, Goals, Growth, Hints, Ideas, Investing, MatIconModule, MatProgressBarModule, MoneyAi, MoneySteps, NextPage, Paths, Planning, Protection, Regular, Review, RiskProfile, Spending, StaleNotice, ViewPart, ViewTabs],
  templateUrl: './finance-page.html',
})
export class FinancePage {
  private readonly api = inject(FinanceApi);
  private readonly connections = inject(ConnectionStore);
  protected readonly store = inject(OverviewStore);

  protected readonly view = remembered<SpendingView>('spending');
  protected readonly state = signal<'loading' | 'ready' | 'failed'>(this.view() ? 'ready' : 'loading');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  private readonly loadError = signal<string | null>(null);
  protected readonly problem = () => this.error() ?? this.loadError();
  /** Eine geschlossene Störung beim Laden bleibt bekannt, sonst hieße es wieder, die Zahlen seien unterwegs. */
  protected readonly closed = signal<string | null>(null);
  private readonly requests: Record<string, Subscription> = {};

  /** Freies Geld, Reserve und Ziele; nur mit Bankumsätzen. */
  protected readonly plan = remembered<BudgetView>('finance-plan');
  private readonly takePlan = followUp<BudgetView | null>((p) => !!p?.refreshing, () => this.api.plan(), (p) => this.plan.set(p));

  /** Fahrplan, Bilanz, Absicherung und Anlegen; nur mit Bankumsätzen. */
  protected readonly advice = remembered<AdviceView>('finance-advice');
  private readonly takeAdvice = followUp<AdviceView | null>((a) => !!a?.refreshing, () => this.api.advice(), (a) => this.advice.set(a));

  /** Vorschläge; Gebühren und Steuern gibt es auch ohne Bank. */
  protected readonly ideas = remembered<IdeasView>('finance-ideas');
  private readonly takeIdeas = followUp<IdeasView>((i) => i.refreshing, () => this.api.ideas(), (i) => this.ideas.set(i));

  /** Die drei wichtigsten Hinweise; ohne Bank stehen sie nur auf der Startseite. */
  protected readonly hints = remembered<HintsView>('finance-hints');
  private readonly takeHints = followUp<HintsView>((h) => h.refreshing, () => this.api.hints(), (h) => this.hints.set(h));

  /** Lange Sicht; sie erscheint, sobald es etwas anzulegen gibt. */
  protected readonly growth = remembered<GrowthView>('finance-growth');
  private readonly takeGrowth = followUp<GrowthView | null>((g) => !!g?.refreshing, () => this.api.growth(), (g) => this.growth.set(g));

  /** Grundlage für den Vergleich der Wege; `null`, solange nichts übrig bleibt oder noch etwas fehlt. */
  protected readonly pathInput = computed(() => {
    const [advice, free] = [this.advice(), this.plan()?.free ?? null];
    if (!advice?.investing.mixes || free === null || free <= 0) return null;
    return { mixes: advice.investing.mixes, level: advice.investing.profile.level, start: advice.balance.cash + advice.balance.invested, monthly: free, possible: this.ideas() ? leversOf(this.ideas()!).reduce((s, l) => s + l.perMonth, 0) : 0 };
  });

  protected readonly regular = computed(() => (this.view() ? regularOf(this.view()!) : null));
  private readonly anyIdeas = computed(() => !!this.ideas() && this.ideas()!.open.length + this.ideas()!.accepted.length + this.ideas()!.hidden.length > 0);
  protected readonly views = computed<PageView[]>(() => [
    ...grouped('Überblick', this.view()?.bankSince ? [
      { id: OVERVIEW, label: 'Überblick' },
      ...(this.plan() ? [{ id: 'ziele', label: 'Wo möchte ich hin?', question: 'Deine Ziele, und ob das Geld bis dahin reicht' }] : []),
      ...(this.advice() ? [{ id: 'bilanz', label: 'Was gehört mir wirklich?', question: 'Dein Besitz, deine Schulden und was unterm Strich bleibt' }] : []),
      ...(reviewable(this.view()!).length ? [{ id: 'monat', label: 'Wie war der letzte Monat?', question: 'Was übrig blieb und was anders war als sonst' }] : []),
      ...(this.advice()?.reviews?.length ? [{ id: 'kontrolle', label: 'Bleibe ich dran?', question: 'Was sich im Monat, im Vierteljahr und im Jahr anzusehen lohnt' }] : []),
      { id: 'frage', label: 'Eigene Frage an eine KI', question: 'Nur wenn du zustimmst, dass gerundete Zahlen hinausgehen' },
    ] : [], 'Wo stehe ich, und was ist der nächste Schritt?'),
    ...grouped('Ausgaben', this.view() ? [
      { id: 'ausgaben', label: 'Wohin geht mein Geld?', question: 'Dein Jahr, jeder Monat, deine Sparrate und was sich senken ließe' },
      ...(this.regular()?.any ? [{ id: 'regelmaessig', label: 'Was läuft regelmäßig?', question: 'Abos, Verträge und feste Kosten' }] : []),
    ] : [], 'Wohin geht mein Geld?'),
    ...grouped('Planen', [
      ...(this.plan()?.outlook ? [{ id: 'leisten', label: 'Kann ich mir das leisten?', question: 'Dein Guthaben in den nächsten zwölf Monaten' }] : []),
      ...(this.advice() ? [{ id: 'absichern', label: 'Bin ich gut abgesichert?', question: 'Welche Versicherungen du brauchst und wie du Schulden schneller loswirst' }] : []),
      ...(this.advice() ? [{ id: 'anlegen', label: 'Wie lege ich an?', question: 'Deine Stufe, eine passende Aufteilung und Beträge im Monat' }] : []),
      ...(this.plan()?.steps.length || this.growth()?.securities ? [{ id: 'aufbauen', label: 'Wie baue ich Vermögen auf?', question: 'Wohin mit dem freien Geld, und was daraus werden kann' }] : []),
    ], 'Was kommt in den nächsten Jahren?'),
    ...grouped('Sparen', this.anyIdeas() ? [{ id: 'sparen', label: 'Was bringt am meisten?', question: 'Vorschläge aus deinen eigenen Zahlen' }] : [], 'Was bringt am meisten?'),
  ]);
  protected readonly current = currentView(this.views);
  protected readonly parts = currentParts(this.views);
  /** Hinweise und freies Geld erscheinen zusammen, sonst schöbe das eine das andere weg. */
  protected readonly gathering = computed(() => this.parts().some((p) => p.id === OVERVIEW) && !(this.hints() && this.plan() && this.advice()) && !this.problem());

  constructor() {
    this.load();
    inject(DestroyRef).onDestroy(() => Object.values(this.requests).forEach((r) => r.unsubscribe()));
    // Der automatische Abruf ist fertig: neue Umsätze berücksichtigen.
    let seen = this.connections.finished();
    effect(() => {
      const finished = this.connections.finished();
      if (finished === seen) return;
      seen = finished;
      untracked(() => this.load());
    });
  }

  private load(): void {
    this.loadRest();
    this.requests['spending']?.unsubscribe();
    this.requests['spending'] = this.api.spending().subscribe({
      next: (v) => {
        this.view.set(v);
        this.state.set('ready');
        this.loadError.set(null);
        this.closed.set(null);
        if (v?.bankSince) this.loadPlan();
        else {
          this.plan.set(null);
          this.advice.set(null);
        }
      },
      error: (e: unknown) => {
        this.state.set('failed');
        this.loadError.set(errorMessage(e));
      },
    });
  }

  private loadRest(): void {
    this.requests['ideas']?.unsubscribe();
    this.requests['ideas'] = this.api.ideas().subscribe({ next: this.takeIdeas, error: (e: unknown) => this.loadError.set(errorMessage(e)) });
    this.requests['growth']?.unsubscribe();
    this.requests['growth'] = this.api.growth().subscribe({ next: this.takeGrowth, error: (e: unknown) => this.loadError.set(errorMessage(e)) });
  }

  private loadPlan(): void {
    this.requests['hints']?.unsubscribe();
    this.requests['hints'] = this.api.hints().subscribe({ next: this.takeHints, error: (e: unknown) => this.loadError.set(errorMessage(e)) });
    this.requests['advice']?.unsubscribe();
    this.requests['advice'] = this.api.advice().subscribe({ next: this.takeAdvice, error: (e: unknown) => this.loadError.set(errorMessage(e)) });
    this.requests['plan']?.unsubscribe();
    this.requests['plan'] = this.api.plan().subscribe({ next: this.takePlan, error: (e: unknown) => this.loadError.set(errorMessage(e)) });
  }

  protected savePlan(settings: PlanSettings): void {
    this.run(this.api.savePlan(settings));
  }

  protected saveRate(agreement: SavingAgreement): void {
    this.run(this.api.saveRate(agreement));
  }

  protected addHabit(h: NewHabit): void {
    this.run(this.api.addHabit(h.name, h.perMonth));
  }

  protected deleteHabit(id: string): void {
    this.run(this.api.deleteHabit(id));
  }

  protected saveLife(life: LifeFacts | null): void {
    this.run(this.api.saveLife(life));
  }

  protected saveCover(a: CoverAnswer): void {
    this.run(this.api.saveCover(a.kind, a.has));
  }

  protected saveRisk(answers: RiskAnswers | null): void {
    this.run(this.api.saveRisk(answers));
  }

  protected saveLevel(level: MixLevel | null): void {
    this.run(this.api.saveLevel(level));
  }

  protected saveCrypto(share: number | null): void {
    this.run(this.api.saveCrypto(share));
  }

  protected saveReview(r: ReviewDone): void {
    this.run(this.api.saveReview(r.span, r.done));
  }

  protected saveMain(accountId: string | null): void {
    this.run(this.api.saveMain(accountId));
  }

  protected saveGoal(goal: GoalInput): void {
    this.run(this.api.saveGoal(goal));
  }

  protected deleteGoal(id: string): void {
    this.run(this.api.deleteGoal(id));
  }

  protected assign(a: Assignment): void {
    this.run(this.api.assign(a.payment.id, a.category, a.all));
  }

  protected accept(a: Acceptance): void {
    this.run(this.api.accept(a.id, a.accepted));
  }

  protected dismiss(d: Dismissal): void {
    this.run(this.api.dismiss(d.id, d.dismissed));
  }

  protected closeProblem(): void {
    if (this.error()) this.error.set(null);
    else this.closed.set(this.loadError());
  }

  private run(action: Observable<unknown>): void {
    this.busy.set(true);
    this.error.set(null);
    action.subscribe({
      next: () => {
        this.busy.set(false);
        this.load();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }
}
