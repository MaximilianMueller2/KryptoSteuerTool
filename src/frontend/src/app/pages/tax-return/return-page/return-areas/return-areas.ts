import { Component, input, output } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { ReturnArea } from '../../../../core/api/models';

export interface AreaChoice {
  area: ReturnArea;
  icon: string;
  title: string;
  /** Was die App dazu schon weiß. */
  summary: string;
  selected: boolean;
}

/** Auswahl der Bereiche, die in die Steuererklärung gehören. */
@Component({
  selector: 'ks-return-areas',
  imports: [MatIconModule],
  templateUrl: './return-areas.html',
  styleUrl: './return-areas.scss',
})
export class ReturnAreas {
  readonly areas = input.required<AreaChoice[]>();
  readonly toggled = output<ReturnArea>();
}
