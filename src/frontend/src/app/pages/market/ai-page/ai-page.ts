import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Observable } from 'rxjs';
import { AiAnalysis, AiApi, AiInput, AiView } from '../../../core/api/ai-api';
import { errorMessage } from '../../../core/api/ks-api';
import { AiKey } from '../ai-key/ai-key';
import { AiReport } from '../ai-report/ai-report';
import { record } from '../ai-readings';
import { MarketTabs } from '../market-tabs/market-tabs';

/** So oft fragt die Seite nach, solange eine Analyse läuft. */
const POLL_MS = 5_000;

/** KI-Analyse: läuft nur auf Knopfdruck, zeigt vorher, was gesendet wird, und nachher, was es gekostet hat. */
@Component({
  selector: 'ks-ai-page',
  imports: [AiKey, AiReport, DatePipe, MarketTabs, MatButtonModule, MatIconModule, MatProgressBarModule],
  templateUrl: './ai-page.html',
  styleUrl: './ai-page.scss',
})
export class AiPage implements OnInit {
  private readonly api = inject(AiApi);
  private timer: ReturnType<typeof setTimeout> | undefined;

  protected readonly view = signal<AiView | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly input = signal<AiInput | null>(null);
  protected readonly latest = computed(() => this.view()?.analyses[0] ?? null);
  protected readonly older = computed(() => this.view()?.analyses.slice(1) ?? []);
  protected readonly record = computed(() => record(this.view()?.analyses ?? []));

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    clearTimeout(this.timer);
    this.api.view().subscribe({
      next: (v) => {
        this.view.set(v);
        this.error.set(null);
        if (v.running) this.timer = setTimeout(() => this.load(), POLL_MS);
      },
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        // Eine laufende Analyse geht im Backend weiter.
        if (this.view()?.running) this.timer = setTimeout(() => this.load(), POLL_MS);
      },
    });
  }

  protected start(): void {
    this.run(this.api.start());
  }

  protected showInput(open: boolean): void {
    if (open && !this.input()) this.api.input().subscribe({ next: (i) => this.input.set(i), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }

  protected removeKey(): void {
    if (confirm('Schlüssel entfernen? Gespeicherte Analysen bleiben. Bei Anthropic bleibt der Schlüssel gültig, bis du ihn dort löschst.')) this.run(this.api.removeKey());
  }

  protected remove(analysis: AiAnalysis): void {
    if (confirm('Diese Analyse löschen? Sie zählt dann auch nicht mehr in der Trefferquote.')) this.run(this.api.remove(analysis.id));
  }

  private run(action: Observable<unknown>): void {
    action.subscribe({ next: () => this.load(), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }
}
