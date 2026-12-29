import { Component, computed, inject, input, output } from '@angular/core';
import { DecimalPipe, NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { WealthPosition, WealthView } from '../../../core/api/wealth-api';
import { formatDay, formatEur, formatPercent } from '../../../core/charts/scales';
import { FreshnessStore } from '../../../core/freshness/freshness-store';
import { ConnectionStore } from '../../../core/stores/connection-store';
import { UploadService } from '../../../core/upload/upload-service';
import { ProviderLogo } from '../../accounts/provider-logo/provider-logo';
import { Place, Step, placesOf } from './places';

/** So viele Positionen stehen je Ort da; alle zusammen zeigt die Seite weiter unten. */
const SHOWN = 8;
const STEPS: Record<Step, string> = { check: 'Abruf prüfen', upload: 'Neuen Export hochladen', connect: 'Live verbinden', start: 'Buchungen holen', review: 'Wert prüfen' };

/** Wo das Vermögen liegt: jedes Konto und jeder eigene Eintrag mit Anteil, Stand und dem nächsten Schritt. */
@Component({
  selector: 'ks-wealth-places',
  imports: [DecimalPipe, NgTemplateOutlet, RouterLink, MatButtonModule, MatIconModule, ProviderLogo],
  templateUrl: './wealth-places.html',
  styleUrl: './wealth-places.scss',
})
export class WealthPlaces {
  readonly view = input.required<WealthView>();
  /** Eigene Angabe, die der Nutzer prüfen will. */
  readonly reviewed = output<WealthPosition>();
  protected readonly upload = inject(UploadService);
  private readonly freshness = inject(FreshnessStore);
  private readonly connections = inject(ConnectionStore);

  protected readonly eur = formatEur;
  protected readonly day = formatDay;
  protected readonly steps = STEPS;
  protected readonly stepText = (p: Place) => STEPS[p.step!];
  protected readonly all = computed(() => placesOf(this.view(), this.freshness.ledger() ?? [], this.freshness.stale(), this.connections.all(), Date.parse(this.view().atUtc)));
  /** Ohne einen einzigen Knopf bliebe rechts eine leere Spalte. */
  protected readonly hasSteps = computed(() => this.all().places.some((p) => p.step));
  protected readonly liveText = computed(() => formatPercent(this.all().live, 0));

  protected shareText(p: Place): string {
    return p.share > 0 && p.share < 0.1 ? '< 0,1 %' : formatPercent(p.share, p.share < 9.95 ? 1 : 0);
  }
  protected readonly shown = (p: Place) => p.positions.slice(0, SHOWN);
  protected readonly more = (p: Place) => Math.max(0, p.positions.length - SHOWN);
}
