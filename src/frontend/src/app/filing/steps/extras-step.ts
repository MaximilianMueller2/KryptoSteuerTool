import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { KsApi, errorMessage } from '../../api/ks-api';
import { OverviewStore } from '../../api/overview-store';
import { AccountStats } from '../../api/models';
import { FilingDraft } from '../filing-draft';

/** Schritt 5: Angaben, die nicht aus den Importen kommen (alle optional), und die Kennungen der Konten fürs Kontenverzeichnis. */
@Component({
  selector: 'ks-extras-step',
  imports: [FormsModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatInputModule],
  template: `
    <p class="lead" i18n="@@extrasStep.lead">Alles optional. Ohne Angabe rechnet die App mit 0 €.</p>
    <div class="fields">
      <mat-form-field>
        <mat-label i18n="@@extrasStep.loss">Verlustvortrag aus dem Vorjahr (€)</mat-label>
        <input matInput type="number" min="0" step="0.01" name="loss" [ngModel]="draft.lossCarry()" (ngModelChange)="draft.lossCarry.set($event)" data-testid="loss" />
        <mat-hint i18n="@@extrasStep.lossHint">Steht im Bescheid über die Feststellung des verbleibenden Verlustvortrags (private Veräußerungsgeschäfte).</mat-hint>
      </mat-form-field>
      <mat-form-field>
        <mat-label i18n="@@extrasStep.other">Andere private Verkäufe (€)</mat-label>
        <input matInput type="number" step="0.01" name="other" [ngModel]="draft.otherSales()" (ngModelChange)="draft.otherSales.set($event)" data-testid="other" />
        <mat-hint i18n="@@extrasStep.otherHint">Gewinn oder Verlust aus anderen Verkäufen innerhalb eines Jahres, z. B. Gold. Zählt zur Freigrenze von 1.000 €.</mat-hint>
      </mat-form-field>
      <mat-form-field>
        <mat-label i18n="@@extrasStep.expenses">Werbungskosten für Staking und Co. (€)</mat-label>
        <input matInput type="number" min="0" step="0.01" name="expenses" [ngModel]="draft.section22Expenses()" (ngModelChange)="draft.section22Expenses.set($event)" data-testid="expenses" />
        <mat-hint i18n="@@extrasStep.expensesHint">Kosten, die direkt mit Staking- oder Zinserträgen zusammenhängen.</mat-hint>
      </mat-form-field>
      <mat-checkbox name="reform" [ngModel]="draft.reform()" (ngModelChange)="draft.reform.set($event)" data-testid="reform" i18n="@@extrasStep.reform">
        Reform-Entwurf 2027 anwenden (noch nicht beschlossen, nur zur Vorschau)
      </mat-checkbox>
    </div>

    @if (accounts().length) {
      <section class="ids">
        <h3 i18n="@@extrasStep.idsTitle">Deine Konten fürs Finanzamt</h3>
        <p class="muted" i18n="@@extrasStep.idsLead">
          Das Kontenverzeichnis im Steuerreport zeigt, welche Börsen und Wallets dir gehören. Trage je Konto eine Kennung ein, z. B. die Kunden-ID (UID)
          der Börse, die Depotnummer oder die Wallet-Adresse. Die Kennung wird beim Verlassen des Feldes gespeichert.
        </p>
        @if (missing() > 0) {
          <div class="banner warn" data-testid="identifier-missing"><mat-icon>badge</mat-icon>
            <span class="grow" i18n="@@extrasStep.idsMissing">{{ missing() }} Konto/Konten ohne Kennung. Ohne Kennung kann das Finanzamt das Konto schwerer zuordnen.</span>
          </div>
        }
        @if (error(); as e) {
          <div class="banner error" role="alert" data-testid="identifier-error"><mat-icon>error</mat-icon><span class="grow">{{ e }}</span></div>
        }
        <div class="fields">
          @for (a of accounts(); track a.id) {
            <mat-form-field subscriptSizing="dynamic">
              <mat-label>{{ a.name }}</mat-label>
              <input matInput [name]="'id-' + a.id" [ngModel]="a.identifier ?? ''" #field (blur)="saveIdentifier(a, field.value)"
                [attr.data-testid]="'identifier-' + a.name" placeholder="Kunden-ID, Depotnummer oder Wallet-Adresse" i18n-placeholder="@@extrasStep.idsPlaceholder" />
              @if (saved().includes(a.id)) {
                <mat-icon matSuffix class="ok" [attr.data-testid]="'identifier-saved-' + a.name">check_circle</mat-icon>
              }
            </mat-form-field>
          }
        </div>
      </section>
    }
  `,
  styles: `
    .lead { margin: 0 0 16px; }
    .fields { display: grid; gap: 20px; max-width: 640px; }
    .ids { margin-top: 32px; }
    .ids h3 { font: var(--mat-sys-title-small); margin: 0 0 4px; }
    .ids p { margin: 0 0 12px; max-width: 640px; }
    .ids .banner { margin-bottom: 12px; max-width: 640px; }
    .ok { color: #2e7d32; }
  `,
})
export class ExtrasStep {
  protected readonly draft = inject(FilingDraft);
  private readonly api = inject(KsApi);
  private readonly store = inject(OverviewStore);

  /** Konten mit Buchungen; leere Konten gehören nicht ins Kontenverzeichnis. */
  protected readonly accounts = computed<AccountStats[]>(() => (this.store.overview()?.accountStats ?? []).filter((a) => a.transactions > 0));
  protected readonly missing = computed(() => this.accounts().filter((a) => !a.identifier?.trim()).length);
  protected readonly saved = signal<string[]>([]);
  protected readonly error = signal<string | null>(null);

  protected saveIdentifier(account: AccountStats, value: string): void {
    const identifier = value.trim();
    if (identifier === (account.identifier ?? '').trim()) return;
    this.error.set(null);
    this.api.updateAccount(account.id, { identifier }).subscribe({
      next: () => {
        this.saved.update((ids) => [...ids.filter((id) => id !== account.id), account.id]);
        this.store.refresh();
      },
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }
}
