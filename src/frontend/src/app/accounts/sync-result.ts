import { Component, computed, input, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ExchangeSyncResult } from '../api/models';

/** So viele Coins zeigt die Tabelle, bevor der Rest eingeklappt wird. */
const VISIBLE = 5;

/** Ergebnis eines Börsen-Abgleichs: was neu ist und ob der Bestand bei der Börse zu den gespeicherten Buchungen passt. */
@Component({
  selector: 'ks-sync-result',
  imports: [DecimalPipe, MatButtonModule, MatIconModule],
  template: `
    @let r = result();
    <div class="result" data-testid="sync-result">
      <p class="summary">
        <mat-icon class="ok">check_circle</mat-icon>
        <span>
          <strong>{{ r.import.new }}</strong> <ng-container i18n="@@sync.new"> neue Buchungen</ng-container>
          <span class="muted"> · {{ r.import.duplicates }} <ng-container i18n="@@sync.dups">schon vorhanden</ng-container></span>
          @if (r.import.needsReview > 0) {
            <span class="muted"> · {{ r.import.needsReview }} <ng-container i18n="@@sync.review">zur Prüfung</ng-container></span>
          }
        </span>
      </p>

      @if (r.failedSections.length > 0) {
        <div class="banner warn" data-testid="failed-sections">
          <mat-icon>sync_problem</mat-icon>
          <span class="grow"><ng-container i18n="@@sync.failed">Diese Bereiche konnte {{ exchange() }} nicht liefern:</ng-container> {{ r.failedSections.join(', ') }}</span>
        </div>
      }
      @for (w of r.warnings; track $index) {
        <div class="banner warn"><mat-icon>info</mat-icon><span class="grow">{{ w }}</span></div>
      }

      @if (r.balanceCheckSkipped) {
        <p class="muted">{{ r.balanceCheckSkipped }}</p>
      } @else if (rows().length === 0) {
        <p class="summary" data-testid="balanced">
          <mat-icon class="ok">check_circle</mat-icon>
          <span i18n="@@sync.balanced">Dein Bestand bei {{ exchange() }} stimmt mit der App überein.</span>
        </p>
      } @else {
        <section class="compare">
          <h4 i18n="@@sync.compareTitle">Bestand passt noch nicht ganz</h4>
          <p class="muted" data-testid="balance-reason" i18n="@@sync.compareReason">
            Bei diesen Coins hast du bei {{ exchange() }} eine andere Menge, als sich aus den gespeicherten Buchungen ergibt.
          </p>
          @if (limited()) {
            <p class="muted" data-testid="limited-reason" i18n="@@sync.compareLimited">
              Meist fehlen ältere Buchungen, weil {{ exchange() }} über die Anbindung nur die letzten 90 Tage liefert. Lade deine älteren Exporte oben hoch und
              rufe danach erneut ab.
            </p>
          }
          <div class="table-wrap">
            <table class="data" data-testid="mismatches">
              <thead>
                <tr>
                  <th i18n="@@sync.coin">Coin</th>
                  <th class="num" i18n="@@sync.atBitget">Bei {{ exchange() }}</th>
                  <th class="num" i18n="@@sync.inApp">In der App</th>
                  <th class="num" i18n="@@sync.diff">Unterschied</th>
                </tr>
              </thead>
              <tbody>
                @for (m of visible(); track m.symbol) {
                  <tr>
                    <td><strong>{{ m.symbol }}</strong></td>
                    <td class="num">{{ m.exchange | number: '1.0-8' }}</td>
                    <td class="num">{{ m.app | number: '1.0-8' }}</td>
                    <td class="num diff">
                      {{ m.amount | number: '1.0-8' }} {{ m.symbol }}
                      @if (m.missing) { <ng-container i18n="@@sync.missing">fehlen in der App</ng-container> }
                      @else { <ng-container i18n="@@sync.surplus">zu viel in der App</ng-container> }
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
          @if (visible().length < rows().length) {
            <button matButton type="button" (click)="all.set(true)" data-testid="show-all">
              <mat-icon>expand_more</mat-icon> <ng-container i18n="@@sync.showAll">Alle {{ rows().length }} Coins anzeigen</ng-container>
            </button>
          }
        </section>
      }
    </div>
  `,
  styles: `
    .result { margin-top: 16px; }
    .summary { display: flex; align-items: center; gap: 8px; margin: 0 0 8px; }
    .summary mat-icon { flex: none; }
    .ok { color: var(--ks-ok); }
    .banner { margin: 8px 0; }
    .compare { margin-top: 12px; padding: 16px; border-radius: 12px; background: var(--mat-sys-surface-container); }
    .compare h4 { font: var(--mat-sys-title-small); margin: 0 0 4px; }
    .compare > p { margin: 0 0 8px; max-width: 720px; }
    .diff { color: var(--ks-warn); }
    @media (max-width: 600px) {
      .compare { padding: 12px; }
      .compare thead { display: none; }
      .compare tr { display: grid; grid-template-columns: 1fr 1fr; padding: 8px 0; border-bottom: 1px solid var(--mat-sys-outline-variant); }
      .compare td { border: 0; padding: 2px 0; text-align: left; white-space: normal; }
      .compare td:nth-child(1), .compare td:nth-child(4) { grid-column: 1 / -1; }
      .compare td:nth-child(2)::before { content: 'Bei der Börse '; color: var(--mat-sys-on-surface-variant); display: block; }
      .compare td:nth-child(3)::before { content: 'In der App '; color: var(--mat-sys-on-surface-variant); display: block; }
    }
  `,
})
export class SyncResult {
  readonly result = input.required<ExchangeSyncResult>();
  /** Anzeigename der Börse. */
  readonly exchange = input('Bitget');
  /** Ob die API nur die letzten 90 Tage liefert (Bitget); dann fehlen meist ältere Buchungen. */
  readonly limited = input(true);

  protected readonly all = signal(false);

  /** Fehlende und überzählige Mengen als positive Zahl mit Klartext statt Vorzeichen, alphabetisch nach Coin. */
  protected readonly rows = computed(() =>
    this.result()
      .balanceMismatches.map((m) => ({
        symbol: m.symbol, exchange: m.exchangeBalance, app: m.computedHolding, missing: m.difference > 0, amount: Math.abs(m.difference),
      }))
      .sort((a, b) => a.symbol.localeCompare(b.symbol, 'de')),
  );

  protected readonly visible = computed(() => (this.all() ? this.rows() : this.rows().slice(0, VISIBLE)));
}
