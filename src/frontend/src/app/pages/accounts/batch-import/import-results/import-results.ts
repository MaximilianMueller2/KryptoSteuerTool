import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { BatchFileResult } from '../../../../core/api/models';

/** Ergebnis der Prüfung je Datei: neue Buchungen, Probleme und zusammengefasst, was nicht gebraucht wird. */
@Component({
  selector: 'ks-import-results',
  imports: [MatIconModule],
  templateUrl: './import-results.html',
  styleUrl: './import-results.scss',
})
export class ImportResults {
  readonly results = input.required<BatchFileResult[]>();

  /** Dateien mit Vorschau, solche mit neuen Buchungen zuerst. */
  protected readonly imports = computed(() =>
    this.results().filter((r) => r.run).sort((a, b) => Math.sign(b.run!.report.new) - Math.sign(a.run!.report.new)));
  protected readonly problems = computed(() => this.results().filter((r) => !r.run && r.error));
  /** Bewusst übersprungene Dateien (leer, doppelt, nur Übersicht), nach Grund zusammengefasst. */
  protected readonly skipped = computed(() => {
    const groups = new Map<string, string[]>();
    for (const r of this.results()) {
      if (r.run || r.error || !r.skipped) continue;
      groups.set(r.skipped, [...(groups.get(r.skipped) ?? []), this.shortName(r.fileName)]);
    }
    return [...groups].map(([reason, names]) => ({ reason, names }));
  });
  protected readonly skippedText = computed(() => {
    const count = this.skipped().reduce((sum, g) => sum + g.names.length, 0);
    return count === 1
      ? '1 weitere Datei wird nicht gebraucht (leer, doppelt oder nur eine Übersicht)'
      : `${count} weitere Dateien werden nicht gebraucht (leer, doppelt oder nur eine Übersicht)`;
  });

  /** Dateiname ohne Pfad und ohne den Anhang aus Kundennummer und Zeitstempel, den Bitget ergänzt; der volle Pfad steht im Tooltip. */
  protected shortName(path: string): string {
    const name = path.split('/').pop() || path;
    return name.replace(/[ _]\d{6,}-\d{4}-\d{2}-\d{2}[ _][\d:._]+(?=\.csv$)/i, '');
  }

  protected newText(r: BatchFileResult): string {
    const fresh = r.run!.report.new;
    if (fresh === 0) return r.run!.report.errors.length > 0 ? 'nicht lesbar' : 'nichts Neues';
    return `${fresh.toLocaleString('de-DE')} neue ${fresh === 1 ? 'Buchung' : 'Buchungen'}`;
  }

  protected detailText(r: BatchFileResult): string {
    const { periodFromUtc: from, periodToUtc: to, duplicates, needsReview } = r.run!.report;
    const day = (iso: string) => new Date(iso).toLocaleDateString('de-DE', { day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'Europe/Berlin' });
    return [
      r.account,
      from && to ? `${day(from)} – ${day(to)}` : null,
      duplicates > 0 ? `${duplicates.toLocaleString('de-DE')} schon vorhanden` : null,
      needsReview > 0 ? `${needsReview.toLocaleString('de-DE')} zu prüfen` : null,
    ].filter(Boolean).join(' · ');
  }
}
