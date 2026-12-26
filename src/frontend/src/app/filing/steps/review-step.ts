import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { forkJoin } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { KsApi, errorMessage } from '../../api/ks-api';
import { OverviewStore } from '../../api/overview-store';
import { Account, ReviewItem, ReviewList } from '../../api/models';
import { FilingDraft } from '../filing-draft';
import { MissingPrice } from './missing-price';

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
  template: `
    @if (error(); as e) {
      <div class="banner error" role="alert" data-testid="error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
    }

    @if (fetching()) {
      <p class="muted" data-testid="fetching" i18n="@@reviewStep.fetching">Lade die amtlichen Euro-Kurse der Europäischen Zentralbank …</p>
      <mat-progress-bar mode="indeterminate" />
    } @else if (list(); as l) {
      @if (count() === 0 && blocked().length === 0) {
        <div class="banner ok" data-testid="empty"><mat-icon>task_alt</mat-icon>
          <span class="grow" i18n="@@reviewStep.empty">Alles klar: Für {{ draft.year() }} ist nichts offen.</span>
        </div>
      } @else {
        <p class="lead" data-testid="lead"><strong>{{ count() }} {{ count() === 1 ? 'Punkt' : 'Punkte' }}</strong>&ngsp;<ng-container i18n="@@reviewStep.lead">kann die App nicht allein entscheiden. Weißt du etwas gerade nicht, geh einfach weiter und kläre es später.</ng-container></p>
      }

      @for (g of groups(); track g.kind) {
        <section class="group" [attr.data-testid]="'group-' + g.kind">
          <div class="group-head">
            <mat-icon class="kind-icon">{{ g.info.icon }}</mat-icon>
            <div class="grow">
              <h3>{{ g.info.title }} <span class="count">{{ g.items.length }}</span></h3>
              <p class="muted help">{{ g.info.help }}</p>
              @if (g.info.needsData) {
                <button matButton="outlined" type="button" (click)="toData.emit()" data-testid="to-data"><mat-icon>upload_file</mat-icon> <ng-container i18n="@@reviewStep.toData">Export hochladen</ng-container></button>
              }
            </div>
          </div>

          @if (g.kind === 'MissingPrice') {
            @if (ecbError(); as e) {
              <div class="banner warn" data-testid="ecb-error"><mat-icon>cloud_off</mat-icon>
                <span class="grow">{{ e }} <ng-container i18n="@@reviewStep.ecbError">Klappt der Abruf, erledigen sich diese Punkte oft von selbst.</ng-container></span>
                <button matButton type="button" (click)="fetchEcb()" data-testid="ecb-retry" i18n="@@reviewStep.retry">Erneut versuchen</button>
              </div>
              <details class="more offline">
                <summary i18n="@@reviewStep.offline">Ohne Internet: EZB-Datei auswählen</summary>
                <p class="muted" i18n="@@reviewStep.offlineHint">Lade eurofxref-hist.zip von der Website der EZB herunter und wähle die Datei hier aus.</p>
                <input type="file" accept=".csv,.zip" (change)="uploadEcb($event)" data-testid="ecb-file" aria-label="EZB-Datei" />
              </details>
            }
          }

          @if (g.kind === 'TransactionNeedsReview' && g.items.length > 1) {
            <button matButton="filled" type="button" [disabled]="busy()" (click)="acknowledgeAll(g.items)" data-testid="acknowledge-all">
              <mat-icon>done_all</mat-icon> <ng-container i18n="@@reviewStep.ackAll">Alle {{ g.items.length }} als geprüft markieren</ng-container>
            </button>
          }

          <ul class="items">
            @for (item of visible(g.kind, g.items); track item.id) {
              <li data-testid="item">
                @if (headline(item); as h) {
                  <p class="headline" data-testid="headline"><strong>{{ h.what }}</strong>&ngsp;<span class="muted">{{ h.where }}</span></p>
                }
                @if (item.kind === 'MissingPrice' && item.symbol && item.atUtc) {
                  <ks-missing-price [item]="item" (saved)="reload()" />
                } @else if (!headline(item) || item.actions.includes('acknowledge')) {
                  <p class="message">{{ shortMessage(item.message) }}</p>
                }
                @if (item.actions.includes('transfer-to-own-account') && item.transactionId) {
                  <div class="targets">
                    @for (a of otherAccounts(item); track a.id) {
                      <button type="button" class="target" [class.selected]="target(item) === a.id" (click)="setTarget(item, a.id)" [attr.data-testid]="'target-' + a.name">{{ a.name }}</button>
                    }
                    <button type="button" class="target" [class.selected]="target(item) === newAccount" (click)="setTarget(item, newAccount)" data-testid="target-new">
                      <mat-icon>add</mat-icon> <ng-container i18n="@@reviewStep.newWallet">Anderes eigenes Wallet</ng-container>
                    </button>
                  </div>
                  <div class="row">
                    @if (target(item) === newAccount) {
                      <mat-form-field subscriptSizing="dynamic">
                        <mat-label i18n="@@reviewStep.newName">Name, z. B. Ledger oder MetaMask</mat-label>
                        <input matInput [ngModel]="newName()" (ngModelChange)="newName.set($event)" name="newName" data-testid="new-name" />
                      </mat-form-field>
                    }
                    <button matButton="filled" type="button" [disabled]="busy() || !canDecide(item)" (click)="ownTransfer(item)" data-testid="own-transfer">
                      <mat-icon>check</mat-icon> <ng-container i18n="@@reviewStep.confirm">Ging an mich</ng-container>
                    </button>
                  </div>
                  <p class="muted small" i18n="@@reviewStep.otherwise">Verkauft, verschenkt oder verloren? Dann lass den Punkt offen und frage eine Steuerberatung.</p>
                }
                @if (item.actions.includes('acknowledge') && item.transactionId) {
                  <button matButton="outlined" type="button" [disabled]="busy()" (click)="acknowledge(item)" data-testid="acknowledge">
                    <mat-icon>check</mat-icon> <ng-container i18n="@@reviewStep.ack">Geprüft</ng-container>
                  </button>
                }
                @if (headline(item) && !item.actions.includes('acknowledge')) {
                  <details class="tech"><summary i18n="@@reviewStep.tech">Genauer Hinweis</summary><p class="message">{{ item.message }}</p></details>
                }
              </li>
            }
          </ul>
          @if (g.items.length > visible(g.kind, g.items).length) {
            <button matButton type="button" (click)="expand(g.kind)" [attr.data-testid]="'show-all-' + g.kind">
              <ng-container i18n="@@reviewStep.showAll">Alle {{ g.items.length }} anzeigen</ng-container>
            </button>
          }
        </section>
      }

      @if (blocked().length > 0) {
        <p class="muted blocked" data-testid="blocked"><mat-icon>hourglass_top</mat-icon>
          <span>{{ blockedText() }}</span></p>
      }

      @if (l.decisions.length > 0) {
        <details class="more">
          <summary><ng-container i18n="@@reviewStep.decisions">Deine Entscheidungen</ng-container> ({{ l.decisions.length }})</summary>
          <ul data-testid="decisions">
            @for (d of l.decisions; track d.transactionId) {
              <li>
                {{ d.kind === 'TransferToOwnAccount' ? 'Auszahlung an dich' : 'Angesehen' }}
                @if (d.targetAccountId) { → {{ accountName(d.targetAccountId) }} }
                <button matButton type="button" (click)="revoke(d.transactionId)" i18n="@@reviewStep.revoke">Zurücknehmen</button>
              </li>
            }
          </ul>
        </details>
      }
    } @else {
      <mat-progress-bar mode="indeterminate" />
    }
  `,
  styles: `
    .lead { margin: 0 0 16px; }
    .group { padding: 16px 20px; border-radius: 16px; background: var(--mat-sys-surface-container-high); margin-bottom: 12px; }
    .group-head { display: flex; gap: 16px; align-items: flex-start; margin-bottom: 12px; }
    .group h3 { margin: 0; font: var(--mat-sys-title-medium); }
    .kind-icon { color: var(--mat-sys-primary); margin-top: 2px; }
    .grow { flex: 1; }
    .count {
      display: inline-grid; place-items: center; min-width: 22px; height: 22px; padding: 0 6px; margin-left: 6px;
      border-radius: 11px; background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); font: var(--mat-sys-label-medium); vertical-align: middle;
    }
    .help { margin: 4px 0 0; max-width: 80ch; }
    .group-head button { margin-top: 12px; }
    .headline { margin: 0 0 8px; }
    .tech { margin-top: 8px; font: var(--mat-sys-body-small); color: var(--mat-sys-on-surface-variant); }
    .tech summary { cursor: pointer; }
    .tech p { margin: 4px 0 0; overflow-wrap: anywhere; }
    .blocked { display: flex; gap: 8px; align-items: flex-start; }
    .offline { margin: 0 0 12px; }
    .items { list-style: none; padding: 0; margin: 12px 0 0; display: grid; grid-template-columns: minmax(0, 1fr); gap: 8px; }
    .items li { padding: 12px 16px; border-radius: 12px; background: var(--mat-sys-surface-container-highest); }
    .message { margin: 0 0 8px; font: var(--mat-sys-body-medium); color: var(--mat-sys-on-surface-variant); }
    .targets { display: flex; flex-wrap: wrap; gap: 8px; margin-bottom: 12px; }
    .target {
      display: inline-flex; align-items: center; gap: 6px; padding: 10px 16px; border-radius: 12px; cursor: pointer; color: inherit;
      border: 1.5px solid var(--mat-sys-outline-variant); background: var(--mat-sys-surface-container-low); font: var(--mat-sys-label-large);
    }
    .target mat-icon { font-size: 18px; width: 18px; height: 18px; }
    .target.selected { border-color: var(--mat-sys-primary); background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); }
    .small { font: var(--mat-sys-body-small); margin: 8px 0 0; }
    @media (max-width: 600px) { .group { padding: 12px; } .group-head { gap: 8px; } }
  `,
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
