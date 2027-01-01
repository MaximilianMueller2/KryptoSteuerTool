import { Location } from '@angular/common';
import { Component, DOCUMENT, DestroyRef, ElementRef, afterNextRender, afterRenderEffect, computed, inject, linkedSignal, viewChild } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { filter, map } from 'rxjs';
import { NavigationEnd, NavigationSkipped, NavigationStart, Router, RouterLink, RouterOutlet } from '@angular/router';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule, MatIconRegistry } from '@angular/material/icon';
import { AiButton } from './core/ai/ai-button/ai-button';
import { Alert } from './core/alert/alert';
import { APP } from './core/app-name';
import { Brand } from './core/brand/brand';
import { OverviewStore } from './core/stores/overview-store';
import { ConnectionStore } from './core/stores/connection-store';
import { ExportFolder } from './core/inbox/export-folder';
import { AccountsButton } from './core/navigation/accounts-button/accounts-button';
import { areaOf, classOf, classTargets, currentTab, tabTargets } from './core/navigation/areas';
import { Crumbs } from './core/navigation/crumbs/crumbs';
import { scrollToSection } from './core/navigation/scroll-to';
import { MarketFoot } from './core/market-foot/market-foot';
import { NavMenu } from './core/navigation/nav-menu/nav-menu';
import { SearchButton } from './core/search/search-button/search-button';
import { SettingsMenu } from './core/settings/settings-menu/settings-menu';

@Component({
  selector: 'ks-root',
  imports: [AccountsButton, AiButton, Alert, RouterOutlet, RouterLink, MatToolbarModule, MatButtonModule, MatIconModule, Brand, Crumbs, MarketFoot, NavMenu, SearchButton, SettingsMenu],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  protected readonly app = APP;
  protected readonly store = inject(OverviewStore);
  /** Geschlossen bleibt der Hinweis zu, bis die Daten wieder da waren und erneut fehlen. */
  protected readonly offline = linkedSignal(() => this.store.unreachable());

  private readonly router = inject(Router);
  protected readonly url = toSignal(this.router.events.pipe(filter((e) => e instanceof NavigationEnd), map((e) => e.urlAfterRedirects)), {
    // Der Router kennt sein Ziel erst, wenn die Seite geladen ist; bis dahin fehlte die zweite Leiste, und alles darunter rutschte nach.
    initialValue: inject(Location).path() || this.router.url,
  });
  protected readonly area = computed(() => areaOf(this.url()));
  /** Im Markt: Schalter zwischen Krypto, Aktien und Rohstoffen und die gewählte Klasse. */
  protected readonly classes = computed(() => (this.area() ? classTargets(this.area()!, this.url()) : []));
  protected readonly section = computed(() => { const a = this.area(); return a && (classOf(a, this.url()) ?? a); });
  /** Eine einzelne Seite braucht keinen Reiter; in einer Klasse steht er trotzdem da, damit klar ist, was man sieht. */
  protected readonly tabs = computed(() => { const s = this.section(); return s && (s.tabs.length > 1 || s !== this.area()) ? tabTargets(s, this.url()) : []; });

  /** Teilen sich die Seiten eine Adresse, ist die zweite Leiste ihr einziger Umschalter und bleibt beim Scrollen stehen. */
  protected readonly stays = computed(() => !!this.section()?.tabs.some((t) => t.view));

  private readonly strip = viewChild<ElementRef<HTMLElement>>('strip');
  private readonly bar = viewChild.required('bar', { read: ElementRef<HTMLElement> });

  constructor() {
    // Auf dem Handy passen nicht alle Seiten nebeneinander; die gewählte rückt in die Mitte.
    afterRenderEffect(() => {
      this.tabs();
      const strip = this.strip()?.nativeElement;
      const active = strip?.querySelector<HTMLElement>('.active');
      if (strip && active) strip.scrollLeft = active.offsetLeft - strip.offsetLeft - (strip.clientWidth - active.offsetWidth) / 2;
    });
    inject(MatIconRegistry).setDefaultFontSetClass('material-symbols-outlined');
    this.store.refresh();
    inject(ConnectionStore).start();
    void inject(ExportFolder).start();
    this.placePage();
    this.measureBar();
  }

  /** Was unter der Kopfzeile stehen bleibt, richtet sich nach ihrer wirklichen Höhe: Große Schrift oder ein Hinweis können sie höher machen. */
  private measureBar(): void {
    const view = inject(DOCUMENT).defaultView;
    const root = inject(DOCUMENT).documentElement;
    const destroyed = inject(DestroyRef);
    afterNextRender(() => {
      const Sizes = view?.ResizeObserver as typeof ResizeObserver | undefined;
      if (!view || !Sizes) return;
      const bar = this.bar().nativeElement;
      const observer = new Sizes(() => root.style.setProperty('--ks-bar', `${Math.max(0, Math.round(bar.offsetHeight + (parseFloat(view.getComputedStyle(bar).top) || 0)))}px`));
      observer.observe(bar);
      destroyed.onDestroy(() => { observer.disconnect(); root.style.removeProperty('--ks-bar'); });
    });
  }

  /** Eine andere Seite beginnt oben, auch wenn sie sich ihre Adresse mit anderen teilt; ein Verweis auf einen Abschnitt springt dorthin. Ein Wechsel innerhalb der Seite und „Zurück“ behalten die Stelle. */
  private placePage(): void {
    const document = inject(DOCUMENT);
    const pageOf = (url: string) => { const area = areaOf(url); return `${url.split(/[?#]/)[0]} ${(area && currentTab(area, url)?.id) ?? ''}`; };
    let page = pageOf(this.router.url);
    let back = false;
    this.router.events.pipe(takeUntilDestroyed()).subscribe((e) => {
      if (e instanceof NavigationStart) back = e.navigationTrigger === 'popstate';
      // Übersprungen wird ein Verweis auf die Adresse, auf der man schon ist.
      if (e instanceof NavigationSkipped) this.jump(document, e.url);
      if (!(e instanceof NavigationEnd)) return;
      const next = pageOf(e.urlAfterRedirects);
      if (!back && !this.jump(document, e.urlAfterRedirects) && next !== page) document.defaultView?.scrollTo(0, 0);
      page = next;
    });
  }

  private jump(document: Document, url: string): boolean {
    const fragment = this.router.parseUrl(url).fragment;
    if (fragment) scrollToSection(document, fragment);
    return !!fragment;
  }
}
