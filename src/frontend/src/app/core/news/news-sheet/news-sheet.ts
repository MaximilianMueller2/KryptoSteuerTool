import { Component, Signal, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { NewsItem } from '../../api/news-api';
import { NewsItems } from '../news-items/news-items';

/** Die Meldungen im Einzelnen: am Rechner als Fenster am rechten Rand, auf dem Handy von unten. */
@Component({ selector: 'ks-news-sheet', imports: [MatButtonModule, MatDialogModule, MatIconModule, NewsItems, RouterLink], templateUrl: './news-sheet.html', styleUrl: './news-sheet.scss' })
export class NewsSheet {
  protected readonly items = inject<{ items: Signal<NewsItem[]> }>(MAT_DIALOG_DATA).items;
}
