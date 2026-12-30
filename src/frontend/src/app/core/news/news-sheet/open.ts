import { Injector, Signal } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { NewsItem } from '../../api/news-api';
import { NewsSheet } from './news-sheet';

/** Öffnet die Meldungen, wenn nicht schon ein Fenster offen ist. */
export function openNews(injector: Injector, items: Signal<NewsItem[]>): void {
  const dialog = injector.get(MatDialog);
  if (!dialog.openDialogs.length) dialog.open(NewsSheet, { panelClass: 'side-sheet', data: { items }, ariaLabel: 'Was gerade passiert', autoFocus: 'dialog' });
}
