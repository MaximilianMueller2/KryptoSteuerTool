import { Component, computed, inject, input } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { filter, map } from 'rxjs';
import { ActivatedRouteSnapshot, NavigationEnd, Router, RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { PageName } from './page-name';
import { trailOf } from './trail';

/** Pfad über jeder Seite: wo man ist und wie es eine Stufe zurückgeht. */
@Component({
  selector: 'ks-crumbs',
  imports: [MatIconModule, RouterLink],
  templateUrl: './crumbs.html',
  styleUrl: './crumbs.scss',
})
export class Crumbs {
  readonly url = input.required<string>();
  private readonly router = inject(Router);
  private readonly page = inject(PageName);

  private readonly arrived = toSignal(this.router.events.pipe(filter((e) => e instanceof NavigationEnd), map((e) => e.id)));
  /** Titel der geöffneten Adresse. Beim Öffnen der App steht `url` fest, bevor die Seite geladen ist, der Titel erst danach. */
  private readonly title = computed(() => {
    this.arrived();
    let at: ActivatedRouteSnapshot = this.router.routerState.snapshot.root;
    while (at.firstChild) at = at.firstChild;
    return at.title ?? null;
  });
  protected readonly trail = computed(() => trailOf(this.url(), this.title(), this.page.name()));
}
