import { DecimalPipe } from '@angular/common';
import { Component, DOCUMENT, DestroyRef, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { Observable, Subscription, forkJoin, map } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Alert } from '../../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../../core/api/ks-api';
import { berlinMoment } from '../../../../core/dates';
import { scrollToSection } from '../../../../core/navigation/scroll-to';
import { entryId } from '../../../../core/navigation/sub-page';
import { OverviewStore } from '../../../../core/stores/overview-store';
import { Account, ReviewItem, ReviewList, keepsBookings } from '../../../../core/api/models';
import { FilingDraft } from '../../filing-draft';
import { MissingCoins } from './missing-coins/missing-coins';
import { MissingPrice } from './missing-price/missing-price';
import { OpeningList } from './opening-list/opening-list';
import { OpeningQuestion } from './opening-question/opening-question';
import { BLOCKED, HINTS, KINDS, OPENING_KINDS, OTHER } from './review-kinds';
import { TransferQuestion } from './transfer-question/transfer-question';

/**
 * Schritt 2: offene Punkte des Jahres klären. Fehlende Euro-Kurse ermittelt die App zuerst selbst; was dann noch offen ist, beantwortet man
 * direkt an der Buchung. Entscheidungen werden protokolliert und lassen sich zurücknehmen.
 */
@Component({
  selector: 'ks-review-step',
  imports: [Alert, DecimalPipe, MatButtonModule, MatIconModule, MatProgressBarModule, MissingCoins, MissingPrice, OpeningList, OpeningQuestion, TransferQuestion],
  templateUrl: './review-step.html',
  styleUrl: './review-step.scss',
})
export class ReviewStep {
  private readonly api = inject(KsApi);
  private readonly store = inject(OverviewStore);
  protected readonly draft = inject(FilingDraft);

  readonly active = input(false);
  /** Coin, um den es laut Adresse geht: Seine Punkte stehen zuerst und hervorgehoben. */
  readonly coin = input<string | null>(null);
  /** Der Nutzer will fehlende Exporte hochladen. */
  readonly toData = output<void>();

  protected readonly list = signal<ReviewList | null>(null);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  private readonly expanded = signal<ReadonlySet<string>>(new Set());

  /** Befunde nach Art gruppiert, in der Reihenfolge der Erklärungen (Transfers zuerst). */
  protected readonly groups = computed(() => {
    const open = (this.list()?.open ?? []).filter((i) => i.kind !== BLOCKED && !(i.kind in HINTS));
    const order = Object.keys(KINDS);
    const kinds = [...new Set(open.map((i) => i.kind))].sort((a, b) => (order.indexOf(a) + 1 || 99) - (order.indexOf(b) + 1 || 99));
    const first = (i: ReviewItem) => (this.isWanted(i) ? 0 : 1);
    return kinds.map((kind) => ({ kind, info: KINDS[kind] ?? OTHER, items: open.filter((i) => i.kind === kind).sort((a, b) => first(a) - first(b)) }))
      .sort((a, b) => first(a.items[0]) - first(b.items[0]));
  });

  protected isWanted(i: ReviewItem): boolean {
    return !!this.coin() && i.symbol === this.coin();
  }
  /** Der Coin ist in diesem Jahr schon geklärt; ohne Hinweis sucht man ihn vergeblich. */
  protected readonly wantedDone = computed(() => !!this.coin() && !!this.shown() && !this.shown()!.open.some((i) => this.isWanted(i)));

  /** Der erste Punkt zu diesem Coin; dorthin springt die Seite einmal. */
  protected readonly firstWanted = computed(() => this.groups().flatMap((g) => g.items).find((i) => this.isWanted(i))?.id ?? null);
  protected readonly wantedAnchor = entryId('coin');
  private jumped = false;

  protected readonly count = computed(() => this.groups().reduce((sum, g) => sum + g.items.length, 0));
  protected readonly blocked = computed(() => (this.list()?.open ?? []).filter((i) => i.kind === BLOCKED));
  protected readonly hints = computed(() => (this.list()?.open ?? []).filter((i) => i.kind in HINTS).map((i) => ({
    id: i.id, title: HINTS[i.kind], account: i.account, message: i.message, symbol: i.symbol,
    // Eine einzelne Stelle nennt schon der Satz.
    spans: (i.spans?.length ?? 0) > 1 ? i.spans!.map((s) => ({ from: s.fromUtc && berlinMoment(s.fromUtc), until: berlinMoment(s.untilUtc), quantity: s.quantity, digits: s.quantity < 1 ? '1.0-8' : '1.2-2' })) : [],
  })));
  protected readonly blockedText = computed(() => {
    const coins = [...new Set(this.blocked().map((i) => i.symbol).filter((s) => !!s))];
    const which = coins.length > 0 ? `Für ${coins.join(', ')}` : 'Für einzelne Coins';
    return this.count() > 0
      ? `${which} rechnet die App erst weiter, wenn die Punkte oben geklärt sind. Dabei können neue Fragen auftauchen.`
      : `${which} ist die Berechnung angehalten. Die Ursache ist meist ein offener Punkt in einem früheren Jahr.`;
  });

