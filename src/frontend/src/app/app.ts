import { Location } from '@angular/common';
import { Component, DOCUMENT, DestroyRef, ElementRef, afterNextRender, afterRenderEffect, computed, inject, linkedSignal, viewChild } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { filter, map } from 'rxjs';
import { NavigationEnd, NavigationSkipped, NavigationStart, Router, RouterLink, RouterOutlet } from '@angular/router';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule, MatIconRegistry } from '@angular/material/icon';
import { Alert } from './core/alert/alert';
import { APP } from './core/app-name';
import { Brand } from './core/brand/brand';
import { OverviewStore } from './core/stores/overview-store';
import { ConnectionStore } from './core/stores/connection-store';
import { ExportFolder } from './core/inbox/export-folder';
import { areaOf, classOf, classTargets, tabTargets } from './core/navigation/areas';
import { scrollToSection } from './core/navigation/scroll-to';
import { NavMenu } from './core/navigation/nav-menu/nav-menu';
import { SearchButton } from './core/search/search-button/search-button';
import { TextSizeButton } from './core/text-size/text-size-button/text-size-button';
import { UploadButton } from './core/upload/upload-button/upload-button';

@Component({
  selector: 'ks-root',
  imports: [Alert, RouterOutlet, RouterLink, MatToolbarModule, MatButtonModule, MatIconModule, Brand, NavMenu, SearchButton, TextSizeButton, UploadButton],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  protected readonly app = APP;
  protected readonly store = inject(OverviewStore);
  protected readonly connections = inject(ConnectionStore);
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
    this.connections.start();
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
      const observer = new Sizes(() => root.style.setProperty('--ks-bar', `${Math.round(bar.offsetHeight + (parseFloat(view.getComputedStyle(bar).top) || 0))}px`));
      observer.observe(bar);
      destroyed.onDestroy(() => { observer.disconnect(); root.style.removeProperty('--ks-bar'); });
    });
  }

  /** Eine andere Seite beginnt oben, ein Verweis auf einen Abschnitt springt dorthin; ein Wechsel der Ansicht und „Zurück“ behalten die Stelle. */
  private placePage(): void {
    const document = inject(DOCUMENT);
    const pathOf = (url: string) => url.split(/[?#]/)[0];
    let path = pathOf(this.router.url);
    let back = false;
    this.router.events.pipe(takeUntilDestroyed()).subscribe((e) => {
      if (e instanceof NavigationStart) back = e.navigationTrigger === 'popstate';
      // Übersprungen wird ein Verweis auf die Adresse, auf der man schon ist.
      if (e instanceof NavigationSkipped) this.jump(document, e.url);
      if (!(e instanceof NavigationEnd)) return;
      const next = pathOf(e.urlAfterRedirects);
      if (!back && !this.jump(document, e.urlAfterRedirects) && next !== path) document.defaultView?.scrollTo(0, 0);
      path = next;
    });
  }

  private jump(document: Document, url: string): boolean {
    const fragment = this.router.parseUrl(url).fragment;
    if (fragment) scrollToSection(document, fragment);
    return !!fragment;
  }
}
