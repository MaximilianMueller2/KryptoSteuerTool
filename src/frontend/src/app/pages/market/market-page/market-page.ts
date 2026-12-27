import { Component, DOCUMENT, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { MarketApi, MarketView } from '../../../core/api/market-api';
import { remembered } from '../../../core/live/remembered';
import { PageView, currentView } from '../../../core/navigation/current-view';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { ViewTabs } from '../../../core/navigation/view-tabs/view-tabs';
import { CHARTS } from '../market-charts';
import { FRED } from '../../../core/api/fred-api';
import { FredAccess } from '../fred-access/fred-access';
import { MarketChart } from '../market-chart/market-chart';
import { AREAS, drivers, overall, score, verdict } from '../market-readings';
import { MarketDial } from '../market-dial/market-dial';
import { ToneScale } from '../tone-scale/tone-scale';
import { Holders } from '../holders/holders';
import { NewsList } from '../news-list/news-list';
import { SignalList } from '../signal-list/signal-list';
import { SocialFeed } from '../social-feed/social-feed';
import { Treasuries } from '../treasuries/treasuries';

/** Beiträge und Schlagzeilen; kein Bereich, sie gehen nicht in die Lage ein. */
const NEWS: PageView = { id: 'meldungen', label: 'Meldungen' };
/** So oft fragt die geöffnete Seite nach neuen Daten. */
const REFRESH_MS = 10 * 60_000;
/** Solange im Hintergrund geladen wird, erscheint neuer Stand in diesem Abstand. */
const LOADING_MS = 4_000;

/** Markt-Bereich: Lage in einem Satz, darunter der gewählte Bereich mit Aussagen und Schaubildern oder die Meldungen. */
@Component({
  selector: 'ks-market-page',
  imports: [FredAccess, Holders, MarketChart, MarketDial, MatButtonModule, MatIconModule, MatProgressBarModule, NewsList, NextPage, RouterLink, SignalList, SocialFeed, ToneScale, Treasuries, ViewTabs],
  templateUrl: './market-page.html',
  styleUrl: './market-page.scss',
})
export class MarketPage implements OnInit {
  private readonly api = inject(MarketApi);
  private readonly document = inject(DOCUMENT);
  private timer: ReturnType<typeof setTimeout> | undefined;

  protected readonly view = remembered<MarketView>('market');
  protected readonly failed = signal(false);
  protected readonly ready = computed(() => (this.view()?.signals.length ?? 0) > 0);
  protected readonly score = computed(() => overall(this.view()?.signals ?? []));
  protected readonly drivers = computed(() => drivers(this.view()?.signals ?? []));
  protected readonly broken = computed(() => (this.view()?.refreshing ? [] : [...new Set((this.view()?.sources ?? []).filter((s) => s.error && s.id !== 'news' && s.provider !== FRED).map((s) => s.provider))]));
  protected readonly areas = computed(() => AREAS.map((a) => {
    const signals = (this.view()?.signals ?? []).filter((s) => s.area === a.id);
    const value = score(signals);
    return { ...a, signals, score: value, verdict: value === null ? null : verdict(value), charts: CHARTS.filter((c) => c.area === a.id) };
  }).filter((a) => a.signals.length > 0));

  protected readonly NEWS = NEWS;
  /** Unter dem Überblick steht immer nur ein Bereich, zuletzt die Meldungen. */
  protected readonly views = computed<PageView[]>(() => [...this.areas().map((a) => ({ id: a.id, label: a.title, tone: a.verdict?.tone })), NEWS]);
  protected readonly current = currentView(() => this.views());
  protected readonly shown = computed(() => this.areas().filter((a) => a.id === this.current()));

  /** Bereiche, deren Schaubilder gezeigt werden. Zugeklappt bleibt die Seite überschaubar. */
  protected readonly open = signal<ReadonlySet<string>>(new Set());

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  ngOnInit(): void {
    this.refresh();
  }

  protected refresh(): void {
    this.load(this.api.refresh());
  }

  protected scrollToArea(): void {
    this.document.getElementById('bereich')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  protected toggle(id: string): void {
    const open = new Set(this.open());
    if (!open.delete(id)) open.add(id);
    this.open.set(open);
  }

  private load(request: Observable<MarketView>): void {
    clearTimeout(this.timer);
    request.subscribe({
      next: (v) => {
        this.failed.set(false);
        this.view.set(v);
        this.timer = setTimeout(() => this.next(), v.refreshing ? LOADING_MS : REFRESH_MS);
      },
      error: () => {
        this.failed.set(true);
        this.timer = setTimeout(() => this.next(), REFRESH_MS);
      },
    });
  }

  private next(): void {
    // Im Hintergrund liegende Seiten laden nicht nach.
    if (this.document.visibilityState !== 'visible') this.timer = setTimeout(() => this.next(), LOADING_MS);
    else this.load(this.view()?.refreshing ? this.api.view() : this.api.refresh());
  }
}
