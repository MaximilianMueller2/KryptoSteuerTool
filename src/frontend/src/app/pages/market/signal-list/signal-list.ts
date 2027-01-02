import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { MarketSignal } from '../../../core/api/market-api';
import { ToneScale } from '../tone-scale/tone-scale';
import { knownName, plainName } from '../plain-names';
import { TONES, contradicts, evidenceText, toneOf } from '../market-readings';

/** Aussagen eines Bereichs: übliche Lesart, was gerade gilt, und aufklappbar, warum und was die Geschichte sagt. */
@Component({
  selector: 'ks-signal-list',
  imports: [MatIconModule, ToneScale],
  templateUrl: './signal-list.html',
  styleUrl: './signal-list.scss',
})
export class SignalList {
  readonly signals = input.required<MarketSignal[]>();

  protected readonly rows = computed(() => this.signals().map((s) => {
    const tone = toneOf(s.tone);
    return { ...s, name: plainName(s), known: knownName(s), toneName: tone, ...TONES[tone], history: s.evidence ? evidenceText(s.evidence) : null, against: contradicts(s) };
  }));
}
