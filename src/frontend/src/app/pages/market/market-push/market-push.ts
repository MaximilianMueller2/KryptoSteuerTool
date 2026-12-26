import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { rxResource } from '@angular/core/rxjs-interop';
import { MarketApi } from '../../../core/api/market-api';
import { formatNumber } from '../../../core/charts/scales';

/** Ab dieser Abweichung lohnt sich ein Balken. */
const NOTABLE = 0.03;

/** Was die Marktlage für die nächsten 90 Tage hieß, wenn sie früher ähnlich war: Balken nach rechts, wenn der Kurs öfter stieg als sonst. */
@Component({
  selector: 'ks-market-push',
  imports: [RouterLink],
  templateUrl: './market-push.html',
  styleUrl: './market-push.scss',
})
export class MarketPush {
  private readonly api = inject(MarketApi);
  /** Ohne Marktdaten fehlt nur dieser Abschnitt, die Prognose steht für sich. */
  private readonly market = rxResource({ stream: () => this.api.view() });

  protected readonly rows = computed(() => {
    const signals = this.market.hasValue() ? (this.market.value()?.signals ?? []) : [];
    const found = signals.flatMap((s) => (s.evidence?.stable ? [{ id: s.id, name: s.name, push: s.evidence.upShare - s.evidence.usualShare, now: s.evidence.upShare, usual: s.evidence.usualShare, episodes: s.evidence.episodes }] : []))
      .filter((s) => Math.abs(s.push) >= NOTABLE).sort((a, b) => b.push - a.push);
    const max = Math.max(0.1, ...found.map((s) => Math.abs(s.push)));
    return found.map((s) => ({
      ...s, up: s.push > 0, width: (Math.abs(s.push) / max) * 50, text: `${s.push > 0 ? '+' : '−'}${formatNumber(Math.abs(s.push) * 100)}`,
      detail: `stieg in ${formatNumber(s.now * 100)} % statt ${formatNumber(s.usual * 100)} % der Fälle (${s.episodes} ähnliche Phasen)`,
    }));
  });
}
