import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { ForecastView, OutlookModel } from '../../../core/api/forecast-api';
import { formatNumber } from '../../../core/charts/scales';
import { Segments } from '../../../core/charts/segments/segments';
import { GRADES, chance, longChance, move, roughUsd, typicalReading } from '../forecast-readings';

const GOOD = 'var(--ks-high)';
const BAD = 'var(--ks-low)';

interface Tile { /** Ohne Angabe die Ansicht. */ id?: string; view: string; title: string; value: string; about: string; bar?: number; rows?: { name: string; on: number; all: number; color: string }[] }

/** Die wichtigsten Antworten der Prognose als Kacheln; jede führt zu ihrer Ansicht. */
@Component({
  selector: 'ks-forecast-glance',
  imports: [MatIconModule, RouterLink, Segments],
  templateUrl: './forecast-glance.html',
  styleUrl: './forecast-glance.scss',
})
export class ForecastGlance {
  readonly view = input.required<ForecastView>();
  readonly model = input.required<OutlookModel>();

  protected readonly tiles = computed<Tile[]>(() => {
    const { outlook, signals, buy, coin, grind } = this.view();
    const grade = outlook.accuracy && GRADES[outlook.accuracy.grade];
    const year = this.model().horizons.find((h) => h.days === 365);
    const count = (kind: string) => (signals?.signals ?? []).filter((s) => s.kind === kind);
    const tiles: (Tile | null | undefined | false)[] = [
      year && { view: 'spannen', title: 'In einem Jahr', value: longChance(year.upShare), about: `Chance auf mehr als heute, Mitte ${roughUsd(this.model().bands.p50[365])}`, bar: year.upShare },
      outlook.cycle && { view: 'zyklus', title: `${outlook.cycle.current.isTop ? 'Hoch' : 'Tief'} dieses Zyklus`, value: roughUsd(outlook.cycle.current.price), about: `${chance(outlook.cycle.current.holds.mix)} Chance, dass es hält`, bar: outlook.cycle.current.holds.mix },
      grind?.phase === 'Correction'
        ? { id: 'grind', view: 'zyklus', title: 'Zermürbende Phase', value: 'läuft', about: `Bitcoin steht ${formatNumber(-grind.fromHigh * 100)} % unter seinem Hoch; Altcoins fielen dabei meist tiefer` }
        : !!grind?.next && { id: 'grind', view: 'zyklus', title: 'Zermürbende Phase', value: `${chance(grind.next.chance)} Chance`, about: `binnen zwei Jahren; ${coin.name} fiele dann meist um ${formatNumber(-grind.next.coin[1] * 100)} %`, bar: grind.next.chance },
      !!signals && {
        view: 'signale', title: 'Signale', value: '', about: '',
        rows: [['Bottom', 'Boden', GOOD], ['Top', 'Top', BAD]].map(([kind, name, color]) => ({ name, color, all: count(kind).length, on: count(kind).filter((s) => s.active).length })),
      },
      typeof outlook.beta === 'number' && { view: 'gruende', title: 'Folgt Bitcoin', value: `× ${formatNumber(outlook.beta, 1)}`, about: `Steigt Bitcoin um 10 %, bewegt sich ${coin.name} meist um ${formatNumber(outlook.beta * 10)} %` },
      !!buy && (buy.trust === 'None'
        ? { view: 'kaufen', title: 'Kaufzone', value: 'keine verlässliche', about: 'Günstige Kurse fielen früher weiter' }
        : buy.zone >= 0
          ? { view: 'kaufen', title: 'Kaufzone', value: `Zone ${buy.zone + 1} von ${buy.zones.length}`, about: 'Der Kurs ist gerade selten günstig' }
          : { view: 'kaufen', title: 'Nächste Kaufzone', value: `ab ${roughUsd(buy.zones[0].to)}`, about: `${move(buy.zones[0].to, outlook.price)} bis dahin` }),
      !!grade && { id: 'accuracy', view: 'spannen', title: 'Genauigkeit', value: grade.name, rows: [{ name: '', on: grade.of, all: 4, color: 'var(--ks-c1)' }], about: outlook.accuracy!.grade === 'Rough' ? `${outlook.accuracy!.years < 2.5 ? `Erst ${formatNumber(outlook.accuracy!.years, 1)} Jahre prüfbar` : 'Früher oft außerhalb der Spannen'}, nur eine grobe Richtung` : typicalReading(outlook.models[0].horizons) },
    ];
    return tiles.filter((t) => !!t);
  });
}
