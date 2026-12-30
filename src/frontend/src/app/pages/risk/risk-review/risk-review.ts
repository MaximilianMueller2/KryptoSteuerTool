import { DatePipe, DecimalPipe, NgTemplateOutlet } from '@angular/common';
import { Component, computed, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Observable, of, switchMap } from 'rxjs';
import { Alert } from '../../../core/alert/alert';
import { AiInput, AiProviderId } from '../../../core/api/ai-api';
import { errorMessage } from '../../../core/api/ks-api';
import { RiskAi, RiskApi, RiskReview } from '../../../core/api/risk-api';
import { AiKey } from '../../../core/ai/ai-key/ai-key';
import { AiStore } from '../../../core/ai/ai-store';
import { payAgain } from '../../../core/ai/pay-again';
import { TOPICS, TRENDS, percent, reviewText, weightOf } from '../risk-readings';
import { GAUGES, GAUGE_STATES } from '../warning-readings';

/** So viele Gefahren stehen offen da, der Rest ist eingeklappt. */
const SHOWN = 5;
const ORDER = ['high', 'raised', 'calm', 'unknown'];

/** Prüfung der Weltlage durch eine KI: 15 Gefahren mit Chance und Belegen, dazu Messwerte ohne freie Reihe. Läuft auf Knopfdruck, auf Wunsch jede Woche. */
@Component({
  selector: 'ks-risk-review',
  imports: [Alert, AiKey, DatePipe, DecimalPipe, MatButtonModule, MatButtonToggleModule, MatCheckboxModule, MatIconModule, MatProgressBarModule, NgTemplateOutlet],
  templateUrl: './risk-review.html',
  styleUrl: './risk-review.scss',
})
export class RiskReviewPanel {
  private readonly api = inject(RiskApi);
  readonly ai = input.required<RiskAi>();
  /** Etwas hat sich geändert, die Seite soll neu laden. */
  readonly changed = output();

  protected readonly error = signal<string | null>(null);
  protected readonly sent = signal<AiInput | null>(null);
  /** Einrichtung geöffnet, solange noch kein Anbieter verbunden ist. */
  protected readonly setup = signal(false);
  private readonly picked = signal<AiProviderId | null>(null);

  constructor() {
    inject(AiStore).changed.pipe(takeUntilDestroyed()).subscribe(() => this.changed.emit());
  }

  protected readonly connected = computed(() => this.ai().providers.some((p) => p.hasKey));
  /** Gewählt, sonst zuletzt benutzt, sonst der erste mit Schlüssel. */
  protected readonly provider = computed(() => {
    const { providers, reviews } = this.ai();
    const last = providers.find((p) => p.id === reviews[0]?.provider);
    return providers.find((p) => p.id === this.picked()) ?? (last?.hasKey ? last : undefined) ?? providers.find((p) => p.hasKey) ?? providers[0];
  });
  protected readonly latest = computed(() => this.ai().reviews[0] ?? null);
  protected readonly state = computed(() => reviewText(this.ai().state, this.ai().weight, this.ai().endsAtUtc));
  protected readonly dangers = computed(() => {
    const all = (this.latest()?.report.scenarios ?? []).map((s) => ({ ...s, ...TOPICS[s.topic], tendency: TRENDS[s.trend], weight: weightOf(s) }));
    const top = Math.max(...all.map((s) => s.weight), 0.1);
    return all.map((s) => ({ ...s, width: (s.weight / top) * 100 }));
  });
  protected readonly biggest = computed(() => this.dangers().slice(0, SHOWN));
  protected readonly others = computed(() => this.dangers().slice(SHOWN));
  /** Auffällige zuerst; ältere Prüfungen haben keine. */
  protected readonly gauges = computed(() => (this.latest()?.report.gauges ?? []).map((g) => ({ ...g, name: GAUGES[g.id] ?? g.id, state: GAUGE_STATES[g.stress] })).sort((a, b) => ORDER.indexOf(a.stress) - ORDER.indexOf(b.stress)));
  protected readonly past = computed(() => this.ai().reviews.slice(1).map((r) => ({ ...r, ai: percent(r.chance), app: percent(r.appChance), result: r.crashed === null ? 'offen' : r.crashed ? 'Absturz kam' : 'kein Absturz' })));
  protected readonly share = percent;

  protected pick(id: AiProviderId): void {
    this.picked.set(id);
  }

  protected start(): void {
    const last = this.latest();
    if (this.ai().state === 'Active' && last?.provider === this.provider().id && !payAgain(last.createdAtUtc)) return;
    this.run(this.api.start(this.provider().id));
  }

  protected setWeekly(on: boolean): void {
    this.run(this.api.saveWeekly(on, this.provider().id).pipe(switchMap(() => (on ? this.api.renew() : of(null)))));
  }

  protected showInput(open: boolean): void {
    if (!open) this.sent.set(null);
    else this.api.input(this.provider().id).subscribe({ next: (i) => this.sent.set(i), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }

  protected remove(review: RiskReview): void {
    if (confirm('Diese Prüfung löschen? Sie zählt dann auch nicht mehr im Tacho.')) this.run(this.api.remove(review.id));
  }

  private run(action: Observable<unknown>): void {
    this.error.set(null);
    action.subscribe({ next: () => this.changed.emit(), error: (e: unknown) => this.error.set(errorMessage(e)) });
  }
}
