import { DatePipe } from '@angular/common';
import { Component, computed, inject, input, output } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { catchError, of } from 'rxjs';
import { AiApi } from '../../../core/api/ai-api';
import { TONES } from '../market-readings';

/** So lange gelten Ereignisse aus der letzten Analyse noch als aktuell. */
const DAYS = 14;

/** Ereignisse eines einzelnen Coins, die die KI bei ihrer letzten Analyse gefunden hat. Reiner Hinweis, nicht in den Spannen. */
@Component({ selector: 'ks-coin-notes', imports: [DatePipe, MatButtonModule, MatIconModule], templateUrl: './coin-notes.html', styleUrl: './coin-notes.scss' })
export class CoinNotes {
  readonly symbol = input.required<string>();
  readonly name = input.required<string>();
  /** Jemand möchte die KI einrichten oder starten. */
  readonly setup = output();

  private readonly ai = toSignal(inject(AiApi).view().pipe(catchError(() => of(null))));
  protected readonly connected = computed(() => this.ai()?.providers.some((p) => p.hasKey) ?? false);
  protected readonly loaded = computed(() => !!this.ai());
  protected readonly latest = computed(() => {
    const a = this.ai()?.analyses[0];
    return a?.report.coins && Date.now() - Date.parse(a.createdAtUtc) < DAYS * 86_400_000 ? a : null;
  });
  protected readonly notes = computed(() => (this.latest()?.report.coins ?? []).filter((c) => c.symbol === this.symbol()).map((c) => ({ ...c, ...TONES[c.effect], host: new URL(c.url).hostname.replace(/^www\./, '') })));
}
