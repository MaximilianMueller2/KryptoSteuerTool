import { Component, DOCUMENT, computed, inject } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { filter, map } from 'rxjs';
import { NavigationEnd, NavigationStart, Router, RouterLink, RouterOutlet } from '@angular/router';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule, MatIconRegistry } from '@angular/material/icon';
import { APP } from './core/app-name';
import { Brand } from './core/brand/brand';
import { OverviewStore } from './core/stores/overview-store';
import { ConnectionStore } from './core/stores/connection-store';
import { ExportFolder } from './core/inbox/export-folder';
import { areaOf, tabTargets } from './core/navigation/areas';
import { NavMenu } from './core/navigation/nav-menu/nav-menu';
import { SearchButton } from './core/search/search-button/search-button';
import { UploadButton } from './core/upload/upload-button/upload-button';

@Component({
  selector: 'ks-root',
  imports: [RouterOutlet, RouterLink, MatToolbarModule, MatButtonModule, MatIconModule, Brand, NavMenu, SearchButton, UploadButton],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  protected readonly app = APP;
  protected readonly store = inject(OverviewStore);
  protected readonly connections = inject(ConnectionStore);

  private readonly router = inject(Router);
  protected readonly url = toSignal(this.router.events.pipe(filter((e) => e instanceof NavigationEnd), map((e) => e.urlAfterRedirects)), { initialValue: this.router.url });
  protected readonly area = computed(() => areaOf(this.url()));
  protected readonly tabs = computed(() => { const a = this.area(); return a ? tabTargets(a, this.url()) : []; });

  constructor() {
    inject(MatIconRegistry).setDefaultFontSetClass('material-symbols-outlined');
    this.store.refresh();
    this.connections.start();
    void inject(ExportFolder).start();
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
