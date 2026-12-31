import { Component, DestroyRef, computed, effect, inject, linkedSignal, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Observable, Subscription } from 'rxjs';
import { Alert } from '../../../core/alert/alert';
import { AdviceView, BudgetView, FinanceApi, GoalInput, HintsView, IdeasView, PlanSettings, SavingAgreement, SpendingView } from '../../../core/api/finance-api';
import { errorMessage } from '../../../core/api/ks-api';
import { StaleNotice } from '../../../core/freshness/stale-notice/stale-notice';
import { followUp } from '../../../core/live/follow-up';
import { remembered } from '../../../core/live/remembered';
import { titleOf } from '../../../core/navigation/areas';
import { OVERVIEW } from '../../../core/navigation/current-view';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { PageSection } from '../../../core/navigation/page-section/page-section';
import { nextLink, subPage } from '../../../core/navigation/sub-page';
import { ConnectionStore } from '../../../core/stores/connection-store';
import { OverviewStore } from '../../../core/stores/overview-store';
import { BalanceSheet } from '../balance/balance-sheet';
import { BankStep } from '../bank-step/bank-step';
import { Budget } from '../budget/budget';
import { Assignment } from '../category-list/category-list';
import { CheckIn, ReviewDone } from '../check-in/check-in';
import { Checkup } from '../checkup/checkup';
import { Goals } from '../goals/goals';
import { Hints } from '../hints/hints';
import { Acceptance, Ideas } from '../ideas/ideas';
import { NewHabit } from '../own-habit/own-habit';
import { MoneyAi } from '../money-ai/money-ai';
import { Planning } from '../planning/planning';
import { CoverAnswer, Protection } from '../protection/protection';
import { Dismissal, Regular } from '../regular/regular';
import { regularOf } from '../regular/regular-view';
import { Review } from '../review/review';
import { reviewable } from '../review/review-view';
import { SavingForecastPanel } from '../saving-forecast/saving-forecast';
import { SavingNow } from '../saving-now/saving-now';
import { Spending } from '../spending/spending';
import { MoneySteps } from '../steps/money-steps';

import { Unclear } from '../unclear/unclear';
import { anyUnclear } from '../unclear/unclear-view';

/** Abschnitt einer Unterseite. */
interface Section { id: string; label: string; question?: string }

