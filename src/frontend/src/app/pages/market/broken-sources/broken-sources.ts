import { Component, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';

/** Hinweis auf Quellen, die gerade nicht antworten. Zuerst steht, was das bedeutet; die Namen klappen auf. */
@Component({ selector: 'ks-broken-sources', imports: [MatButtonModule, MatIconModule], templateUrl: './broken-sources.html', styleUrl: './broken-sources.scss' })
export class BrokenSources {
  readonly names = input.required<string[]>();
  readonly busy = input(false);
  readonly retry = output();
}
