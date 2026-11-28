import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { KsApi, errorMessage } from '../api/ks-api';
import { OverviewStore } from '../api/overview-store';
import { Account, ReviewItem, ReviewList } from '../api/models';

const NEW_ACCOUNT = '__new__';

interface KindInfo {
  title: string;
  help: string;
  icon: string;
  link?: { to: string; label: string };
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
    help: 'Hier kamen Coins an, deren Kaufdatum und Kaufpreis die App nicht kennt. Importiere das Konto, von dem sie kamen (z. B. eine andere Börse).',
    link: { to: '/import', label: 'Weitere Daten importieren' },
  },
  MissingPrice: {
    title: 'Fehlende Euro-Kurse',
    icon: 'euro',
    help: 'Für diese Buchungen fehlt ein Euro-Kurs. Lade die EZB-Kurse oder trage den Kurs von Hand ein.',
    link: { to: '/kurse', label: 'Zu den Kursen' },
  },
  NegativeHolding: {
    title: 'Bestand reicht nicht',
    icon: 'remove_circle',
    help: 'Es wird mehr verkauft oder ausgezahlt, als laut Import vorhanden ist. Meist fehlt ein früherer Export oder eine Einzahlung von einem anderen Konto.',
    link: { to: '/import', label: 'Weitere Daten importieren' },
  },
  AssetBlocked: {
    title: 'Berechnung angehalten',
    icon: 'block',
    help: 'Wegen eines Problems weiter oben wurde die Berechnung für diesen Coin angehalten. Sobald es gelöst ist, verschwindet dieser Punkt.',
  },
};

const OTHER: KindInfo = { title: 'Sonstige Hinweise', icon: 'info', help: 'Bitte ansehen.' };

@Component({
  selector: 'ks-review-page',
  imports: [DatePipe, FormsModule, RouterLink, MatButtonModule, MatExpansionModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule],
  template: `
    <div class="page-head">
      <div class="step-no" i18n="@@review.step">Schritt 3</div>
      <h1 i18n="@@review.title">Offene Punkte prüfen</h1>
      <p i18n="@@review.lead">
        Hier steht, was die App nicht allein entscheiden kann. Jede Entscheidung wird protokolliert und lässt sich zurücknehmen; deine importierten Daten bleiben unverändert.
      </p>
    </div>

    @if (error(); as e) {
      <div class="banner error" role="alert" data-testid="error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
    }

    @if (list(); as l) {
      @if (l.open.length === 0) {
        <div class="banner ok big" data-testid="empty"><mat-icon>task_alt</mat-icon>
          <span class="grow" i18n="@@review.empty">Alles geprüft – es gibt keine offenen Punkte.</span>
          <a matButton="filled" routerLink="/steuerreport" i18n="@@review.next">Weiter zum Steuerreport</a>
        </div>
      }

      @for (g of groups(); track g.kind) {
        <section class="panel" [attr.data-testid]="'group-' + g.kind">
          <div class="group-head">
            <mat-icon class="kind-icon">{{ g.info.icon }}</mat-icon>
            <div class="grow">
              <h2>{{ g.info.title }} <span class="count">{{ g.items.length }}</span></h2>
              <p class="muted help">{{ g.info.help }}</p>
            </div>
          </div>

          @if (g.kind === 'TransactionNeedsReview' && g.items.length > 1) {
            <button matButton="filled" type="button" [disabled]="busy()" (click)="acknowledgeAll(g.items)" data-testid="acknowledge-all">
              <mat-icon>done_all</mat-icon> <ng-container i18n="@@review.ackAll">Alle {{ g.items.length }} als geprüft markieren</ng-container>
            </button>
          }
          @if (g.info.link) {
            <a matButton="outlined" [routerLink]="g.info.link.to">{{ g.info.link.label }}</a>
          }

          <ul class="items">
            @for (item of visible(g.kind, g.items); track item.id) {
              <li data-testid="item">
                <p class="message">{{ shortMessage(item.message) }}</p>
                @if (item.actions.includes('transfer-to-own-account') && item.transactionId) {
                  <div class="row">
                    <mat-form-field subscriptSizing="dynamic">
                      <mat-label i18n="@@review.target">Wohin ging die Auszahlung?</mat-label>
                      <mat-select [value]="target(item)" (valueChange)="setTarget(item, $event)" data-testid="target">
                        @for (a of otherAccounts(item); track a.id) {
                          <mat-option [value]="a.id">{{ a.name }}</mat-option>
                        }
                        <mat-option [value]="newAccount" i18n="@@review.newWallet">Neues eigenes Wallet …</mat-option>
                      </mat-select>
                    </mat-form-field>
                    @if (target(item) === newAccount) {
                      <mat-form-field subscriptSizing="dynamic">
                        <mat-label i18n="@@review.newName">Name, z. B. Bitget Wallet</mat-label>
                        <input matInput [ngModel]="newName()" (ngModelChange)="newName.set($event)" name="newName" data-testid="new-name" />
                      </mat-form-field>
                    }
                    <button matButton="filled" type="button" [disabled]="busy()" (click)="ownTransfer(item)" data-testid="own-transfer">
                      <mat-icon>swap_horiz</mat-icon> <ng-container i18n="@@review.confirm">Ist ein eigener Transfer</ng-container>
                    </button>
                  </div>
                }
                @if (item.actions.includes('acknowledge') && item.transactionId) {
                  <button matButton="outlined" type="button" [disabled]="busy()" (click)="acknowledge(item)" data-testid="acknowledge">
                    <mat-icon>check</mat-icon> <ng-container i18n="@@review.ack">Geprüft</ng-container>
                  </button>
                }
              </li>
            }
          </ul>
          @if (g.items.length > visible(g.kind, g.items).length) {
            <button matButton type="button" (click)="expand(g.kind)" [attr.data-testid]="'show-all-' + g.kind">
              <ng-container i18n="@@review.showAll">Alle {{ g.items.length }} anzeigen</ng-container>
            </button>
          }
        </section>
      }

      @if (l.decisions.length > 0) {
        <mat-expansion-panel class="decisions">
          <mat-expansion-panel-header>
            <mat-panel-title><ng-container i18n="@@review.decisions">Getroffene Entscheidungen</ng-container>&nbsp;({{ l.decisions.length }})</mat-panel-title>
          </mat-expansion-panel-header>
          <ul data-testid="decisions">
            @for (d of l.decisions; track d.transactionId) {
              <li>
                {{ d.createdAtUtc | date: 'dd.MM.yyyy' }}:
                {{ d.kind === 'TransferToOwnAccount' ? 'Transfer auf eigenes Konto' : 'Geprüft' }}
                @if (d.targetAccountId) { → {{ accountName(d.targetAccountId) }} }
                @if (d.note) { ({{ d.note }}) }
                <button matButton type="button" (click)="revoke(d.transactionId)" i18n="@@review.revoke">Zurücknehmen</button>
              </li>
            }
          </ul>
        </mat-expansion-panel>
      }
    }
  `,
  styles: `
    .big { padding: 20px; }
    .group-head { display: flex; gap: 16px; align-items: flex-start; margin-bottom: 12px; }
    .kind-icon { color: var(--mat-sys-primary); margin-top: 4px; }
    .grow { flex: 1; }
    .count {
      display: inline-grid; place-items: center; min-width: 24px; height: 24px; padding: 0 6px; margin-left: 6px;
      border-radius: 12px; background: #f9a825; color: #1f1600;
      font: var(--mat-sys-label-large); vertical-align: middle;
    }
    .help { margin: 4px 0 0; max-width: 80ch; }
    .items { list-style: none; padding: 0; margin: 16px 0 0; display: grid; gap: 8px; }
    .items li { padding: 12px 16px; border-radius: 12px; background: var(--mat-sys-surface-container-high); }
    .message { margin: 0 0 8px; font: var(--mat-sys-body-medium); color: var(--mat-sys-on-surface-variant); }
    .decisions { margin-top: 16px; }
  `,
})
export class ReviewPage {
  private readonly api = inject(KsApi);
  private readonly store = inject(OverviewStore);

