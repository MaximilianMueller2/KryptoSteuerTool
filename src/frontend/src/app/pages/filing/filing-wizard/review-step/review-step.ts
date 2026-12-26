import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { forkJoin } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { KsApi, errorMessage } from '../../../../core/api/ks-api';
import { OverviewStore } from '../../../../core/stores/overview-store';
import { Account, ReviewItem, ReviewList } from '../../../../core/api/models';
import { FilingDraft } from '../../filing-draft';
import { MissingPrice } from './missing-price/missing-price';

const NEW_ACCOUNT = '__new__';

interface KindInfo {
  title: string;
  help: string;
  icon: string;
  /** Lösung ist ein fehlender Export: Knopf, der zum Hochladen springt. */
  needsData?: boolean;
}

/** Verständliche Überschrift und Erklärung je Befundart; unbekannte Arten fallen auf einen allgemeinen Text zurück. */
export const KINDS: Record<string, KindInfo> = {
  MissingPrice: {
    title: 'Euro-Kurs fehlt',
    icon: 'euro',
    help: 'Fürs Finanzamt zählt der Wert in Euro. Schlage den Kurs zu diesem Zeitpunkt nach (z. B. bei CoinGecko) und trage ihn ein.',
  },
  UnmatchedTransferOut: {
    title: 'Wohin ging diese Auszahlung?',
    icon: 'call_made',
    help: 'Coins haben ein Konto verlassen, aber bei keinem anderen Konto kommen sie an. Gingen sie an dich selbst, ist das steuerfrei.',
  },
  UnmatchedTransferIn: {
    title: 'Woher kam diese Einzahlung?',
    icon: 'call_received',
    help: 'Die App kennt Kaufdatum und Kaufpreis dieser Coins nicht. Lade den Export des Kontos hoch, von dem sie kamen.',
    needsData: true,
  },
  NegativeHolding: {
    title: 'Mehr verkauft als vorhanden',
    icon: 'remove_circle',
    help: 'Meist fehlt ein älterer Export oder eine Einzahlung von einem anderen Konto. Lade ihn hoch, dann löst sich der Punkt.',
    needsData: true,
  },
  TransactionNeedsReview: {
    title: 'Kurz ansehen',
    icon: 'visibility',
    help: 'Diese Buchungen wertet die App nicht aus, meist geht es um Aktien oder Optionsscheine. Für Krypto spielen sie dann keine Rolle.',
  },
};

/** Folge anderer Punkte: kein eigener Punkt zum Klären, nur ein Hinweis. */
const BLOCKED = 'AssetBlocked';

const OTHER: KindInfo = { title: 'Weitere Hinweise', icon: 'info', help: 'Bitte ansehen.' };

/**
 * Schritt 2: offene Punkte des Jahres klären. Fehlen Euro-Kurse, lädt die App zuerst selbst die der EZB (Dollar und Stablecoins); was dann noch
 * fehlt, trägt man direkt an der Buchung ein. Entscheidungen werden protokolliert und lassen sich zurücknehmen.
 */
@Component({
  selector: 'ks-review-step',
  imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule, MissingPrice],
  templateUrl: './review-step.html',
  styleUrl: './review-step.scss',
})
export class ReviewStep {
  private readonly api = inject(KsApi);
  private readonly store = inject(OverviewStore);
  protected readonly draft = inject(FilingDraft);

  readonly active = input(false);
  /** Der Nutzer will fehlende Exporte hochladen. */
  readonly toData = output<void>();

  protected readonly newAccount = NEW_ACCOUNT;
  protected readonly list = signal<ReviewList | null>(null);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly targets = signal<Record<string, string>>({});
  protected readonly newName = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  private readonly expanded = signal<ReadonlySet<string>>(new Set());

  /** Befunde nach Art gruppiert, in der Reihenfolge der Erklärungen (Transfers zuerst). */
  protected readonly groups = computed(() => {
    const open = (this.list()?.open ?? []).filter((i) => i.kind !== BLOCKED);
    const order = Object.keys(KINDS);
    const kinds = [...new Set(open.map((i) => i.kind))].sort((a, b) => (order.indexOf(a) + 1 || 99) - (order.indexOf(b) + 1 || 99));
    return kinds.map((kind) => ({ kind, info: KINDS[kind] ?? OTHER, items: open.filter((i) => i.kind === kind) }));
  });