  /** Je Durchgang und nach jeder Antwort fragt die App höchstens einmal selbst nach Kursen. */
  private filled = false;
  protected readonly fetching = signal(false);
  /** Beim ersten Durchgang wartet die Liste auf die Kurse, weil sich vieles von selbst erledigt; danach bleibt sie samt begonnener Eingaben stehen. */
  private readonly first = signal(true);
  protected readonly shown = computed(() => (this.fetching() && this.first() ? null : this.list()));
  private request?: Subscription;
  private readonly fillProblem = signal<string | null>(null);
  /** Nur zeigen, wenn wirklich noch ein Kurs fehlt. */
  protected readonly problem = computed(() => (this.needsPrices(this.list()) ? this.fillProblem() : null));

  constructor() {
    inject(DestroyRef).onDestroy(() => this.request?.unsubscribe());
    const document = inject(DOCUMENT);
    effect(() => this.jump(document));
    effect(() => {
      if (this.active()) {
        this.draft.year();
        untracked(() => {
          this.filled = false;
          this.first.set(true);
          this.reload(true);
        });
      }
    });
  }

  private jump(document: Document): void {
    if (this.jumped || !this.shown() || !this.firstWanted()) return;
    this.jumped = true;
    setTimeout(() => scrollToSection(document, this.wantedAnchor));
  }

  private needsPrices(list: ReviewList | null): boolean {
    return !!list?.open.some((i) => i.kind === 'MissingPrice' || (OPENING_KINDS.includes(i.kind) && !i.estimateEur));
  }

  /** Eine Frage ist beantwortet: neu rechnen und die Startseite auffrischen. */
  protected answered(withAccounts = false): void {
    this.filled = false;
    this.first.set(false);
    this.reload(withAccounts);
    this.store.refresh();
  }

  private reload(withAccounts = false): void {
    if (withAccounts) this.api.listAccounts().subscribe({ next: (a) => this.accounts.set(a.filter(keepsBookings)), error: (e: unknown) => this.error.set(errorMessage(e)) });
    // Eine verspätete Antwort zum vorigen Jahr darf die neue Liste nicht ersetzen.
    this.request?.unsubscribe();
    this.request = this.api.review(this.draft.year()).subscribe({
      next: (list) => {
        this.list.set(list);
        if (!this.filled && this.needsPrices(list)) this.fill();
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  protected fill(): void {
    this.filled = true;
    this.loadPrices(this.api.fillPrices().pipe(map((r) => r.problem)));
  }

  protected retry(): void {
    this.first.set(false);
    this.fill();
  }

  protected uploadEcb(event: Event): void {
    this.first.set(false);
    const file = (event.target as HTMLInputElement).files?.[0];
    if (file) this.loadPrices(this.api.uploadEcb(file).pipe(map(() => null)));
  }

  private loadPrices(request: Observable<string | null>): void {
    this.fetching.set(true);
    this.fillProblem.set(null);
    request.subscribe({
      next: (problem) => {
        this.fetching.set(false);
        this.fillProblem.set(problem);
        this.reload();
        this.store.refresh();
      },
      error: (e: unknown) => {
        this.fetching.set(false);
        this.fillProblem.set(errorMessage(e));
      },
    });
  }

  /** „2 SOL“ und „05.06.2025, 11:00 · Bitget“; ohne Coin oder Zeitpunkt bleibt es beim Text der Berechnung. */
  protected headline(item: ReviewItem): { what: string; where: string } | null {
    if (!item.symbol || !item.atUtc) return null;
    const at = new Date(item.atUtc).toLocaleString('de-DE', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit', timeZone: 'Europe/Berlin' });
    const amount = item.quantity ? `${item.quantity.toLocaleString('de-DE', { maximumFractionDigits: 8 })} ` : '';
    return { what: amount + item.symbol, where: [`${at} Uhr`, item.account].filter(Boolean).join(' · ') };
  }

  protected visible(kind: string, items: ReviewItem[]): ReviewItem[] {
    return this.expanded().has(kind) ? items : items.slice(0, 3);
  }

  protected expand(kind: string): void {
    this.expanded.update((s) => new Set([...s, kind]));
  }

  protected shortMessage(message: string): string {
    return message.replace(/^Buchung zur Prüfung: /, '').replace(/ Kaufdatum und Kaufpreis fehlen\. Es wird nie 0 EUR angenommen\.$/, '');
  }

  protected accountName(id: string): string {
    return this.accounts().find((a) => a.id === id)?.name ?? id.slice(0, 8);
  }

  /** Der Befund erklärt selbst, was passiert ist; die Erklärung steht dann offen da. */
  protected explained(item: ReviewItem): boolean {
    return item.kind === 'UnknownInflow' || item.actions.includes('acknowledge');
  }

  protected estimable(items: ReviewItem[]): ReviewItem[] {
    return items.filter((i) => i.estimateEur && i.accountId && i.assetId && i.atUtc);
  }

  protected takeAll(items: ReviewItem[]): void {
    this.act(forkJoin(this.estimable(items).map((i) => this.api.decideOpening(i.accountId!, i.assetId!, i.atUtc!, {}))));
  }

  protected acknowledge(item: ReviewItem): void {
    if (item.transactionId) this.act(this.api.acknowledge(item.transactionId, null));
  }

  protected acknowledgeAll(items: ReviewItem[]): void {
    const requests = items.filter((i) => i.transactionId).map((i) => this.api.acknowledge(i.transactionId as string, null));
    this.act(forkJoin(requests));
  }

  protected revoke(transactionId: string): void {
    this.act(this.api.revoke(transactionId));
  }

  private act(request: Observable<unknown>): void {
    this.busy.set(true);
    this.error.set(null);
    request.subscribe({
      next: () => {
        this.busy.set(false);
        this.answered();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }
}
