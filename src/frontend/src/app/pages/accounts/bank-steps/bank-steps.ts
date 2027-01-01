import { Component, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';

/** Übersicht der eigenen Anwendungen bei Enable Banking; dort steht „Link accounts“. */
export const LINK_URL = 'https://enablebanking.com/cp/applications';

/**
 * Die zwei Schritte bis zum verbundenen Konto. Enable Banking gibt ohne eigenen Vertrag nur Konten heraus, die dort einmal für die Anwendung freigegeben sind.
 * Eine Schnittstelle dafür gibt es nicht, und die Anmeldung aus der App heraus ersetzt die Freigabe nicht, obwohl beides gleich aussieht.
 */
@Component({
  selector: 'ks-bank-steps',
  imports: [MatButtonModule, MatIconModule],
  templateUrl: './bank-steps.html',
  styleUrl: './bank-steps.scss',
})
export class BankSteps {
  readonly bank = input.required<string>();
  /** Die letzte Anmeldung brachte kein Konto, weil Schritt 1 fehlt. */
  readonly unlinked = input(false);
  /** Der Browser kommt über `https://localhost` zurück und warnt dabei beim ersten Mal. */
  readonly warns = input(false);
  readonly busy = input(false);
  readonly login = output<void>();

  protected readonly linkUrl = LINK_URL;
}
