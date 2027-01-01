import { Injectable, signal } from '@angular/core';
import { PageView } from './current-view';

/** Ansichten der offenen Seite. So nennt das Info-Zeichen an der Überschrift, welche Frage jede beantwortet, und unter den Reitern steht kein loser Satz. */
@Injectable({ providedIn: 'root' })
export class PageViews {
  readonly shown = signal<readonly PageView[]>([]);
}
