import { Component, DOCUMENT, computed, inject } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { filter, map } from 'rxjs';
import { NavigationEnd, NavigationStart, Router, RouterLink, RouterOutlet } from '@angular/router';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule, MatIconRegistry } from '@angular/material/icon';
import { OverviewStore } from './core/stores/overview-store';
import { ConnectionStore } from './core/stores/connection-store';
import { NAV_AREAS, areaOf, isCurrent } from './core/navigation/areas';

@Component({
  selector: 'ks-root',
  imports: [RouterOutlet, RouterLink, MatToolbarModule, MatButtonModule, MatIconModule],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  protected readonly store = inject(OverviewStore);
  protected readonly connections = inject(ConnectionStore);

  private readonly router = inject(Router);
  private readonly url = toSignal(this.router.events.pipe(filter((e) => e instanceof NavigationEnd), map((e) => e.urlAfterRedirects)), { initialValue: this.router.url });
  protected readonly areas = NAV_AREAS;
  protected readonly area = computed(() => areaOf(this.url()));
  protected readonly tabs = computed(() => this.area()?.tabs.map((t) => ({ ...t, link: t.path === '/meldung' ? '/meldung/neu' : t.path, current: isCurrent(t, this.url()) })) ?? []);

  constructor() {
    inject(MatIconRegistry).setDefaultFontSetClass('material-symbols-outlined');
    this.store.refresh();
    this.connections.start();
    this.startAtTop();
  }

  /** Eine andere Seite beginnt oben; ein Wechsel der Ansicht, ein Anker und „Zurück“ behalten die Stelle. */
  private startAtTop(): void {
    const window = inject(DOCUMENT).defaultView;
    const pathOf = (url: string) => url.split(/[?#]/)[0];
    let path = pathOf(this.router.url);
    let back = false;
    this.router.events.pipe(takeUntilDestroyed()).subscribe((e) => {
      if (e instanceof NavigationStart) back = e.navigationTrigger === 'popstate';
      if (!(e instanceof NavigationEnd)) return;
      const next = pathOf(e.urlAfterRedirects);
      if (next !== path && !back && !e.urlAfterRedirects.includes('#')) window?.scrollTo(0, 0);
      path = next;
    });
  }
}
