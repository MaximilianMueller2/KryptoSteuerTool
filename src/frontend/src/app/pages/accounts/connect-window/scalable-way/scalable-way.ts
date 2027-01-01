import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { DOCUMENT, DatePipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { errorMessage } from '../../../../core/api/ks-api';
import { ScalableStatus } from '../../../../core/api/models';
import { poll } from '../../../../core/live/poll';
import { StepFrame } from '../../../../core/steps/step-frame/step-frame';
import { SyncRuns } from '../sync-runs/sync-runs';
import { Way } from '../way';
import { SCRIPT_FILE, scriptFor } from './script-file';

/** So oft schaut das Fenster nach, ob der erste Abruf angekommen ist. */
export const WAIT_MS = 5000;

/**
 * Scalable verbinden: Eine Datei zum Doppelklicken holt das offizielle Programm des Brokers, lässt den Nutzer sich dort anmelden und reicht
 * danach stündlich den Stand weiter. Die Anmeldung sieht die App nie. Das geht nur unter Windows, weil das Programm dort läuft.
 */
@Component({
  selector: 'ks-scalable-way',
  imports: [DatePipe, MatButtonModule, MatIconModule, MatProgressBarModule, StepFrame, SyncRuns],
  templateUrl: './scalable-way.html',
  styleUrl: '../way.scss',
})
export class ScalableWay extends Way {
  private readonly document = inject(DOCUMENT);

  protected readonly status = signal<ScalableStatus | null>(null);
  protected readonly fresh = signal(false);
  protected readonly fileName = SCRIPT_FILE;
  /** Auf dem Handy oder Mac hilft die Datei nichts; dort steht, wo es weitergeht. */
  protected readonly windows = /Windows/i.test(this.document.defaultView?.navigator.userAgent ?? '');
  /** `null`: kein eigener Wunsch, dann entscheidet die Verbindung. */
  private readonly at = signal<'load' | 'run' | null>(null);

  private readonly connection = computed(() => this.connections.of(this.account().id));
  /** Jeder Abruf des Skripts ändert diesen Zeitpunkt; dann gilt auch hier ein neuer Stand. */
  private readonly syncedAt = computed(() => this.connection()?.lastSyncAtUtc);
  protected readonly view = computed(() => this.at() ?? (this.connection() ? 'connected' : 'load'));
  protected readonly heading = computed(() => {
    switch (this.view()) {
      case 'load': return this.windows ? 'Kleine Datei laden' : 'Das geht an einem Windows-Rechner';
      case 'run': return 'Datei öffnen und anmelden';
      default: return this.fresh() ? 'Scalable ist verbunden' : 'Verbindung zu Scalable';
    }
  });
  protected readonly lead = computed(() => {
    switch (this.view()) {
      case 'load': return this.windows
        ? 'Scalable gibt dein Depot nur über ein eigenes Windows-Programm heraus. Diese Datei erledigt alles damit, du meldest dich nur einmal an.'
        : 'Scalable gibt dein Depot nur über ein eigenes Windows-Programm heraus. Öffne die App einmal an dem Windows-Rechner, auf dem sie läuft; danach siehst du den Stand auch hier.';
      default: return '';
    }
  });

  constructor() {
    super();
    let known: string | null | undefined;
    effect(() => {
      const at = this.syncedAt();
      const arrived = known !== undefined && at !== known;
      known = at ?? null;
      untracked(() => {
        if (arrived && at) {
          this.at.set(null);
          this.fresh.set(true);
        }
        if (this.connection()) this.load();
        else this.status.set(null);
      });
    });
    poll(WAIT_MS, () => (this.view() === 'connected' ? null : this.api.connections()), (v) => {
      const now = v.accounts.find((a) => a.accountId === this.account().id);
      if (now && now.lastSyncAtUtc !== this.syncedAt()) this.reload();
    });
  }

  private load(): void {
    this.api.scalableStatus(this.account().id).subscribe({ next: (s) => this.status.set(s), error: (e: unknown) => this.failed.emit(errorMessage(e)) });
  }

  protected download(): void {
    const url = URL.createObjectURL(new Blob([scriptFor(this.document.location.origin, this.account().id)], { type: 'application/octet-stream' }));
    const link = this.document.createElement('a');
    link.href = url;
    link.download = SCRIPT_FILE;
    link.click();
    // Der Browser liest die Datei erst nach dem Klick.
    setTimeout(() => URL.revokeObjectURL(url), 10_000);
    this.at.set('run');
  }

  /** Scalable verlangt etwa jede Woche eine neue Anmeldung; dafür genügt dieselbe Datei. */
  protected again(): void {
    this.at.set('load');
  }

  protected previous(): void {
    if (this.at() === 'run') this.at.set('load');
    else if (this.connection()) this.at.set(null);
    else this.back.emit();
  }

  protected remove(): void {
    if (!confirm('Verbindung zu Scalable trennen? Deine Buchungen bleiben erhalten. Den stündlichen Abruf beendet dein Windows-Rechner danach von selbst.')) return;
    this.run(this.api.deleteCredentials(this.account().id, 'scalable'), () => {
      this.fresh.set(false);
      this.reload();
    });
  }
}