  protected readonly newAccount = NEW_ACCOUNT;
  protected readonly list = signal<ReviewList | null>(null);
  protected readonly accounts = signal<Account[]>([]);
  protected readonly targets = signal<Record<string, string>>({});
  protected readonly newName = signal('Bitget Wallet');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  /** Befunde nach Art gruppiert, in der Reihenfolge der Erklärungen (Transfers zuerst). */
  protected readonly groups = computed(() => {
    const open = this.list()?.open ?? [];
    const order = Object.keys(KINDS);
    const kinds = [...new Set(open.map((i) => i.kind))].sort((a, b) => (order.indexOf(a) + 1 || 99) - (order.indexOf(b) + 1 || 99));
    return kinds.map((kind) => ({ kind, info: KINDS[kind] ?? OTHER, items: open.filter((i) => i.kind === kind) }));
  });

  constructor() {
    this.api.listAccounts().subscribe({ next: (a) => this.accounts.set(a), error: (e: unknown) => this.error.set(errorMessage(e)) });
    this.reload();
  }

  private readonly expanded = signal<ReadonlySet<string>>(new Set());

  /** Lange Gruppen zeigen zunächst drei Einträge; die Sammelaktion gilt trotzdem für alle. */
  protected visible(kind: string, items: ReviewItem[]): ReviewItem[] {
    return this.expanded().has(kind) ? items : items.slice(0, 3);
  }

  protected expand(kind: string): void {
    this.expanded.update((s) => new Set([...s, kind]));
  }

  /** Die Gruppenüberschrift sagt schon, worum es geht; den gleichlautenden Anfang der Meldung weglassen. */
  protected shortMessage(message: string): string {
    return message.replace(/^Buchung zur Prüfung: /, '');
  }

  protected reload(): void {
    this.api.review().subscribe({
      next: (list) => this.list.set(list),
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
    this.store.refresh();
  }

  protected otherAccounts(item: ReviewItem): Account[] {
    return this.accounts().filter((a) => a.id !== item.accountId);
  }

  protected accountName(id: string): string {
    return this.accounts().find((a) => a.id === id)?.name ?? id.slice(0, 8);
  }

  protected target(item: ReviewItem): string {
    return this.targets()[item.id] ?? this.otherAccounts(item)[0]?.id ?? NEW_ACCOUNT;
  }

  protected setTarget(item: ReviewItem, value: string): void {
    this.targets.update((t) => ({ ...t, [item.id]: value }));
  }

  protected ownTransfer(item: ReviewItem): void {
    if (!item.transactionId) return;
    const target = this.target(item);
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

  private act(request: { subscribe: (o: { next: () => void; error: (e: unknown) => void }) => unknown }, reloadAccounts: boolean): void {
    this.busy.set(true);
    this.error.set(null);
    request.subscribe({
      next: () => {
        this.busy.set(false);
        if (reloadAccounts) this.api.listAccounts().subscribe((a) => this.accounts.set(a));
        this.reload();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }
}
