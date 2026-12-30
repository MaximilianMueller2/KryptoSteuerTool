import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { ActivatedRoute } from '@angular/router';
import { catchError, combineLatest, map, of, switchMap } from 'rxjs';
import { namePage } from '../../../core/navigation/crumbs/page-name';
import { EquitiesApi, EquitySheet } from '../../../core/api/equities-api';
import { formatDay } from '../../../core/charts/scales';
import { poll } from '../../../core/live/poll';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { ProviderLogo } from '../../accounts/provider-logo/provider-logo';
import { AiForecast } from '../../market/ai-forecast/ai-forecast';
import { ChartAnalysis } from '../../market/chart-analysis/chart-analysis';
import { CheckRow } from '../check-row/check-row';
import { QUESTIONS, WARNINGS, answerOf, impliedOf, money } from '../equity-readings';
import { CompanyEvents } from '../company-events/company-events';
import { SecAccess } from '../sec-access/sec-access';
import { chartContext } from '../force-readings';
import { StockForces } from '../stock-forces/stock-forces';
import { StockRanges } from '../stock-ranges/stock-ranges';
import { YearBars } from '../year-bars/year-bars';

/** So oft fragt die Seite nach, solange die App im Hintergrund noch Zahlen lädt. */
const AGAIN_MS = 2500;

/** Eine Aktie im Check: fünf Fragen mit Skala, was der Kurs verlangt und die Jahreszahlen. */
@Component({
  selector: 'ks-equity-page',
  imports: [AiForecast, ChartAnalysis, CheckRow, CompanyEvents, MatButtonModule, MatIconModule, MatProgressBarModule, NextPage, ProviderLogo, SecAccess, StockForces, StockRanges, YearBars],
  templateUrl: './equity-page.html',
  styleUrl: './equity-page.scss',
})
export class EquityPage {
  private readonly api = inject(EquitiesApi);
  private readonly round = signal(0);

  protected readonly today = new Date().toISOString().slice(0, 10);
  protected readonly sheet = signal<EquitySheet | null>(null);
  protected readonly state = signal<'loading' | 'ready' | 'missing' | 'failed'>('loading');

  protected readonly price = computed(() => {
    const c = this.sheet()?.card;
    return c?.priceEur ? { eur: c.priceEur.toLocaleString('de-DE', { style: 'currency', currency: 'EUR' }), usd: c.priceUsd!.toLocaleString('de-DE', { style: 'currency', currency: 'USD' }), day: formatDay(c.day) } : null;
  });
  /** Der Chart lädt erst, wenn man ihn aufklappt. */
  protected readonly chart = signal(false);
  protected readonly value = computed(() => ({ id: this.sheet()!.card.id, name: this.sheet()!.card.name }));
  protected readonly context = computed(() => chartContext(this.sheet()!.influence, this.sheet()!.results));
  /** Ohne eigene Spanne gibt es nichts, was eine KI prüfen könnte. */
  protected readonly ai = computed(() => { const s = this.sheet(); return s?.forecast ? [{ kind: 'equities' as const, id: s.card.id, name: s.card.name }] : []; });
  protected readonly aiOpen = signal(false);
  protected readonly cap = computed(() => {
    const c = this.sheet()?.check.marketCapUsd;
    return c ? money(c, 'USD') : null;
  });
  protected readonly implied = computed(() => {
    const i = this.sheet()?.check.implied;
    return i ? impliedOf(i) : null;
  });
  protected readonly warnings = computed(() => (this.sheet()?.check.warnings ?? []).map((w) => WARNINGS[w]));
  /** Fragen, denen nur die Zahlen des Unternehmens fehlen: ein Grund für alle statt viermal derselbe Satz. */
  protected readonly open = computed(() => {
    const s = this.sheet();
    const waiting = s && !s.numbers ? s.check.questions.filter((q) => q.missing === 'NoNumbers') : [];
    return waiting.length > 1 ? { ids: waiting.map((q) => q.id), titles: waiting.map((q) => QUESTIONS[q.id].title).join(' '), text: answerOf(waiting[0], s!.state).text } : null;
  });
  protected readonly answered = computed(() => (this.sheet()?.check.questions ?? []).filter((q) => !this.open()?.ids.includes(q.id)));
  protected readonly until = computed(() => {
    const end = this.sheet()?.numbers?.latest?.end;
    return end ? formatDay(end) : null;
  });

  constructor() {
    namePage(() => this.sheet()?.card.name);
    combineLatest([inject(ActivatedRoute).paramMap.pipe(map((p) => p.get('id') ?? '')), toObservable(this.round)]).pipe(
      switchMap(([id]) => {
        if (this.sheet()?.card.id !== id) {
          this.sheet.set(null);
          this.state.set('loading');
        }
        return this.api.get(id).pipe(catchError((e: HttpErrorResponse) => of(e.status === 404 ? 'missing' as const : 'failed' as const)));
      }),
      takeUntilDestroyed(),
    ).subscribe((r) => {
      if (typeof r === 'string') return this.state.set(r);
      this.sheet.set(r);
      this.state.set('ready');
    });
    poll(AGAIN_MS, () => (this.sheet()?.refreshing ? this.api.get(this.sheet()!.card.id) : null), (s) => s.card.id === this.sheet()?.card.id && this.sheet.set(s));
  }

  protected load(): void {
    this.round.update((r) => r + 1);
  }
}
