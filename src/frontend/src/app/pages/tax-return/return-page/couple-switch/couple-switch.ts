import { Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { CoupleView } from '../../../../core/api/models';

/** Umschalter zwischen den Angaben beider Personen eines Paares. */
@Component({
  selector: 'ks-couple-switch',
  imports: [RouterLink, MatButtonModule, MatIconModule],
  templateUrl: './couple-switch.html',
  styleUrl: './couple-switch.scss',
})
export class CoupleSwitch {
  readonly couple = input.required<CoupleView>();
  /** Name der Person, deren Angaben gerade offen sind. */
  readonly name = input.required<string>();
  readonly busy = input(false);
  /** Für die andere Person gibt es noch keine Angaben: anlegen. */
  readonly start = output<void>();
}
