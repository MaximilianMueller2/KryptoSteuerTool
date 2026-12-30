import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { Alert } from '../../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../../core/api/ks-api';
import { OverviewStore } from '../../../../core/stores/overview-store';
import { AccountStats } from '../../../../core/api/models';
import { providerOf } from '../../../accounts/account-catalog';
import { FilingDraft } from '../../filing-draft';

/** Schritt 3: Angaben, die nicht aus den Importen kommen (alle optional), und fehlende Kennungen fürs Kontenverzeichnis. */
@Component({
  selector: 'ks-extras-step',
  imports: [Alert, DecimalPipe, FormsModule, MatButtonModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatInputModule],
  templateUrl: './extras-step.html',
  styleUrl: './extras-step.scss',
})
export class ExtrasStep {
  protected readonly draft = inject(FilingDraft);
  private readonly api = inject(KsApi);
  private readonly store = inject(OverviewStore);

  protected readonly saved = signal<string[]>([]);
  /** Konten mit Buchungen, denen die Kennung fehlt; gerade ausgefüllte bleiben stehen. */
  protected readonly accounts = computed<AccountStats[]>(() =>
    (this.store.overview()?.accountStats ?? []).filter((a) => a.transactions > 0 && (!a.identifier?.trim() || this.saved().includes(a.id))));
  protected readonly error = signal<string | null>(null);
  protected readonly auto = this.draft.lossCarryAuto;

  /** Seltenes steht zugeklappt, außer es zählt: ein Verlust, ein Betrag oder ein vom Bescheid abweichender Wert. */
  private readonly rare = computed(() => {
    const d = this.draft;
    return [d.lossCarry(), d.otherSales(), d.section22Expenses(), this.auto()?.carryInEur].some((v) => !!Number(v)) || d.reform();
  });

  /** Einmal offen bleibt offen, damit sich beim Leeren eines Feldes nichts schließt. */
  protected readonly opened = signal(false);

  constructor() {
    effect(() => {
      if (this.rare()) this.opened.set(true);
    });

    // Bei jedem Wechsel von Jahr oder Regelsatz neu berechnen; ein von Hand eingetragener Wert bleibt stehen.
    effect(() => {
      const accountIds = this.draft.accountIds();
      const request = { year: this.draft.year(), applyReform2027: this.draft.request().applyReform2027, ...(accountIds ? { accountIds } : {}) };
      untracked(() =>
        this.api.lossCarry(request).subscribe({
          next: (r) => {
            if (r.year !== this.draft.year()) return;
            this.auto.set(r);
            if (!this.draft.lossCarryEdited()) this.draft.applyLossCarry();
          },
          error: () => this.auto.set(null),
        }),
      );
    });
  }

  protected identifierLabel(a: AccountStats): string {
    return providerOf(a.platform, a.type).identifierLabel;
  }

  protected editLoss(value: number): void {
    this.draft.lossCarry.set(value);
    this.draft.lossCarryEdited.set(true);
  }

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
