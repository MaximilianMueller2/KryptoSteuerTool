import { Component, computed, inject, input, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Alert } from '../../../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../../../core/api/ks-api';
import { CoinTrail, TrailEntry } from '../../../../../core/api/models';
import { germanDay } from '../../../../../core/dates';

/** So viele Bewegungen vor dem Abgang stehen da, bevor man alle aufklappt. */
const SHOWN = 10;

const STATES: Record<TrailEntry['state'], string> = {
  Counted: 'zählt mit',
  Open: 'offen',
  Internal: 'nur umgebucht',
  Reviewed: 'geprüft, zählt nicht',
};

/** Spur fehlender Coins: Was sagen die Dateien, woher könnten sie stammen und wo lässt sich das nachsehen? Lädt erst auf Klick. */
@Component({
  selector: 'ks-coin-trail',
  imports: [Alert, DecimalPipe, MatButtonModule, MatIconModule, MatProgressBarModule],
  templateUrl: './coin-trail.html',
  styleUrl: './coin-trail.scss',
})
export class CoinTrailView {
  private readonly api = inject(KsApi);

  readonly transactionId = input.required<string>();
  readonly assetId = input.required<string>();

  protected readonly day = germanDay;
  protected readonly states = STATES;
  protected readonly open = signal(false);
  protected readonly trail = signal<CoinTrail | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly all = signal(false);
  protected readonly copied = signal(false);

  protected readonly entries = computed(() => {
    const list = this.trail()?.entries ?? [];
    return this.all() ? list : list.slice(-SHOWN);
  });

  /** Laut Datei waren genug Coins da: Es fehlt nur der Beleg für den Kauf. */
  protected readonly proven = computed(() => {
    const t = this.trail();
    return !!t && t.sourceBefore !== null && t.sourceBefore + 1e-8 >= t.needed;
  });

  /** Zeitraum, in dem man suchen muss: bis zum Abgang, bei einem eindeutigen Fund rund um dessen Tag. */
  protected readonly period = computed(() => {
    const t = this.trail();
    if (!t) return '';
    const hit = t.clues.find((c) => c.kind !== 'OtherAccountHeld' && (c.fits || t.clues.length === 1));
    if (hit) return `${hit.kind === 'BeforeExport' ? 'vor dem' : 'rund um den'} ${germanDay(hit.atUtc)}`;
    return `bis zum ${germanDay(t.atUtc)}`;
  });

  protected readonly bitget = computed(() => this.trail()?.platform.toLowerCase() === 'bitget');

  /** Bitget gibt online nur die letzten 24 Monate heraus. */
  protected readonly tooOld = computed(() => {
    const t = this.trail();
    if (!t) return false;
    const limit = new Date();
    limit.setMonth(limit.getMonth() - 24);
    return new Date(t.atUtc) < limit;
  });

  protected toggle(): void {
    this.open.update((o) => !o);
    if (!this.open() || this.trail()) return;
    this.error.set(null);
    this.api.coinTrail(this.transactionId(), this.assetId()).subscribe({
      next: (t) => this.trail.set(t),
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  /** Anfrage an den Support, englisch und ohne Kontodaten; die kennt Bitget aus der Anmeldung. */
  protected copyRequest(): void {
    const t = this.trail();
    if (!t) return;
    const until = new Date(t.atUtc).toISOString().slice(0, 10);
    const text = `Hello, I need my complete account history for my German tax return, from account opening until ${until}. `
      + 'Please send me a CSV export of all transactions older than 24 months: spot, funding account (P2P, card purchases, bank deposits), '
      + `convert, earn, deposits, withdrawals and internal transfers. I am looking in particular for how ${t.missing} ${t.symbol} entered my account. Thank you.`;
    void navigator.clipboard?.writeText(text).then(() => this.copied.set(true));
  }
}
