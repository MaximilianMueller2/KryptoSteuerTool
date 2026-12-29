import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { DepotGap, DepotView, WealthApi } from '../../../core/api/wealth-api';
import { formatDay, formatEur, formatPercent } from '../../../core/charts/scales';
import { remembered } from '../../../core/live/remembered';
import { ShareBars } from '../../market/share-bars/share-bars';

const GAPS: Record<DepotGap, string> = {
  NoPrice: 'kein Kurs bekannt', Metal: 'Edelmetall, keine Firma', Coin: 'folgt einem Coin, keine Firma', Bond: 'Anleihen oder Geldmarkt', UnknownIndex: 'Index oder Gewichtung nicht erkannt', NoFile: 'Fondsdatei noch nicht geladen',
  Derivative: 'Hebelprodukt oder Derivat',
};
const FEW = 8;

/** Wie breit gestreut das Depot ist. Die Grenzen sind gesetzt, nicht gemessen. */
export const spread = (effective: number): { text: string; tone: string } =>
  effective < 20 ? { text: 'wenige Firmen bestimmen alles', tone: 'bad' } : effective < 50 ? { text: 'mittel gestreut', tone: 'mid' } : { text: 'breit gestreut', tone: 'good' };

const capital = (s: string) => s.charAt(0).toUpperCase() + s.slice(1);

/** „Was steckt wirklich in deinem Depot?“: Firmen, Länder und Branchen über alle Fonds und Aktien zusammen. */
@Component({ selector: 'ks-depot-lens', imports: [MatButtonModule, MatIconModule, RouterLink, ShareBars], templateUrl: './depot-lens.html', styleUrl: './depot-lens.scss' })
export class DepotLens {
  /** Ändert sich der Wert der Wertpapiere, wird neu gerechnet. */
  readonly stamp = input.required<number>();
  protected readonly depot = remembered<DepotView>('depot-lens');
  protected readonly failed = signal(false);
  protected readonly all = signal(false);
  protected readonly eur = formatEur;
  protected readonly percent = (v: number) => formatPercent(v);

  protected readonly spread = computed(() => spread(this.depot()?.effective ?? 0));
  protected readonly facts = computed(() => {
    const d = this.depot();
    if (!d?.firms.length) return [];
    const [firm, land, world] = [d.firms[0], d.countries[0], d.world];
    const of = (name: string) => world?.countries.find((c) => c.name === name)?.weight;
    return [
      { id: 'spread', name: 'Streuung', value: capital(this.spread().text), note: `so verteilt wie auf ${Math.round(d.effective).toLocaleString('de')} gleich große Firmen${world ? ` (Weltmarkt: ${Math.round(world.effective)})` : ''}` },
      { id: 'firm', name: 'Größte Firma', value: `${firm.name} ${formatPercent(firm.weight)}`, note: firm.via.length > 1 ? `steckt in ${firm.via.length} deiner Positionen` : '' },
      { id: 'country', name: 'Größtes Land', value: `${land.name} ${formatPercent(land.weight)}`, note: of(land.name) === undefined ? '' : `Weltmarkt: ${formatPercent(of(land.name)!)}` },
    ];
  });
  protected readonly firms = computed(() => {
    const firms = this.depot()?.firms ?? [];
    const max = firms[0]?.weight || 1;
    return firms.slice(0, this.all() ? firms.length : FEW).map((f) => ({ ...f, width: (f.weight / max) * 100 }));
  });
  protected readonly more = computed(() => (this.depot()?.firms.length ?? 0) > FEW);
  protected readonly others = computed(() => (this.depot()?.others ?? []).map((o) => ({ name: o.name, value: o.valueEur === null ? '–' : formatEur(o.valueEur), why: GAPS[o.why] })));
  protected readonly funds = computed(() => (this.depot()?.funds ?? []).map((f) => ({ ...f, day: formatDay(f.day), like: f.exact ? 'nach' : 'ungefähr nach' })));
  protected readonly similar = computed(() => (this.depot()?.funds ?? []).some((f) => !f.exact));

  constructor() {
    const api = inject(WealthApi);
    effect((onCleanup) => {
      this.stamp();
      const request = untracked(() => api.depot().subscribe({ next: (d) => { this.depot.set(d); this.failed.set(false); }, error: () => this.failed.set(true) }));
      onCleanup(() => request.unsubscribe());
    });
  }
}
