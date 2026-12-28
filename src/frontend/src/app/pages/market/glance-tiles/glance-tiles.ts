import { Component, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { Segments } from '../../../core/charts/segments/segments';

/** `view`: Ansicht, zu der die Kachel führt; `id` nur, wenn zwei zur selben führen. `bar`: Anteil von 0 bis 1. */
export interface Tile { id?: string; view: string; title: string; value: string; about: string; bar?: number; rows?: { name: string; on: number; all: number; color: string }[] }

/** Die wichtigsten Antworten einer Seite als Kacheln; jede führt zu ihrer Ansicht. */
@Component({ selector: 'ks-glance-tiles', imports: [MatIconModule, RouterLink, Segments], templateUrl: './glance-tiles.html', styleUrl: './glance-tiles.scss' })
export class GlanceTiles {
  readonly tiles = input.required<Tile[]>();
}
