import { Component, inject, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { UploadService } from '../../upload/upload-service';
import { FreshnessStore } from '../freshness-store';

/** Hinweis auf Seiten mit eigenen Zahlen: Welche Konten sind veraltet, und wie werden sie wieder aktuell? Ohne veraltete Konten bleibt er weg. */
@Component({
  selector: 'ks-stale-notice',
  imports: [MatButtonModule, MatIconModule, RouterLink],
  templateUrl: './stale-notice.html',
  styleUrl: './stale-notice.scss',
})
export class StaleNotice {
  /** Der Knopf entfällt, wo das Hochladen ohnehin gleich darunter steht. */
  readonly button = input(true);
  protected readonly store = inject(FreshnessStore);
  protected readonly upload = inject(UploadService);

  constructor() {
    this.store.load();
  }
}
