import { Component, computed, input, output } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { OtherIncomeKind, ReturnArea } from '../../../../core/api/models';

interface Tile {
  id: string;
  title: string;
  icon: string;
  text: string;
  area?: ReturnArea;
  kind?: OtherIncomeKind;
  selected: boolean;
}

const TILES: Omit<Tile, 'selected'>[] = [
  { id: 'job', area: 'Employment', title: 'Lohn oder Gehalt', icon: 'work', text: 'Angestellt, Ausbildung, Werkstudent' },
  { id: 'securities', area: 'Securities', title: 'Zinsen, Aktien, ETF', icon: 'show_chart', text: 'Auch Dividenden und Fonds' },
  { id: 'crypto', area: 'CryptoSpot', title: 'Coins gekauft oder verkauft', icon: 'currency_bitcoin', text: 'Auch getauscht oder damit bezahlt' },
  { id: 'staking', area: 'CryptoIncome', title: 'Staking, Lending, Boni', icon: 'savings', text: 'Coins, die du bekommen hast' },
  { id: 'futures', area: 'Futures', title: 'Krypto-Futures', icon: 'candlestick_chart', text: 'Handel mit Hebel' },
  { id: 'minijob', kind: 'Minijob', title: 'Minijob', icon: 'schedule', text: 'Bis zur Minijob-Grenze' },
  { id: 'pension', kind: 'Pension', title: 'Rente', icon: 'elderly', text: 'Gesetzlich oder privat' },
  { id: 'rental', kind: 'Rental', title: 'Vermietung', icon: 'apartment', text: 'Wohnung, Haus, Garage' },
  { id: 'freelance', kind: 'Freelance', title: 'Freiberuflich', icon: 'edit_note', text: 'Etwa Design, Beratung, Unterricht' },
  { id: 'business', kind: 'Business', title: 'Gewerbe', icon: 'storefront', text: 'Auch nebenbei, etwa ein Onlineshop' },
  { id: 'farming', kind: 'Farming', title: 'Land und Forst', icon: 'agriculture', text: 'Eigener Betrieb' },
];

/** Diese Einnahmen rechnet die App nicht mit. */
const UNCOUNTED: OtherIncomeKind[] = ['Pension', 'Rental', 'Freelance', 'Business', 'Farming'];

/** „Womit hast du Geld verdient?“ als große Knöpfe zum Antippen; mehrere sind möglich. */
@Component({
  selector: 'ks-income-choice',
  imports: [MatIconModule],
  templateUrl: './income-choice.html',
  styleUrl: './income-choice.scss',
})
export class IncomeChoice {
  readonly areas = input.required<ReadonlySet<ReturnArea>>();
  readonly kinds = input<OtherIncomeKind[]>([]);
  /** Was die App je Bereich aus den Konten weiß. */
  readonly summaries = input<Partial<Record<ReturnArea, string>>>({});
  readonly toggled = output<ReturnArea>();
  readonly kindsChange = output<OtherIncomeKind[]>();

  protected readonly tiles = computed<Tile[]>(() =>
    TILES.map((t) => ({ ...t, text: (t.area && this.summaries()[t.area]) || t.text, selected: t.area ? this.areas().has(t.area) : this.kinds().includes(t.kind!) })));
  protected readonly uncounted = computed(() => this.tiles().filter((t) => t.selected && t.kind && UNCOUNTED.includes(t.kind)).map((t) => t.title));
  protected readonly minijob = computed(() => this.kinds().includes('Minijob'));

  protected toggle(t: Tile): void {
    if (t.area) this.toggled.emit(t.area);
    else this.kindsChange.emit(t.selected ? this.kinds().filter((k) => k !== t.kind) : [...this.kinds(), t.kind!]);
  }
}
