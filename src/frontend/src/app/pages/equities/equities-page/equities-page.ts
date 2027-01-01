import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { catchError, debounce, of, switchMap, timer } from 'rxjs';
import { EquitiesApi, EquityList } from '../../../core/api/equities-api';
import { NextPage } from '../../../core/navigation/next-page/next-page';
import { ProviderLogo } from '../../accounts/provider-logo/provider-logo';
import { SecAccess } from '../sec-access/sec-access';
import { PageInfo } from '../../../core/navigation/page-info/page-info';

/** Aktien nachschlagen: Suche über alle Fondsdateien. Für alle gleich; die Firmen im eigenen Depot stehen unter „Vermögen“. */
@Component({
  selector: 'ks-equities-page',
  imports: [PageInfo, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule, NextPage, ProviderLogo, RouterLink, SecAccess],
  templateUrl: './equities-page.html',
  styleUrl: './equities-page.scss',
})
export class EquitiesPage {
  private readonly api = inject(EquitiesApi);

  protected readonly query = signal('');
  private readonly round = signal(0);
  protected readonly list = signal<EquityList | null>(null);
  protected readonly failed = signal(false);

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
  }

  protected load(): void {
    this.round.update((r) => r + 1);
  }
}