/** Finanzplan: was frei ist und wohin das Geld geht. Grundlage sind die Bankkonten; ohne sie steht zuerst der Weg dorthin. */
@Component({
  selector: 'ks-finance-page',
  imports: [Alert, RouterLink, BalanceSheet, BankStep, Budget, CheckIn, Checkup, Goals, Hints, Ideas, MatIconModule, MatProgressBarModule, MoneyAi, MoneySteps, NextPage, PageSection, Planning, Protection, Regular, Review, SavingForecastPanel, SavingNow, Spending, Unclear, StaleNotice],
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

  /** Fahrplan, Bilanz, Versicherungen und Schulden; nur mit Bankumsätzen. */
  protected readonly advice = remembered<AdviceView>('finance-advice');
  private readonly takeAdvice = followUp<AdviceView | null>((a) => !!a?.refreshing, () => this.api.advice(), (a) => this.advice.set(a));

  /** Vorschläge; Gebühren und Steuern gibt es auch ohne Bank. */
  protected readonly ideas = remembered<IdeasView>('finance-ideas');
  private readonly takeIdeas = followUp<IdeasView>((i) => i.refreshing, () => this.api.ideas(), (i) => this.ideas.set(i));

  /** Die drei wichtigsten Hinweise; ohne Bank stehen sie nur auf der Startseite. */
  protected readonly hints = remembered<HintsView>('finance-hints');
  private readonly takeHints = followUp<HintsView>((h) => h.refreshing, () => this.api.hints(), (h) => this.hints.set(h));

  protected readonly regular = computed(() => (this.view() ? regularOf(this.view()!) : null));
  private readonly anyIdeas = computed(() => !!this.ideas() && this.ideas()!.open.length + this.ideas()!.accepted.length + this.ideas()!.hidden.length > 0);
  private readonly page = subPage('plan');
  protected readonly tab = this.page.tab;
  protected readonly target = this.page.target;
  /** Eintrag, um den es geht, und der Abschnitt, in dem er steht. */
  protected readonly entry = this.page.entry;
  protected readonly owner = computed(() => (this.entry() ? this.target() ?? this.tab().view! : null));
  /** Monat, zu dem ein Hinweis führt. */
  protected readonly month = computed(() => (/^\d{4}-\d\d$/.test(this.entry() ?? '') ? this.entry() : null));
  /** Vorschläge, die in der Vorausschau nicht mitrechnen; eigene Wahl, nur im Arbeitsspeicher. */
  protected readonly off = remembered<string[]>('levers-off');
  protected readonly title = computed(() => titleOf(this.tab()));
  protected readonly next = computed(() => nextLink(this.tab()));
  /** Abschnitte je Unterseite, soweit es Daten dafür gibt. Sie stehen offen untereinander, damit man sieht, was da ist. */
  protected readonly sections = computed<Section[]>(() => {
    const [view, plan, advice] = [this.view(), this.plan(), this.advice()];
    const all: Record<string, (Section | false)[]> = {
      ueberblick: [!!view?.bankSince && { id: OVERVIEW, label: 'Überblick' }],
      ausgaben: [
        this.asked() && { id: 'ungeklaert', label: 'Was war das?', question: 'Ausgaben, die nur du kennst' },
        !!view && { id: 'ausgaben', label: 'Wohin geht mein Geld?', question: 'Dein Jahr, jeder Monat und deine Sparrate' },
        !!this.regular()?.any && { id: 'regelmaessig', label: 'Was läuft regelmäßig?', question: 'Abos, Verträge und feste Kosten' },
      ],
      sparrate: [
        !!plan && { id: 'sparrate', label: 'Wie viel kann ich sparen?', question: 'Was du heute zurücklegst, was noch ginge und wie es weitergeht' },
        (this.anyIdeas() || (!!plan && !!this.ideas())) && { id: 'sparen', label: 'Was bringt am meisten?', question: 'Vorschläge aus deinen eigenen Zahlen, jeder mit den Zahlungen dahinter' },
      ],
      ziele: [
        !!plan && { id: 'ziele', label: 'Wo möchte ich hin?', question: 'Deine Ziele, und ob das Geld bis dahin reicht' },
        !!plan?.outlook && { id: 'leisten', label: 'Kann ich mir das leisten?', question: 'Dein Guthaben in den nächsten zwölf Monaten' },
        !!plan?.steps.length && { id: 'reihenfolge', label: 'Was kommt zuerst?', question: 'Reserve, Schulden, Ziele: was dein freies Geld im Monat schafft' },
      ],
      bilanz: [
        !!advice && { id: 'bilanz', label: 'Was gehört mir wirklich?', question: 'Dein Besitz, deine Schulden und was unterm Strich bleibt' },
        !!advice && { id: 'absichern', label: 'Versicherungen und Schulden', question: 'Was du dafür zahlst und wie Schulden schneller weg sind' },
      ],
      monat: [
        !!view?.bankSince && reviewable(view).length > 0 && { id: 'monat', label: 'Wie war der letzte Monat?', question: 'Was übrig blieb und was anders war als sonst' },
        !!advice?.reviews?.length && { id: 'kontrolle', label: 'Bleibe ich dran?', question: 'Was sich im Monat, im Vierteljahr und im Jahr anzusehen lohnt' },
      ],
      frage: [!!view?.bankSince && { id: 'frage', label: 'Eigene Frage an eine KI' }],
    };
    return (all[this.tab().view!] ?? []).filter((s): s is Section => !!s);
  });
  /** Bleibt für den Besuch stehen: Nach der letzten Antwort darf die Liste nicht unter dem Finger verschwinden. */
  private readonly asked = linkedSignal<boolean, boolean>({ source: computed(() => anyUnclear(this.view()?.payments ?? [])), computation: (any, before) => any || !!before?.value });
  /** Alles mit Bank erscheint zusammen, sonst schöbe das eine das andere weg. */
  protected readonly gathering = computed(() => !!this.view()?.bankSince && !(this.hints() && this.plan() && this.advice()) && !this.problem());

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

  protected load(): void {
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

  protected saveCover(a: CoverAnswer): void {
    this.run(this.api.saveCover(a.kind, a.has));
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
    this.run(this.api.assign(a.payment.id, a.category, a.all, a.name, a.same));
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
