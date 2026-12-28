import { Injectable, Injector, inject } from '@angular/core';
import { UploadFile } from '../api/ks-api';

/** Öffnet das Hochladen von jeder Seite aus. Das Fenster selbst lädt erst beim ersten Öffnen. */
@Injectable({ providedIn: 'root' })
export class UploadService {
  private readonly injector = inject(Injector);

  async open(files: UploadFile[] = []): Promise<void> {
    const { openUpload } = await import('./upload-dialog/open');
    openUpload(this.injector, files);
  }
}
