import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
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

const NEW_ACCOUNT = '__new__';

interface KindInfo {
  title: string;
  help: string;
  icon: string;
  hint?: string;
}

/** Verständliche Überschrift und Erklärung je Befundart; unbekannte Arten fallen auf einen allgemeinen Text zurück. */
export const KINDS: Record<string, KindInfo> = {
  UnmatchedTransferOut: {
    title: 'Auszahlungen ohne Ziel',
    icon: 'call_made',
    help: 'Coins haben ein Konto verlassen, aber kein importiertes Konto hat sie empfangen. Ging es auf ein eigenes Wallet oder eine eigene Börse, markiere es als eigenen Transfer: Das ist steuerfrei, Kaufdatum und Kaufpreis wandern mit.',
  },
  TransactionNeedsReview: {
    title: 'Buchungen, die die App nicht auswertet',
    icon: 'help',
    help: 'Meist Wertpapier-Vorgänge wie Optionsscheine oder Kapitalmaßnahmen. Für die Krypto-Steuer spielen sie keine Rolle; die Wertpapiere stehen in der Jahressteuerbescheinigung deines Brokers. Einmal ansehen und als geprüft markieren.',
  },
  UnmatchedTransferIn: {
    title: 'Einzahlungen ohne Herkunft',
    icon: 'call_received',
    help: 'Hier kamen Coins an, deren Kaufdatum und Kaufpreis die App nicht kennt.',
    hint: 'Gehe zurück zu „Konten & Daten“ und importiere das Konto, von dem sie kamen.',
  },
  MissingPrice: {
    title: 'Fehlende Euro-Kurse',
    icon: 'euro',
    help: 'Für diese Buchungen fehlt ein Euro-Kurs.',
    hint: 'Gehe zurück zum Schritt „Euro-Kurse“ und lade die EZB-Kurse oder trage den Kurs von Hand ein.',
  },
  NegativeHolding: {
    title: 'Bestand reicht nicht',
    icon: 'remove_circle',
    help: 'Es wird mehr verkauft oder ausgezahlt, als laut Import vorhanden ist.',
    hint: 'Meist fehlt ein früherer Export oder eine Einzahlung von einem anderen Konto: zurück zu „Konten & Daten“.',
  },
  AssetBlocked: {
    title: 'Berechnung angehalten',
    icon: 'block',
    help: 'Wegen eines Problems weiter oben wurde die Berechnung für diesen Coin angehalten. Sobald es gelöst ist, verschwindet dieser Punkt.',
  },
};

const OTHER: KindInfo = { title: 'Sonstige Hinweise', icon: 'info', help: 'Bitte ansehen.' };

