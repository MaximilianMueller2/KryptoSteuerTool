import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { PageView, VIEW_PARAM } from '../../../core/navigation/current-view';
import { GlanceGroup } from '../../bitcoin/indicator-glance';

const ARROWS = { up: 'arrow_upward', down: 'arrow_downward', flat: 'remove' };

/** Alle Indikatoren auf einen Blick: je Ansicht eine Karte, die zu den Schaubildern führt. */
@Component({
  selector: 'ks-glance-cards',
  imports: [MatIconModule, RouterLink],
  templateUrl: './glance-cards.html',
  styleUrl: './glance-cards.scss',
})
export class GlanceCards {
  readonly groups = input.required<GlanceGroup[]>();
  /** Die übrigen Ansichten der Seite in ihrer Reihenfolge. */
  readonly views = input.required<readonly PageView[]>();
  /** Jahre des Bitcoin-Zyklus für die Karte „Cycle“. */
  readonly phases = input<{ name: string; current: boolean }[]>([]);

  protected readonly arrows = ARROWS;
  /** Das Zeugnis fasst alles zusammen; danach stehen nur noch Karten ohne Werte, damit neben vollen Karten keine leeren stehen. */
  protected readonly cards = computed(() => [...this.views()].sort((a, b) => Number(a.id === 'bilanz') - Number(b.id === 'bilanz')).map((v) => ({ ...v, params: { [VIEW_PARAM]: v.id }, phases: v.id === 'zyklus' ? this.phases() : [], rows: this.groups().find((g) => g.id === v.id)?.rows ?? [] })).sort((a, b) => Number(!a.rows.length) - Number(!b.rows.length)));
}
