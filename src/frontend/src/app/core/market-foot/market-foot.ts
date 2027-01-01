import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { FredApi } from '../api/fred-api';

/** Am Fuß jeder Marktseite: keine Empfehlung und, mit eigenem Schlüssel, der von FRED vorgeschriebene Hinweis im Wortlaut. */
@Component({ selector: 'ks-market-foot', imports: [MatButtonModule], templateUrl: './market-foot.html', styleUrl: './market-foot.scss' })
export class MarketFoot {
  private readonly api = inject(FredApi);
  protected readonly status = this.api.state;
  protected readonly busy = signal(false);

  constructor() {
    this.load();
  }

  protected remove(): void {
    if (!confirm('Schlüssel für FRED entfernen? Danach lädt die App diese Daten nur noch eingeschränkt.')) return;
    this.busy.set(true);
    const done = () => { this.busy.set(false); this.load(); };
    this.api.removeKey().subscribe({ next: done, error: done });
  }

  private load(): void {
    this.api.status().subscribe({ error: () => undefined });
  }
}
