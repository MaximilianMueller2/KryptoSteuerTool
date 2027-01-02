import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { Alert } from '../../../core/alert/alert';
import { errorMessage } from '../../../core/api/ks-api';
import { SecuritiesApi, SecurityAnswer, SecurityKind, SecurityPaper, SecurityYear } from '../../../core/api/securities-api';
import { StaleNotice } from '../../../core/freshness/stale-notice/stale-notice';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { DepotCard } from '../depot-card/depot-card';
import { ACTIONS, KINDS, day, euros, kindsOf, pieces, questionKey, salesOf, summaryOf } from '../securities-view';
import { SecurityQuestionForm } from '../security-question/security-question';
import { PageInfo } from '../../../core/navigation/page-info/page-info';

/** Steuer auf Aktien und Fonds: Ergebnis des Jahres, offene Fragen, jeder Verkauf und jeder Ertrag. */
@Component({
  selector: 'ks-securities-page',
  imports: [PageInfo, Alert, RouterLink, MatButtonModule, MatFormFieldModule, MatIconModule, MatProgressBarModule, MatSelectModule, StaleNotice, NextPage, DepotCard, SecurityQuestionForm],
  templateUrl: './securities-page.html',
  styleUrl: './securities-page.scss',
})
export class SecuritiesPage {
  private readonly api = inject(SecuritiesApi);
  private readonly router = inject(Router);

  protected readonly view = signal<SecurityYear | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly summary = computed(() => summaryOf(this.view()!));
  protected readonly sales = computed(() => salesOf(this.view()?.sales ?? []));
  protected readonly opened = signal<ReadonlySet<string>>(new Set());
  protected readonly needed = computed(() => this.view()?.questions.filter((q) => q.needed) ?? []);
  protected readonly optional = computed(() => this.view()?.questions.filter((q) => !q.needed) ?? []);
  protected readonly csv = computed(() => SecuritiesApi.csvUrl(this.view()!.year));

  protected readonly KINDS = KINDS;
  protected readonly ACTIONS = ACTIONS;
  protected readonly euros = euros;
  protected readonly pieces = pieces;
  protected readonly day = day;
  protected readonly kindsOf = kindsOf;
  protected readonly key = questionKey;
  protected readonly INCOME = { Distribution: 'Dividende oder Ausschüttung', Interest: 'Zinsen', Advance: 'Vorabpauschale' };

  constructor() {
    const asked = Number(inject(ActivatedRoute).snapshot.queryParamMap.get('jahr'));
    this.load(asked || new Date().getFullYear() - 1);
  }

  protected load(year: number): void {
    this.busy.set(true);
    this.api.year(year).subscribe({
      next: (v) => { this.view.set(v); this.busy.set(false); },
      error: (e: unknown) => { this.error.set(errorMessage(e)); this.busy.set(false); },
    });
  }

  protected pick(year: number): void {
    void this.router.navigate([], { queryParams: { jahr: year }, queryParamsHandling: 'merge', replaceUrl: true });
    this.load(year);
  }

  protected answer(answer: SecurityAnswer): void {
    this.busy.set(true);
    this.api.answer(answer).subscribe({
      next: () => this.load(this.view()!.year),
      error: (e: unknown) => { this.error.set(errorMessage(e)); this.busy.set(false); },
    });
  }

  protected kind(paper: SecurityPaper, kind: SecurityKind): void {
    this.answer({ type: 'Kind', assetId: paper.id, value: { kind } });
  }

  protected toggle(key: string): void {
    this.opened.update((all) => new Set(all.has(key) ? [...all].filter((k) => k !== key) : [...all, key]));
  }

  protected asks(accountId: string): boolean {
    const v = this.view()!;
    const own = v.sales.filter((s) => s.account === v.accounts.find((a) => a.accountId === accountId)?.account).map((s) => s.assetId);
    return v.questions.some((q) => (q.question.accountId === null ? own.includes(q.question.assetId!) : q.question.accountId === accountId));
  }
}
