import { Component, computed, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatAutocompleteModule, MatAutocompleteSelectedEvent } from '@angular/material/autocomplete';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { ACCOUNT_TYPES, Provider, knownProvider, searchProviders } from '../account-catalog';
import { ProviderLogo } from '../provider-logo/provider-logo';

/** Suche nach Börse, Broker, Bank oder Wallet: Liste mit Logo und Namen; unbekannte Namen lassen sich übernehmen. */
@Component({
  selector: 'ks-provider-search',
  imports: [FormsModule, MatAutocompleteModule, MatFormFieldModule, MatIconModule, MatInputModule, ProviderLogo],
  templateUrl: './provider-search.html',
  styleUrl: './provider-search.scss',
})
export class ProviderSearch {
  readonly chosen = output<Provider>();
  /** Name eines Anbieters, den die App nicht kennt. */
  readonly custom = output<string>();

  protected readonly query = signal('');

  /** Treffer nach Art gruppiert; die Gruppe mit dem besten Treffer steht oben. */
  protected readonly groups = computed(() => {
    const found = searchProviders(this.query());
    const order = this.query().trim() ? [...new Set(found.map((p) => p.type))] : ACCOUNT_TYPES.map((t) => t.value);
    return order.map((type) => ({ type, label: ACCOUNT_TYPES.find((t) => t.value === type)!.group, providers: found.filter((p) => p.type === type) }));
  });

  protected readonly unknown = computed(() => {
    const name = this.query().trim();
    return name && !knownProvider(name) ? name : null;
  });

  /** Was die App bei diesem Anbieter selbst kann; sonst steht dort nichts. */
  protected ability(p: Provider): string | null {
    if (p.api || p.type === 'Bank' || p.type === 'Wallet') return 'Abruf möglich';
    return p.export.direct ? 'Datei genügt' : null;
  }

  protected readonly display = (value: Provider | string | null) => (typeof value === 'string' ? value : (value?.name ?? ''));

  /** Bei der Auswahl meldet das Feld den Eintrag selbst; gesucht wird nur nach Getipptem. */
  protected type(value: Provider | string | null): void {
    if (typeof value === 'string') this.query.set(value);
  }

  protected select(event: MatAutocompleteSelectedEvent): void {
    const value = event.option.value as Provider | string;
    if (typeof value === 'string') this.custom.emit(value);
    else this.chosen.emit(value);
  }

  /** Eingabetaste ohne markierten Eintrag: den genauen Namen oder den einzigen Treffer nehmen, sonst nichts erraten. */
  protected enter(event: Event, marked: boolean): void {
    if (marked || event.defaultPrevented) return;
    // Sonst schickte die Taste das Formular ab.
    event.preventDefault();
    const found = searchProviders(this.query());
    const known = knownProvider(this.query());
    // Depot oder Bankkonto derselben Bank: Das weiß nur der Nutzer.
    if (known && found.some((p) => p !== known && p.name === known.name)) return;
    const provider = known ?? (found.length === 1 ? found[0] : undefined);
    if (provider) this.chosen.emit(provider);
    else if (found.length === 0 && this.unknown()) this.custom.emit(this.unknown()!);
  }
}
