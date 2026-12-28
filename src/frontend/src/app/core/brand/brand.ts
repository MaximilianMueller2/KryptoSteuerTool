import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { APP } from '../app-name';

/** Zeichen, Name und Slogan der App; führt zum Überblick. */
@Component({ selector: 'ks-brand', imports: [RouterLink], templateUrl: './brand.html', styleUrl: './brand.scss' })
export class Brand {
  protected readonly app = APP;
  /** „Benouly“ und „FA“ sind unterschiedlich gesetzt. */
  protected readonly parts = APP.short.split(' ');
}
