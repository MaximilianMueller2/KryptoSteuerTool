import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Params, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { WealthGroupView, WealthPosition } from '../../../core/api/wealth-api';
import { formatDay, formatEur, formatPercent } from '../../../core/charts/scales';
import { parseAmount } from '../amount';
import { METALS, classInfo, isOutdated, mergeCoins, valueOf } from '../wealth-classes';

const quantityFormat = new Intl.NumberFormat('de-DE', { maximumSignificantDigits: 6 });
const priceFormat = new Intl.NumberFormat('de-DE', { minimumFractionDigits: 2, maximumSignificantDigits: 6 });

const gramFormat = new Intl.NumberFormat('de-DE', { style: 'currency', currency: 'EUR' });
const rateFormat = new Intl.NumberFormat('de-DE', { maximumFractionDigits: 4 });
const monthFormat = new Intl.DateTimeFormat('de-DE', { month: 'long', year: 'numeric', timeZone: 'UTC' });
const monthOf = (day: string) => monthFormat.format(new Date(`${day}T00:00:00Z`));

/** Bis zu so vielen Positionen steht die Liste offen da. */
const SHORT = 5;

/** Ein Bereich mit seinen Positionen. Eigene Einträge lassen sich ändern, bei Wertpapieren der Kurs. */
@Component({
  selector: 'ks-wealth-group',
  imports: [FormsModule, NgTemplateOutlet, RouterLink, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule],
  templateUrl: './wealth-group.html',
  styleUrl: './wealth-group.scss',
})
export class WealthGroup {
  readonly group = input.required<WealthGroupView>();
  readonly busy = input(false);
  /** Tag in Berlin, an dem das Alter eigener Angaben gemessen wird. */
  readonly today = input.required<string>();
  /** Der alte Wert stimmt noch und gilt ab heute. */
  readonly confirmed = output<WealthPosition>();
  readonly edited = output<WealthPosition>();
  readonly removed = output<WealthPosition>();
  readonly quoted = output<{ assetId: string; eurPrice: number }>();

  protected readonly eur = formatEur;
  protected readonly value = computed(() => valueOf(this.group()));
  protected readonly info = computed(() => classInfo(this.group().class));
  protected readonly quoting = signal<string | null>(null);
  protected readonly price = signal('');
  protected readonly parsedPrice = computed(() => parseAmount(this.price()));

  private readonly rows = computed(() => {
    const positions = mergeCoins(this.group().positions);
    const values = positions.map((p) => p.valueEur ?? 0).filter((v) => v > 0);
    // Balken im Vergleich zur größten Position; bei einer einzigen sagt er nichts.
    const share = (p: WealthPosition) => (values.length > 1 && p.valueEur !== null && p.valueEur > 0 ? (p.valueEur / Math.max(...values)) * 100 : null);
    return positions.map((p) => ({ p, detail: detail(p), date: dateNote(p), old: isOutdated(p, this.today()), gain: gain(p), minor: isMinor(p), share: share(p) }));
  });
  protected readonly main = computed(() => this.rows().filter((r) => !r.minor));
  /** Centbeträge und Positionen ohne bekannte Menge, eingeklappt. */
  protected readonly minor = computed(() => this.rows().filter((r) => r.minor));

  /** Lange Listen sind zugeklappt; die Coins stehen schon oben unter „Dein Bestand heute“. */
  protected readonly short = computed(() => this.main().length <= SHORT);
  /** Was sich dahinter verbirgt, auch Unsicheres. */
  protected readonly count = computed(() => {
    const [all, doubt] = [this.rows().length, this.rows().filter((r) => r.p.uncertain).length];
    return `${all} ${all === 1 ? 'Position' : 'Positionen'}${doubt ? `, ${doubt} unsicher` : ''}`;
  });

  /** Wo man eine unsichere Stückzahl klärt: am Depot, dem Käufe fehlen. Bei Coins steht der Weg schon oben unter „Dein Bestand heute“. */
  protected fixOf(p: WealthPosition): { path: string; query: Params; label: string } | null {
    return p.class !== 'Crypto' && p.accountId ? { path: '/konten', query: { konto: p.accountId }, label: `Zum Konto ${p.account ?? ''}`.trim() } : null;
  }

