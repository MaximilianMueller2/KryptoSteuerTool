import { Component, computed, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatRadioModule } from '@angular/material/radio';
import { MatSelectModule } from '@angular/material/select';
import { SecurityAction, SecurityAnswer, SecurityDepot, SecurityKind, SecurityPaper, SecurityQuestionView, SecurityValue, StatedPurchase } from '../../../core/api/securities-api';
import { parseAmount } from '../../wealth/amount';
import { ACTIONS, KINDS, kindsOf, wording } from '../securities-view';

interface PurchaseDraft { on: string; quantity: string; cost: string }
const EMPTY: PurchaseDraft = { on: '', quantity: '', cost: '' };

/** Eine offene Frage mit genau den Feldern, die ihre Antwort braucht. Eingaben bleiben, bis sie gespeichert sind. */
@Component({
  selector: 'ks-security-question',
  imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatRadioModule, MatSelectModule],
  templateUrl: './security-question.html',
  styleUrl: './security-question.scss',
})
export class SecurityQuestionForm {
  readonly item = input.required<SecurityQuestionView>();
  readonly papers = input.required<SecurityPaper[]>();
  readonly depots = input.required<Pick<SecurityDepot, 'accountId' | 'account'>[]>();
  readonly busy = input(false);
  readonly answered = output<SecurityAnswer>();

  protected readonly KINDS = KINDS;
  protected readonly ACTIONS = ACTIONS;
  protected readonly q = computed(() => this.item().question);
  protected readonly text = computed(() => wording(this.item()));
  protected readonly kinds = computed(() => kindsOf(this.papers().find((p) => p.id === this.q().assetId)));
  protected readonly others = computed(() => this.papers().filter((p) => p.id !== this.q().assetId));
  protected readonly otherDepots = computed(() => this.depots().filter((d) => d.accountId !== this.q().accountId));
  /** Umzug und Umtausch gehen nur, wenn es ein zweites Depot oder Papier gibt. */
  protected readonly options = computed(() => this.q().options.filter((o) => (o !== 'FromOwnAccount' || this.otherDepots().length > 0) && (o !== 'Exchange' || this.others().length > 0)));

  protected readonly kind = signal<SecurityKind | null>(null);
  protected readonly action = signal<SecurityAction | null>(null);
  protected readonly amount = signal('');
  protected readonly quantity = signal('');
  protected readonly otherAsset = signal<string | null>(null);
  protected readonly otherAccount = signal<string | null>(null);
  protected readonly byPrice = signal(true);
  protected readonly start = signal('');
  protected readonly end = signal('');
  protected readonly purchases = signal<PurchaseDraft[]>([EMPTY]);

  /** Betrag, den die gewählte Antwort braucht; steht er schon in der Buchung, fragt die Seite nicht danach. */
  protected readonly amountLabel = computed(() => {
    const q = this.q();
    if (q.type === 'Booking') return q.amountEur === null ? 'Betrag laut Abrechnung' : null;
    switch (this.action()) {
      case 'Allotment': return 'Kaufpreis laut Abrechnung, sonst 0';
      case 'Income': return q.amountEur === null ? 'Wert laut Abrechnung' : null;
      case 'Redemption': return q.amountEur === null ? 'Ausgezahlt' : null;
      default: return null;
    }
  });
  protected readonly quantityLabel = computed(() =>
    this.action() === 'Exchange' ? 'Wie viele Stücke des alten Papiers?' : this.action() === 'Redemption' && this.q().quantity === null ? 'Wie viele Stücke?' : null);

  /** `null`, solange etwas fehlt. */
  protected readonly value = computed<SecurityValue | null>(() => {
    const [amount, quantity] = [parseAmount(this.amount()), parseAmount(this.quantity())];
    switch (this.q().type) {
      case 'Kind': { const kind = this.kind(); return kind && { kind }; }
      case 'Action': {
        const action = this.action();
        if (!action || (this.amountLabel() && amount === null) || (this.quantityLabel() && !quantity)) return null;
        if ((action === 'Exchange' && !this.otherAsset()) || (action === 'FromOwnAccount' && !this.otherAccount())) return null;
        return {
          action, ...(this.amountLabel() && { amountEur: amount! }), ...(this.quantityLabel() && { quantity: quantity! }),
          ...(action === 'Exchange' && { otherAssetId: this.otherAsset()! }), ...(action === 'FromOwnAccount' && { otherAccountId: this.otherAccount()! }),
        };
      }
      case 'Booking': return !this.amountLabel() ? { action: 'NoEffect' } : amount ? { action: 'NoEffect', amountEur: amount } : null;
      case 'Purchase': {
        const list = this.purchases().map((p): StatedPurchase | null => {
          const [count, cost] = [parseAmount(p.quantity), parseAmount(p.cost)];
          return p.on && count && cost !== null ? { on: p.on, quantity: count, costEur: cost } : null;
        });
        return list.every((p) => p !== null) ? { purchases: list } : null;
      }
      case 'FundPrice': {
        if (!this.byPrice()) return amount === null ? null : { amountEur: amount };
        const [start, end] = [parseAmount(this.start()), parseAmount(this.end())];
        return start && end ? { start, end } : null;
      }
      default: return null;
    }
  });

  protected set(index: number, change: Partial<PurchaseDraft>): void {
    this.purchases.update((l) => l.map((p, i) => (i === index ? { ...p, ...change } : p)));
  }

  protected add(): void { this.purchases.update((l) => [...l, EMPTY]); }
  protected remove(index: number): void { this.purchases.update((l) => l.filter((_, i) => i !== index)); }

  protected save(): void {
    const value = this.value();
    if (!value) return;
    const q = this.q();
    // Der Kurs eines Fonds gilt für alle Depots, der Betrag der Abrechnung nur für dieses.
    this.answered.emit({ type: q.type, assetId: q.assetId, accountId: q.type === 'FundPrice' && this.byPrice() ? null : q.accountId, transactionId: q.transactionId, year: q.year, value });
  }
}
