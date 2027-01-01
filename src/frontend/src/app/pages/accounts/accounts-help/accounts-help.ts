import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { AccountType } from '../../../core/api/models';
import { PageInfo } from '../../../core/navigation/page-info/page-info';
import { ACCOUNT_TYPES, Provider, providerOf, typeLabel } from '../account-catalog';
import { FileGuide } from '../connect-window/file-guide/file-guide';
import { automaticWay } from '../connect-window/ways';
import { ProviderLogo } from '../provider-logo/provider-logo';
import { ProviderSearch } from '../provider-search/provider-search';

/**
 * Hilfe zu einem Anbieter (`?anbieter=`, dazu `?art=` für Häuser mit Depot und Bankkonto): wie die Datei heißt und wo sie steht, was beim
 * Verbinden geschieht, wer dabei etwas sieht und wie man es wieder beendet. Die Karten der Konten bleiben dadurch frei von Erklärungen.
 */
@Component({
  selector: 'ks-accounts-help',
  imports: [FileGuide, MatButtonModule, MatIconModule, PageInfo, ProviderLogo, ProviderSearch, RouterLink],
  templateUrl: './accounts-help.html',
  styleUrl: './accounts-help.scss',
})
export class AccountsHelp {
  private readonly router = inject(Router);
  private readonly params = toSignal(inject(ActivatedRoute).queryParamMap, { requireSync: true });

  protected readonly provider = computed<Provider | null>(() => {
    const name = this.params().get('anbieter');
    const type = ACCOUNT_TYPES.find((t) => t.value === this.params().get('art'))?.value;
    if (!name && !type) return null;
    return providerOf(name ?? '', type ?? 'Exchange');
  });
  protected readonly name = computed(() => this.params().get('anbieter') || this.provider()?.label || '');
  protected readonly kind = computed(() => (this.provider() ? typeLabel(this.provider()!.type) : ''));
  protected readonly way = computed(() => (this.provider() ? automaticWay(this.provider()!) : null));

  protected choose(name: string, type: AccountType | null): void {
    void this.router.navigate([], { queryParams: { anbieter: name, art: type } });
  }
}
