import { Component, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { Params, RouterLink } from '@angular/router';

/** Am Ende einer Seite: wohin es sinnvoll weitergeht und was man dort erfährt. */
@Component({
  selector: 'ks-next-page',
  imports: [MatIconModule, RouterLink],
  templateUrl: './next-page.html',
  styleUrl: './next-page.scss',
})
export class NextPage {
  readonly link = input.required<string>();
  readonly query = input<Params>();
  readonly label = input.required<string>();
  readonly about = input.required<string>();
}
