import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { Params, RouterLink } from '@angular/router';
import { Alert } from '../../alert/alert';
import { AiProvider, AiProviderId } from '../../api/ai-api';
import { errorMessage } from '../../api/ks-api';
import { AiKey } from '../ai-key/ai-key';
import { AiStore, removeQuestion } from '../ai-store';

/** Wo die KI hilft. Neue Stellen hier eintragen, damit man sie findet. */
export const AI_USES: { title: string; about: string; link: string; query: Params }[] = [
  { title: 'Kursprognose Krypto', about: 'Sucht nach Gesetzen, Terminen und Meldungen und gleicht die Spannen für Bitcoin damit ab.', link: '/markt/krypto/prognose', query: { coin: 'BTC', ki: 'offen' } },
  { title: 'Kursprognose Aktien', about: 'Dasselbe für Aktienmärkte, etwa zu Gewinnen, Zinsen und Zöllen.', link: '/markt/aktien/prognose', query: { ki: 'offen' } },
  { title: 'Kursprognose Rohstoffe', about: 'Dasselbe für Rohstoffe, etwa zu Förderung, Lagern und Wetter.', link: '/markt/rohstoffe/prognose', query: { ki: 'offen' } },
  { title: 'Aktien-Check', about: 'Sucht zu einer einzelnen Firma nach Ausblick, Kunden, Verfahren und Zöllen und trennt Wichtiges von Nebensächlichem.', link: '/markt/aktien/check', query: {} },
  { title: 'Black-Swan-Barometer', about: 'Prüft Gefahren, die in keiner Zahlenreihe stehen.', link: '/markt/aktien/lage/black-swan', query: { ansicht: 'weltlage' } },
  { title: 'KI fragen im Finanzplan', about: 'Beantwortet deine eigene Finanzfrage. Ausgeschaltet, bis du dort ausdrücklich zustimmst.', link: '/finanzplan', query: { ansicht: 'frage' } },
];

/** Die eine Stelle, an der man eine KI verbindet oder trennt, samt allem, wofür die App sie nutzt. */
@Component({ selector: 'ks-ai-sheet', imports: [AiKey, Alert, MatButtonModule, MatDialogModule, MatIconModule, RouterLink], templateUrl: './ai-sheet.html', styleUrl: './ai-sheet.scss' })
export class AiSheet {
  protected readonly store = inject(AiStore);
  protected readonly uses = AI_USES;
  /** Anbieter, dessen Schlüssel gerade eingetragen wird. */
  protected readonly adding = signal<AiProviderId | null>(null);
  protected readonly error = signal<string | null>(null);

  constructor() {
    this.store.load();
  }

  protected remove(p: AiProvider): void {
    if (confirm(removeQuestion(p.name))) this.store.remove(p.id).subscribe({ error: (e: unknown) => this.error.set(errorMessage(e)) });
  }
}
