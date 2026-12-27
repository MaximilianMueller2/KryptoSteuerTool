import { Component, Injector, inject, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';

/** Öffnet die Suche über alle Seiten und Coins, auch mit Strg+K. Das Fenster selbst lädt erst beim ersten Öffnen. */
@Component({
  selector: 'ks-search-button',
  imports: [MatIconModule],
  templateUrl: './search-button.html',
  styleUrl: './search-button.scss',
  host: { '[class.wide]': 'wide()', '(document:keydown)': 'key($event)' },
})
export class SearchButton {
  /** Breites Feld mit Beispielen für die Startseite; auf Strg+K hört nur der Knopf in der Leiste. */
  readonly wide = input(false);
  private readonly injector = inject(Injector);

  protected key(e: KeyboardEvent): void {
    if (this.wide() || !(e.ctrlKey || e.metaKey) || e.shiftKey || e.altKey || e.key.toLowerCase() !== 'k') return;
    e.preventDefault();
    void this.open();
  }

  protected async open(): Promise<void> {
    const { openSearch } = await import('../search-dialog/open');
    openSearch(this.injector);
  }
}