/** Schritt 4: offene Punkte des Jahres klären. Entscheidungen werden protokolliert und lassen sich zurücknehmen. */
@Component({
  selector: 'ks-review-step',
  imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressBarModule],
  template: `
    <p class="lead" i18n="@@reviewStep.lead">
      Hier steht, was die App für {{ draft.year() }} nicht allein entscheiden kann. Du kannst auch mit offenen Punkten speichern; die Meldung gilt dann als Entwurf.
    </p>

    @if (error(); as e) {
      <div class="banner error" role="alert" data-testid="error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
    }

    @if (list(); as l) {
      @if (l.open.length === 0) {
        <div class="banner ok" data-testid="empty"><mat-icon>task_alt</mat-icon>
          <span class="grow" i18n="@@reviewStep.empty">Keine offenen Punkte für {{ draft.year() }}.</span>
        </div>
      }

      @for (g of groups(); track g.kind) {
        <section class="group" [attr.data-testid]="'group-' + g.kind">
          <div class="group-head">
            <mat-icon class="kind-icon">{{ g.info.icon }}</mat-icon>
            <div class="grow">
              <h3>{{ g.info.title }} <span class="count">{{ g.items.length }}</span></h3>
              <p class="muted help">{{ g.info.help }}</p>
              @if (g.info.hint) { <p class="hint" data-testid="hint">{{ g.info.hint }}</p> }
            </div>
          </div>

          @if (g.kind === 'TransactionNeedsReview' && g.items.length > 1) {
            <button matButton="filled" type="button" [disabled]="busy()" (click)="acknowledgeAll(g.items)" data-testid="acknowledge-all">
              <mat-icon>done_all</mat-icon> <ng-container i18n="@@reviewStep.ackAll">Alle {{ g.items.length }} als geprüft markieren</ng-container>
            </button>
          }

          <ul class="items">
            @for (item of visible(g.kind, g.items); track item.id) {
              <li data-testid="item">
                <p class="message">{{ shortMessage(item.message) }}</p>
                @if (item.actions.includes('transfer-to-own-account') && item.transactionId) {
                  <p class="question" i18n="@@reviewStep.target">Wohin ging die Auszahlung?</p>
                  <div class="targets">
                    @for (a of otherAccounts(item); track a.id) {
                      <button type="button" class="target" [class.selected]="target(item) === a.id" (click)="setTarget(item, a.id)" [attr.data-testid]="'target-' + a.name">{{ a.name }}</button>
                    }
                    <button type="button" class="target" [class.selected]="target(item) === newAccount" (click)="setTarget(item, newAccount)" data-testid="target-new">
                      <mat-icon>add</mat-icon> <ng-container i18n="@@reviewStep.newWallet">Eigenes Wallet, das noch nicht angelegt ist</ng-container>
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
                      <mat-icon>swap_horiz</mat-icon> <ng-container i18n="@@reviewStep.confirm">Als eigenen Transfer bestätigen</ng-container>
                    </button>
                  </div>
                  <p class="muted small" i18n="@@reviewStep.otherwise">Ging es nicht an dich (Verkauf außerhalb, Geschenk, Verlust)? Dann lass den Punkt offen und kläre ihn mit deiner Steuerberatung.</p>
                }
                @if (item.actions.includes('acknowledge') && item.transactionId) {
                  <button matButton="outlined" type="button" [disabled]="busy()" (click)="acknowledge(item)" data-testid="acknowledge">
                    <mat-icon>check</mat-icon> <ng-container i18n="@@reviewStep.ack">Geprüft</ng-container>
                  </button>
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

      @if (l.decisions.length > 0) {
        <details class="decisions">
          <summary><ng-container i18n="@@reviewStep.decisions">Getroffene Entscheidungen</ng-container> ({{ l.decisions.length }})</summary>
          <ul data-testid="decisions">
            @for (d of l.decisions; track d.transactionId) {
              <li>
                {{ d.kind === 'TransferToOwnAccount' ? 'Transfer auf eigenes Konto' : 'Geprüft' }}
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
      border-radius: 11px; background: #f9a825; color: #1f1600; font: var(--mat-sys-label-medium); vertical-align: middle;
    }
    .help { margin: 4px 0 0; max-width: 80ch; }
    .hint { margin: 8px 0 0; font: var(--mat-sys-label-large); color: var(--mat-sys-primary); }
    .items { list-style: none; padding: 0; margin: 12px 0 0; display: grid; gap: 8px; }
    .items li { padding: 12px 16px; border-radius: 12px; background: var(--mat-sys-surface-container-highest); }
    .message { margin: 0 0 8px; font: var(--mat-sys-body-medium); color: var(--mat-sys-on-surface-variant); }
    .decisions { margin-top: 12px; }
    .question { margin: 8px 0; font: var(--mat-sys-title-small); }
    .targets { display: flex; flex-wrap: wrap; gap: 8px; margin-bottom: 12px; }
    .target {
      display: inline-flex; align-items: center; gap: 6px; padding: 10px 16px; border-radius: 12px; cursor: pointer; color: inherit;
      border: 1.5px solid var(--mat-sys-outline-variant); background: var(--mat-sys-surface-container-low); font: var(--mat-sys-label-large);
    }
    .target mat-icon { font-size: 18px; width: 18px; height: 18px; }
    .target.selected { border-color: var(--mat-sys-primary); background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); }
    .small { font: var(--mat-sys-body-small); margin: 8px 0 0; }
    .decisions summary { cursor: pointer; font: var(--mat-sys-label-large); }
  `,
})
export class ReviewStep {
  private readonly api = inject(KsApi);
  private readonly store = inject(OverviewStore);
  protected readonly draft = inject(FilingDraft);

  readonly active = input(false);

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
    const open = this.list()?.open ?? [];
    const order = Object.keys(KINDS);
    const kinds = [...new Set(open.map((i) => i.kind))].sort((a, b) => (order.indexOf(a) + 1 || 99) - (order.indexOf(b) + 1 || 99));
    return kinds.map((kind) => ({ kind, info: KINDS[kind] ?? OTHER, items: open.filter((i) => i.kind === kind) }));
  });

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
      next: (list) => this.list.set(list),
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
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
