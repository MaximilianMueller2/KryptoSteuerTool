import { DestroyRef, Signal, inject, signal } from '@angular/core';
import { RiskApi, RiskView } from '../../core/api/risk-api';
import { remembered } from '../../core/live/remembered';

/** So oft fragt die Seite nach, solange Daten laden oder die KI arbeitet. */
export const RISK_MS = 5_000;

export interface RiskFeed { view: Signal<RiskView | null>; failed: Signal<boolean>; load: () => void }

/** Stand des Barometers. Zeigt sofort den letzten und fragt beim Öffnen, ob eine gewünschte wöchentliche Prüfung fällig ist. */
export function riskFeed(): RiskFeed {
  const api = inject(RiskApi);
  const view = remembered<RiskView>('risk');
  const failed = signal(false);
  let timer: ReturnType<typeof setTimeout> | undefined;
  let alive = true;
  const load = () => {
    clearTimeout(timer);
    api.view().subscribe({
      next: (v) => {
        if (!alive) return;
        view.set(v);
        failed.set(false);
        if (v.refreshing || v.ai.running) timer = setTimeout(load, RISK_MS);
      },
      error: () => {
        if (!alive) return;
        failed.set(true);
        // Eine laufende Prüfung geht im Backend weiter.
        if (view()?.ai.running) timer = setTimeout(load, RISK_MS);
      },
    });
  };
  inject(DestroyRef).onDestroy(() => {
    alive = false;
    clearTimeout(timer);
  });
  load();
  api.renew().subscribe({ next: (r) => r.started && load(), error: () => undefined });
  return { view, failed, load };
}
