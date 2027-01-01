import { DatePipe } from '@angular/common';
import { Component, Injector, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { AccessGuide } from '../../../core/access/access-guide';
import { showAccess } from '../../../core/access/show-access';
import { FRED, FredApi } from '../../../core/api/fred-api';
import { MarketSource } from '../../../core/api/market-api';

/** Hinweis, wenn die Daten der US-Notenbank ausbleiben, samt Weg zum kostenlosen Schlüssel. Der vorgeschriebene Hinweis von FRED steht am Fuß der Seite (`MarketFoot`). */
@Component({
  selector: 'ks-fred-access',
  imports: [DatePipe, MatButtonModule, MatIconModule],
  templateUrl: './fred-access.html',
  styleUrl: './fred-access.scss',
})
export class FredAccess {
  private readonly api = inject(FredApi);
  private readonly injector = inject(Injector);

  readonly sources = input.required<MarketSource[]>();
  /** Neuer Schlüssel gespeichert oder gelöscht: Daten neu laden. */
  readonly changed = output<void>();

  protected readonly used = computed(() => this.sources().some((s) => s.provider === FRED));
  protected readonly failing = computed(() => this.sources().some((s) => s.provider === FRED && s.error));
  protected readonly status = this.api.state;
  /** Gerade gespeichert: Bis die Daten da sind, soll die alte Störung nicht weiter dastehen. */
  protected readonly saved = signal(false);

  private readonly guide: AccessGuide = {
    name: 'Daten der US-Notenbank',
    get: {
      heading: 'Kostenlosen Schlüssel holen',
      lead: 'Zinsen, Inflation und Arbeitsmarkt kommen von FRED, der Datenbank der US-Notenbank in St. Louis. Ohne Anmeldung bremst sie Programme aus, mit eigenem Schlüssel nicht.',
      todo: ['Öffne die Seite von FRED und lege ein kostenloses Konto an oder melde dich an.', 'Fordere unter „API Keys“ einen Schlüssel an. Als Zweck genügt ein Satz, zum Beispiel „Personal charts at home“.', 'Kopiere ihn. Im nächsten Schritt fügst du ihn ein.'],
      site: { url: 'https://fredaccount.stlouisfed.org/apikeys', label: 'Seite von FRED öffnen' },
      facts: [],
    },
    enter: { heading: 'Schlüssel hier einfügen', lead: '', label: 'Schlüssel', type: 'password', facts: ['Der Schlüssel liegt nur verschlüsselt auf deinem Rechner und geht nur an FRED.'] },
    save: (key) => this.api.saveKey(key),
    done: { heading: 'Der Zugang steht', lead: 'Die App lädt die Daten jetzt nach und hält sie von selbst aktuell.' },
  };

  constructor() {
    effect(() => {
      this.sources();
      if (this.used()) untracked(() => this.load());
    });
  }

  protected setUp(): void {
    void showAccess(this.injector, this.guide, () => {
      this.saved.set(true);
      this.load();
      this.changed.emit();
    });
  }

  private load(): void {
    this.api.status().subscribe({ error: () => undefined });
  }
}
