import { Component, computed, input, output } from '@angular/core';
import { ChoicePicker } from '../../../../core/choice/choice';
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
  imports: [ChoicePicker],
  templateUrl: './return-areas.html',
  styleUrl: './return-areas.scss',
})
export class ReturnAreas {
  readonly areas = input.required<AreaChoice[]>();
  readonly toggled = output<ReturnArea>();

  protected readonly options = computed(() => this.areas().map((a) => ({ id: a.area, label: a.title, text: a.summary, icon: a.icon })));
  protected readonly chosen = computed(() => this.areas().filter((a) => a.selected).map((a) => a.area));
}