  /** Die Positionen entstehen mit jedem Kurs neu, das offene Eingabefeld soll stehen bleiben. */
  protected readonly key = (p: WealthPosition): string => `${p.assetId}/${p.accountId}/${p.basis}`;

  protected startQuote(p: WealthPosition): void {
    this.price.set('');
    this.quoting.set(this.key(p));
  }

  protected submitQuote(p: WealthPosition): void {
    const eurPrice = this.parsedPrice();
    if (!eurPrice || this.busy()) return;
    this.quoted.emit({ assetId: p.assetId!, eurPrice });
    this.quoting.set(null);
  }
}

function isMinor(p: WealthPosition): boolean {
  if (p.basis === 'OpenFutures' || p.basis === 'Estimated') return false;
  return p.basis !== 'Manual' && (p.quantity === null || (p.valueEur !== null && Math.abs(p.valueEur) < 1));
}

function detail(p: WealthPosition): string {
  if (p.basis === 'OpenFutures') return [p.quantity === null ? '' : `${quantityFormat.format(p.quantity)} ${p.coin}`, p.account].filter(Boolean).join(' · ');
  if (p.metal) {
    const m = p.metal;
    const unit = m.unit === 'Gram' ? 'g' : m.weight === 1 ? 'Unze' : 'Unzen';
    const fine = m.fineness < 990 ? `${quantityFormat.format(m.fineness)}er ` : '';
    return [`${quantityFormat.format(m.weight)} ${unit} ${fine}${METALS.find((x) => x.id === m.kind)!.label}`, p.priceEur === null ? '' : `Kurs ${gramFormat.format(p.priceEur)} je Gramm Feinmetall`].filter(Boolean).join(' · ');
  }
  if (p.loan) return `Rate ${formatEur(p.loan.payment)} im Monat · ${rateFormat.format(p.loan.rate)} % Zins`;
  const unit = p.class === 'Securities' ? 'Stück' : (p.symbol ?? '');
  const parts = [p.quantity === null ? '' : `${quantityFormat.format(p.quantity)} ${unit}`, p.priceEur === null || p.symbol === 'EUR' ? '' : `Kurs ${priceFormat.format(p.priceEur)} €`];
  // Bei eigenen Einträgen steht das Konto schon im Namen.
  if (p.basis !== 'Manual' && p.account) parts.push(p.account);
  return parts.filter(Boolean).join(' · ');
}

function dateNote(p: WealthPosition): string {
  if (p.basis === 'OpenFutures') return 'Gewinn oder Verlust laufender Positionen. Die Börse bucht ihn erst beim Schließen.';
  if (p.basis === 'Estimated') return `Geschätzt: Sparplan vom ${formatDay(p.valuedOn!)}. Stückzahl und Kurs kommen mit dem nächsten Export.`;
  if (p.class === 'Securities' && p.coin) return `Kurs geschätzt aus dem aktuellen ${p.coin}-Kurs`;
  if (p.loan) return p.valueEur === 0 ? `Abbezahlt seit ${monthOf(p.loan.paidOffOn)}` : `Abbezahlt voraussichtlich ${monthOf(p.loan.paidOffOn)}, bis dahin noch ${formatEur(p.loan.interestLeft)} Zinsen`;
  if (!p.valuedOn) return '';
  if (p.metal) return `Kurs vom ${formatDay(p.valuedOn)}`;
  return p.basis === 'Manual' ? `Wert vom ${formatDay(p.valuedOn)}` : `Kurs vom ${formatDay(p.valuedOn)}`;
}

/** Gewinn oder Verlust gegenüber dem Kaufpreis; nur wenn beides bekannt ist. */
function gain(p: WealthPosition): { text: string; up: boolean } | null {
  if (p.valueEur === null || !p.costEur || p.basis === 'Estimated') return null;
  const eur = p.valueEur - p.costEur;
  const sign = eur >= 0 ? '+' : '−';
  return { up: eur >= 0, text: `${sign}${formatEur(Math.abs(eur))} (${sign}${formatPercent(Math.abs(eur / p.costEur) * 100)})` };
}
