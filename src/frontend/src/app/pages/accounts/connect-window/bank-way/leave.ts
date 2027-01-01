import { DOCUMENT, Injectable, inject } from '@angular/core';

/** Verlässt die App in Richtung Bank. Eigener Dienst, damit Tests nicht wirklich wegspringen. */
@Injectable({ providedIn: 'root' })
export class Leave {
  private readonly document = inject(DOCUMENT);

  to(url: string): void {
    this.document.location.assign(url);
  }
}
