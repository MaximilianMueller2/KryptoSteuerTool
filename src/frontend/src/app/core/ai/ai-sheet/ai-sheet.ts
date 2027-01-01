import { DatePipe } from '@angular/common';
import { Component, EnvironmentInjector, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { Params, RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { Alert } from '../../alert/alert';
import { AiProvider } from '../../api/ai-api';
import { errorMessage } from '../../api/ks-api';
import { MoneyAiApi, MoneyAiView } from '../../api/money-ai-api';
import { AiConsentChoice } from '../ai-consent/ai-consent';
import { AiStore, removeQuestion } from '../ai-store';
import { setUpAi } from '../show-ai';

/** Wo die KI hilft. Neue Stellen hier eintragen, damit man sie findet. */
export const AI_USES: { title: string; about: string; link: string; query: Params }[] = [
  { title: 'Kursprognose Krypto', about: 'Sucht nach Gesetzen, Terminen und Meldungen und gleicht die Spannen für Bitcoin damit ab.', link: '/markt/krypto/prognose', query: { coin: 'BTC', ki: 'offen' } },
  { title: 'Kursprognose Aktien', about: 'Dasselbe für Aktienmärkte, etwa zu Gewinnen, Zinsen und Zöllen.', link: '/markt/aktien/prognose', query: { ki: 'offen' } },
  { title: 'Kursprognose Rohstoffe', about: 'Dasselbe für Rohstoffe, etwa zu Förderung, Lagern und Wetter.', link: '/markt/rohstoffe/prognose', query: { ki: 'offen' } },
  { title: 'Aktien-Check', about: 'Sucht zu einer einzelnen Firma nach Ausblick, Kunden, Verfahren und Zöllen und trennt Wichtiges von Nebensächlichem.', link: '/markt/aktien/check', query: {} },
  { title: 'Black-Swan-Barometer', about: 'Prüft Gefahren, die in keiner Zahlenreihe stehen.', link: '/markt/aktien/lage/black-swan', query: { ansicht: 'weltlage' } },
  { title: 'Eigene Frage im Finanzplan', about: 'Beantwortet deine eigene Finanzfrage. Nur mit deiner Einwilligung.', link: '/finanzplan', query: { ansicht: 'frage' } },
  { title: 'Unbekannte Läden zuordnen', about: 'Sagt, was hinter Läden steckt, die die App nicht kennt. Jeder wird nur einmal gefragt. Nur mit deiner Einwilligung.', link: '/finanzplan', query: { ansicht: 'ungeklaert' } },
];

/** Die eine Stelle, an der man die KI ein- und ausschaltet, samt allem, wofür die App sie nutzt. */
@Component({
  selector: 'ks-ai-sheet',
  imports: [AiConsentChoice, Alert, DatePipe, MatButtonModule, MatDialogModule, MatIconModule, RouterLink],
  templateUrl: './ai-sheet.html',
  styleUrl: './ai-sheet.scss',
})
export class AiSheet {
  protected readonly store = inject(AiStore);
  private readonly money = inject(MoneyAiApi);
  private readonly ref = inject<MatDialogRef<AiSheet>>(MatDialogRef);
  /** Der Injector der App: Der eigene ist weg, sobald das Fenster zu ist. */
  private readonly appInjector = inject(EnvironmentInjector);
  protected readonly uses = AI_USES;
  /** Einwilligung für die eigenen Finanzen; `null`, solange der Stand nicht bekannt ist. */
  protected readonly finance = signal<Pick<MoneyAiView, 'consent' | 'terms'> | null>(null);
  /** Nie vorbelegt: Einwilligen muss der Nutzer selbst. */
  protected readonly agreed = signal(false);
  /** Schlüssel eines Anbieters, den die App nicht mehr nutzt. */
  protected readonly retired = computed(() => this.store.providers()?.find((p) => p.retired && p.hasKey) ?? null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  constructor() {
    this.store.load();
    this.loadFinance();
    this.store.changed.pipe(takeUntilDestroyed()).subscribe(() => this.loadFinance());
  }

  /** Schließt dieses Fenster und führt Schritt für Schritt durch das Einschalten. */
  protected setUp(): void {
    this.ref.afterClosed().subscribe(() => void setUpAi(this.appInjector));
    this.ref.close();
  }

  protected agree(): void {
    const [known, active] = [this.finance(), this.store.active()];
    if (known && active) this.run(this.money.agree(active.id, known.terms), () => this.agreed.set(false));
  }

  protected revoke(): void {
    if (confirm('Für deine Finanzen ausschalten? Danach sendet die App davon nichts mehr. Was schon gesendet wurde, kann sie nicht zurückholen. Deine Antworten im Finanzplan bleiben, bis du sie löschst.')) this.run(this.money.revoke());
  }

  protected remove(p: AiProvider): void {
    if (confirm(removeQuestion(p.name))) this.run(this.store.remove(p.id), undefined, false);
  }

  private loadFinance(): void {
    this.money.get().subscribe({ next: (v) => this.finance.set(v), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }

  /** @param tell Offenen Seiten Bescheid sagen; der Speicher tut das für Schlüssel selbst. */
  private run(action: Observable<unknown>, done?: () => void, tell = true): void {
    this.busy.set(true);
    this.error.set(null);
    action.subscribe({
      next: () => {
        this.busy.set(false);
        done?.();
        if (tell) this.store.changed.next();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }
}
