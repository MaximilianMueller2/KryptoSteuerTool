import { ApplicationRef, Component, DOCUMENT, computed, inject, signal } from '@angular/core';
import { MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { Router, RouterLink } from '@angular/router';
import { CoinCard, CoinsApi } from '../../api/coins-api';
import { remembered } from '../../live/remembered';
import { showAi } from '../../ai/show-ai';
import { NAV_AREAS, pagesOf, titleOf } from '../../navigation/areas';
import { scrollToSection } from '../../navigation/scroll-to';
import { TextSize } from '../../text-size/text-size';
import { ENTRIES, SearchEntry, find } from '../search-index';

/** Vor der Eingabe stehen die Seiten der App da. */
const FIRST = NAV_AREAS.flatMap(pagesOf).map((t) => ENTRIES.find((e) => e.title === titleOf(t))!);

/** Suche über alle Seiten, Ansichten und Coins. Pfeiltasten wählen, Eingabe öffnet. */
@Component({
  selector: 'ks-search-dialog',
  imports: [MatIconModule, RouterLink],
  templateUrl: './search-dialog.html',
  styleUrl: './search-dialog.scss',
})
export class SearchDialog {
  private readonly ref = inject<MatDialogRef<SearchDialog>>(MatDialogRef);
  private readonly router = inject(Router);
  private readonly document = inject(DOCUMENT);
  private readonly text = inject(TextSize);
  /** Bleibt bestehen, wenn das Fenster schon zu ist. */
  private readonly injector = inject(ApplicationRef).injector;
  private readonly cards = remembered<CoinCard[]>('coins');

  protected readonly query = signal('');
  protected readonly at = signal(0);
  private readonly entries = computed<SearchEntry[]>(() => [
    ...ENTRIES,
    ...(this.cards() ?? []).map((c) => ({ title: `${c.name} (${c.symbol})`, about: c.summary, icon: 'manage_search', link: `/markt/krypto/coins/${c.symbol}`, words: [c.symbol, ...c.aliases].join(' ') })),
  ]);
  protected readonly results = computed<SearchEntry[]>(() => {
    const query = this.query().trim();
    if (!query) return FIRST;
    const found = find(this.entries(), query);
    // Unbekannte Coins schlägt der Coin-Check bei CoinGecko nach.
    if (found.length || !/^[a-z0-9]{1,20}$/i.test(query)) return found;
    return [{ title: query.toUpperCase(), about: 'Als Coin bei CoinGecko nachschlagen', icon: 'travel_explore', link: `/markt/krypto/coins/${query.toUpperCase()}` }];
  });

  constructor() {
    inject(CoinsApi).list().subscribe({ next: (c) => this.cards.set(c), error: () => undefined });
  }

  protected type(value: string): void {
    this.query.set(value);
    this.at.set(0);
  }

  protected move(e: Event, step: 1 | -1): void {
    e.preventDefault();
    const count = this.results().length;
    if (!count) return;
    this.at.update((i) => (i + step + count) % count);
    this.document.getElementById(`treffer-${this.at()}`)?.scrollIntoView?.({ block: 'nearest' });
  }

  protected enter(): void {
    const e = this.results()[this.at()];
    if (e) this.go(e);
  }

  protected click(event: MouseEvent, e: SearchEntry): void {
    // Neuer Tab oder neues Fenster: Der Browser macht das selbst.
    if (event.ctrlKey || event.metaKey || event.shiftKey || event.button !== 0) return;
    event.preventDefault();
    event.stopPropagation();
    this.go(e);
  }

  private go(e: SearchEntry): void {
    if (e.action === 'ai') this.ref.afterClosed().subscribe(() => void showAi(this.injector));
    this.ref.close();
    if (e.action === 'ai') return;
    if (e.action) return this.text.open.set(true);
    void this.router.navigate([e.link], { queryParams: e.query, fragment: e.fragment }).then(() => { if (e.fragment) scrollToSection(this.document, e.fragment); });
  }
}
