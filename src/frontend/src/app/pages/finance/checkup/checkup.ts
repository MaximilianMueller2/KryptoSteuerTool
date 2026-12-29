import { Component, computed, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { CheckupView } from '../../../core/api/finance-api';
import { Segments } from '../../../core/charts/segments/segments';
import { rowsOf } from './checkup-view';

/** Fahrplan: vorn der eine nächste Schritt, dahinter alle Fragen eines Beraters mit ihrem Stand. */
@Component({ selector: 'ks-checkup', imports: [MatButtonModule, MatIconModule, RouterLink, Segments], templateUrl: './checkup.html', styleUrl: './checkup.scss' })
export class Checkup {
  readonly view = input.required<CheckupView>();
  protected readonly rows = computed(() => rowsOf(this.view()));
}
