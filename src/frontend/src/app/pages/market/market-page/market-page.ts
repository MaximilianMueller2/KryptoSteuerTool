import { Component, DOCUMENT, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { PageView, currentView } from '../../../core/navigation/current-view';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { ViewTabs } from '../../../core/navigation/view-tabs/view-tabs';
import { CHARTS } from '../market-charts';
import { MarketChart } from '../market-chart/market-chart';
import { AREAS, drivers, score, verdict } from '../market-readings';
import { marketFeed } from '../market-feed';
import { MarketStatus } from '../market-status/market-status';
import { WorldSwitch } from '../world-switch/world-switch';
import { MarketDial } from '../market-dial/market-dial';
import { ToneScale } from '../tone-scale/tone-scale';
import { Holders } from '../holders/holders';
import { SignalList } from '../signal-list/signal-list';
import { Treasuries } from '../treasuries/treasuries';

/** Marktlage von Bitcoin: Lage auf einen Blick, darunter der gewählte Bereich mit Aussagen und Schaubildern. */
@Component({
  selector: 'ks-market-page',
  imports: [Holders, MarketChart, MarketDial, MarketStatus, MatButtonModule, MatIconModule, NextPage, RouterLink, SignalList, ToneScale, Treasuries, ViewTabs, WorldSwitch],
  templateUrl: './market-page.html',
  styleUrl: './market-page.scss',
})
export class MarketPage {
  private readonly document = inject(DOCUMENT);
  private readonly feed = marketFeed();

  protected readonly view = this.feed.view;
  protected readonly failed = this.feed.failed;
  protected readonly ready = computed(() => (this.view()?.signals.length ?? 0) > 0);
  protected readonly score = computed(() => this.view()?.worlds.find((w) => w.id === 'bitcoin')?.score ?? null);
  protected readonly drivers = computed(() => drivers(this.view()?.signals ?? []));
  protected readonly areas = computed(() => AREAS.map((a) => {
    const signals = (this.view()?.signals ?? []).filter((s) => s.area === a.id);
    const value = score(signals);
    return { ...a, signals, score: value, verdict: value === null ? null : verdict(value), charts: CHARTS.filter((c) => c.area === a.id) };
  }).filter((a) => a.signals.length > 0));

  /** Unter dem Überblick steht immer nur ein Bereich. */
  protected readonly views = computed<PageView[]>(() => this.areas().map((a) => ({ id: a.id, label: a.title, tone: a.verdict?.tone })));
  protected readonly current = currentView(() => this.views());
  protected readonly shown = computed(() => this.areas().filter((a) => a.id === this.current()));

  /** Bereiche, deren Schaubilder gezeigt werden. Zugeklappt bleibt die Seite überschaubar. */
  protected readonly open = signal<ReadonlySet<string>>(new Set());

  protected refresh(): void {
    this.feed.refresh();
  }

  protected scrollToArea(): void {
    this.document.getElementById('bereich')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  protected toggle(id: string): void {
    const open = new Set(this.open());
    if (!open.delete(id)) open.add(id);
    this.open.set(open);
  }
}
