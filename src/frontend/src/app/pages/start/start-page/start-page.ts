import { Component, computed, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { KsApi } from '../../../core/api/ks-api';
import { MarketApi, WorldsView } from '../../../core/api/market-api';
import { FilingListItem, ProfileOverview } from '../../../core/api/models';
import { WealthApi, WealthView } from '../../../core/api/wealth-api';
import { formatEur } from '../../../core/charts/scales';
import { poll } from '../../../core/live/poll';
import { remembered } from '../../../core/live/remembered';
import { NAV_AREAS, NavArea, linkOf } from '../../../core/navigation/areas';
import { SearchButton } from '../../../core/search/search-button/search-button';
import { OverviewStore } from '../../../core/stores/overview-store';
import { TONES, verdict } from '../../market/market-readings';
import { worldDef } from '../../market/worlds';
import { taxSteps } from '../../tax-overview/tax-steps';

/** Solange im Hintergrund Marktdaten laden, fragt die Seite so oft nach. */
const WORLDS_MS = 5_000;

/** Startseite: je Bereich eine Frage, die er beantwortet, und der Stand, soweit bekannt. Oben der nächste sinnvolle Schritt. */
@Component({
  selector: 'ks-start-page',
  imports: [MatButtonModule, MatIconModule, RouterLink, SearchButton],
  templateUrl: './start-page.html',
  styleUrl: './start-page.scss',
})
export class StartPage {
  private readonly api = inject(KsApi);
  private readonly store = inject(OverviewStore);
  private readonly market = inject(MarketApi);

  private readonly filings = remembered<FilingListItem[]>('filings');
  private readonly profiles = remembered<ProfileOverview>('tax-profiles');
  private readonly wealth = remembered<WealthView>('wealth');
  protected readonly worlds = remembered<WorldsView>('worlds');

  /** Abgegeben wird meist für das letzte abgeschlossene Jahr. */
  private readonly year = new Date().getFullYear() - 1;
  private readonly steps = computed(() => {
    const [overview, filings, profiles] = [this.store.overview(), this.filings(), this.profiles()];
    return overview && filings && profiles ? taxSteps(this.year, overview, filings, profiles) : null;
  });
  protected readonly fresh = computed(() => this.store.overview()?.transactions === 0);
  protected readonly next = computed(() => {
    const step = this.steps()?.find((s) => !s.done);
    if (!step) return null;
    return this.fresh() ? { ...step, title: 'Lade zuerst deine Daten hoch', text: 'Daraus entstehen Steuer und Vermögen von selbst. Den Markt kannst du auch ohne eigene Daten ansehen.', state: '' } : { ...step, title: `${step.title} (Steuerjahr ${this.year})` };
  });

  protected readonly own = computed(() => this.cards('own'));
  protected readonly foreign = this.cards('market');
  protected readonly marks = computed(() => (this.worlds()?.worlds ?? []).map((w) => {
    const v = w.score === null ? null : verdict(w.score);
    return { ...worldDef(w.id), word: v?.word ?? 'keine Daten', tone: v?.tone ?? 'none', mark: v ? TONES[v.tone].icon : 'more_horiz' };
  }));

  constructor() {
    this.store.refresh();
    this.api.filings().subscribe({ next: (f) => this.filings.set(f), error: () => undefined });
    this.api.taxProfiles().subscribe({ next: (p) => this.profiles.set(p), error: () => undefined });
    inject(WealthApi).view().subscribe({ next: (w) => this.wealth.set(w), error: () => undefined });
    this.market.worlds().subscribe({ next: (w) => this.worlds.set(w), error: () => undefined });
    poll(WORLDS_MS, () => (this.worlds()?.refreshing ? this.market.worlds() : null), (w) => this.worlds.set(w));
  }

  private cards(group: NavArea['group']) {
    return NAV_AREAS.filter((a) => a.group === group).flatMap((a) => (group === 'own' ? a.tabs.slice(0, 1) : a.tabs).map((t) => ({
      id: a.tabs.length > 1 && group === 'market' ? t.id : a.id, link: linkOf(t), icon: group === 'own' ? a.icon : t.icon, name: group === 'own' ? a.label : t.label,
      question: a.id === 'tax' ? 'Was muss ich versteuern?' : t.about, state: this.stateOf(a.id),
    })));
  }

  /** Stand eines Bereichs in wenigen Worten; `null`, solange er nicht bekannt ist. */
  private stateOf(id: NavArea['id']): string | null {
    const overview = this.store.overview();
    if (id === 'accounts' && overview) return overview.transactions ? `${count(overview.accounts, 'Konto', 'Konten')}, ${count(overview.transactions, 'Buchung', 'Buchungen')}` : 'Noch keine Daten';
    if (id === 'tax') {
      const steps = this.steps();
      if (!steps) return null;
      const done = steps.filter((s) => s.done).length;
      return done === steps.length ? `${this.year} ist abgegeben` : `${this.year}: ${done} von ${steps.length} Schritten erledigt`;
    }
    const wealth = this.wealth();
    if (id === 'wealth' && wealth) return wealth.groups.length ? formatEur(wealth.totalEur) : 'Noch nichts eingetragen';
    return null;
  }
}

const count = (n: number, one: string, many: string) => `${n.toLocaleString('de-DE')} ${n === 1 ? one : many}`;
