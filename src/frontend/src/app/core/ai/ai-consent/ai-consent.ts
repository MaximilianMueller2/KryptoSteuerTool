import { Component, inject, model, signal } from '@angular/core';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatIconModule } from '@angular/material/icon';
import { errorMessage } from '../../api/ks-api';
import { MoneyAiApi, MoneyAiInput } from '../../api/money-ai-api';
import { followUp } from '../../live/follow-up';

/** Einwilligung für die eigenen Finanzen, mit allem, was hinausgeht und was hierbleibt. Das Häkchen ist nie vorbelegt. Was Google mit den Daten macht, steht dort nach seinen Bedingungen (Stand 29.12.2026): jährlich prüfen; ändert sich etwas, `MoneyAiService.Terms` erhöhen, dann stimmt der Nutzer neu zu. */
@Component({ selector: 'ks-ai-consent', imports: [MatCheckboxModule, MatIconModule], templateUrl: './ai-consent.html', styleUrl: './ai-consent.scss' })
export class AiConsentChoice {
  private readonly api = inject(MoneyAiApi);
  readonly agreed = model(false);

  /** `undefined`: noch nicht da; `null`: ohne Bankumsätze gibt es keine Zahlen. */
  protected readonly preview = signal<MoneyAiInput | null | undefined>(undefined);
  protected readonly error = signal<string | null>(null);
  private readonly take = followUp<MoneyAiInput | null>((i) => !!i?.refreshing, () => this.api.input(), (i) => this.preview.set(i));

  /** Erst beim Aufklappen; das Ansehen sendet nichts. */
  protected show(open: boolean): void {
    if (open && this.preview() === undefined) this.api.input().subscribe({ next: this.take, error: (e: unknown) => this.error.set(errorMessage(e)) });
  }
}
