import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { catchError, debounce, finalize, of, switchMap, timer } from 'rxjs';
import { EquitiesApi, EquityList } from '../../../core/api/equities-api';
import { DepotFirm, WealthApi } from '../../../core/api/wealth-api';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { ProviderLogo } from '../../accounts/provider-logo/provider-logo';
import { SecAccess } from '../sec-access/sec-access';

/** Aktien nachschlagen: Suche über alle Fondsdateien, die eigenen Firmen zuerst. */
@Component({
  selector: 'ks-equities-page',
  imports: [MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule, NextPage, ProviderLogo, RouterLink, SecAccess],
  templateUrl: './equities-page.html',
  styleUrl: './equities-page.scss',
})
export class EquitiesPage {
  private readonly api = inject(EquitiesApi);

  protected readonly query = signal('');
  private readonly round = signal(0);
  protected readonly list = signal<EquityList | null>(null);
  protected readonly failed = signal(false);
  /** Eigene Firmen stehen über der Liste. Sie erscheint deshalb erst mit ihnen, spätestens nach einer Sekunde, statt gleich wieder nach unten zu rutschen. */
  private readonly settled = signal(false);
  protected readonly shown = computed(() => (this.settled() ? this.list() : null));
  private readonly firms = signal<DepotFirm[]>([]);
  protected readonly own = computed(() => this.firms().filter((f) => f.id !== null).slice(0, 12));

  protected readonly rows = computed(() => (this.list()?.items ?? []).map((e) => ({
    ...e, price: e.priceEur?.toLocaleString('de-DE', { style: 'currency', currency: 'EUR' }) ?? '',
    share: e.weight === null ? '' : `${e.weight.toLocaleString('de-DE', { maximumFractionDigits: e.weight < 0.1 ? 3 : 1 })} %`,
  })));

  constructor() {
    const asked = computed(() => ({ query: this.query().trim(), round: this.round() }));
    toObservable(asked).pipe(
      debounce((a) => timer(a.query ? 200 : 0)),
      switchMap((a) => this.api.list(a.query).pipe(catchError(() => of(null)))),
      takeUntilDestroyed(),
    ).subscribe((l) => {
      this.failed.set(l === null);
      if (l) this.list.set(l);
    });
    const settle = () => this.settled.set(true);
    inject(WealthApi).depot().pipe(finalize(settle)).subscribe({ next: (d) => this.firms.set(d?.firms ?? []), error: () => undefined });
    timer(1000).pipe(takeUntilDestroyed()).subscribe(settle);
  }

  protected load(): void {
    this.round.update((r) => r + 1);
  }
}
