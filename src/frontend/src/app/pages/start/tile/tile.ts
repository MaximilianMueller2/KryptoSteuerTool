import { Component, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';

/** Kachel der Startseite: das Wichtigste eines Bereichs; die Überschrift führt zu allen Einzelheiten. */
@Component({ selector: 'ks-tile', imports: [MatIconModule, RouterLink], templateUrl: './tile.html', styleUrl: './tile.scss' })
export class Tile {
  readonly name = input.required<string>();
  readonly icon = input.required<string>();
  readonly link = input.required<string>();
  readonly fragment = input<string>();
  readonly query = input<Record<string, string>>();
  readonly testId = input.required<string>();
}
