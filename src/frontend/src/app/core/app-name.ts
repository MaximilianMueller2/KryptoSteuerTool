import { Injectable, inject } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy } from '@angular/router';

/** Name und Slogan der App. Nur hier ändern; in den Berichten steht der Name aus `ProductName.cs`. */
export const APP = { name: 'Benouly Financial Assistant', short: 'Benouly FA', slogan: 'Total Financial Control' } as const;

/** Setzt den Titel im Browser: „Konten – Benouly FA“. Die Routen nennen nur den Namen der Seite. */
@Injectable()
export class AppTitle extends TitleStrategy {
  private readonly title = inject(Title);

  override updateTitle(state: RouterStateSnapshot): void {
    const page = this.buildTitle(state);
    this.title.setTitle(page ? `${page} – ${APP.short}` : `${APP.short} – ${APP.slogan}`);
  }
}