  protected readonly count = computed(() => this.groups().reduce((sum, g) => sum + g.items.length, 0));
  protected readonly blocked = computed(() => (this.list()?.open ?? []).filter((i) => i.kind === BLOCKED));
  protected readonly blockedText = computed(() => {
    const coins = [...new Set(this.blocked().map((i) => i.symbol).filter((s) => !!s))];
    const which = coins.length > 0 ? `Für ${coins.join(', ')}` : 'Für einzelne Coins';
    return this.count() > 0
      ? `${which} rechnet die App erst weiter, wenn die Punkte oben geklärt sind. Dabei können neue Fragen auftauchen.`
      : `${which} ist die Berechnung angehalten. Die Ursache ist meist ein offener Punkt in einem früheren Jahr.`;
  });

  /** EZB-Kurse holt die App je Durchgang höchstens einmal von selbst. */
  private ecbTried = false;
  protected readonly fetching = signal(false);
  protected readonly ecbError = signal<string | null>(null);

  constructor() {
    effect(() => {
      if (this.active()) {
        this.draft.year();
        untracked(() => this.reload(true));
      }
    });
  }

  protected reload(withAccounts = false): void {
    if (withAccounts) this.api.listAccounts().subscribe({ next: (a) => this.accounts.set(a), error: (e: unknown) => this.error.set(errorMessage(e)) });
    this.api.review(this.draft.year()).subscribe({
      next: (list) => {
        this.list.set(list);
        if (!this.ecbTried && list.open.some((i) => i.kind === 'MissingPrice')) this.fetchEcb();
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  protected fetchEcb(): void {
    this.ecbTried = true;
    this.loadEcb(this.api.fetchEcb());
  }

  protected uploadEcb(event: Event): void {
    const file = (event.target as HTMLInputElement).files?.[0];
    if (file) this.loadEcb(this.api.uploadEcb(file));
  }

  private loadEcb(request: ReturnType<KsApi['fetchEcb']>): void {
    this.fetching.set(true);
    this.ecbError.set(null);
    request.subscribe({
      next: () => {
        this.fetching.set(false);
        this.reload();
        this.store.refresh();
      },
      error: (e: unknown) => {
        this.fetching.set(false);
        this.ecbError.set(errorMessage(e));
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
    return message.replace(/^Buchung zur Prüfung: /, '');
  }

  protected otherAccounts(item: ReviewItem): Account[] {
    return this.accounts().filter((a) => a.id !== item.accountId);
  }

  protected accountName(id: string): string {
    return this.accounts().find((a) => a.id === id)?.name ?? id.slice(0, 8);
  }

  /** Kein Ziel vorbelegt: ein falscher Transfer wäre steuerlich folgenreich, deshalb wählt der Nutzer bewusst. */
  protected target(item: ReviewItem): string | null {
    return this.targets()[item.id] ?? null;
  }

  protected canDecide(item: ReviewItem): boolean {
    const t = this.target(item);
    return t !== null && (t !== NEW_ACCOUNT || this.newName().trim().length > 0);
  }

  protected setTarget(item: ReviewItem, value: string): void {
    this.targets.update((t) => ({ ...t, [item.id]: value }));
  }

  protected ownTransfer(item: ReviewItem): void {
    if (!item.transactionId) return;
    const target = this.target(item);
    if (!target) return;
    const body = target === NEW_ACCOUNT ? { newAccountName: this.newName().trim() } : { targetAccountId: target };
    this.act(this.api.decideOwnTransfer(item.transactionId, body), true);
  }

  protected acknowledge(item: ReviewItem): void {
    if (item.transactionId) this.act(this.api.acknowledge(item.transactionId, null), false);
  }

  protected acknowledgeAll(items: ReviewItem[]): void {
    const requests = items.filter((i) => i.transactionId).map((i) => this.api.acknowledge(i.transactionId as string, null));
    this.act(forkJoin(requests), false);
  }

  protected revoke(transactionId: string): void {
    this.act(this.api.revoke(transactionId), false);
  }

  private act(request: { subscribe: (o: { next: () => void; error: (e: unknown) => void }) => unknown }, withAccounts: boolean): void {
    this.busy.set(true);
    this.error.set(null);
    request.subscribe({
      next: () => {
        this.busy.set(false);
        this.reload(withAccounts);
        this.store.refresh();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }
}
