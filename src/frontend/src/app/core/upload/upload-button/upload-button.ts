import { Component, inject, signal } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { droppedFiles } from '../dropped-files';
import { UploadService } from '../upload-service';

/** Hochladen in der Kopfzeile, auf jeder Seite. Dateien lassen sich auch irgendwo in die App ziehen; Felder, die sie selbst annehmen, gehen vor. */
@Component({
  selector: 'ks-upload-button',
  imports: [MatIconModule],
  templateUrl: './upload-button.html',
  styleUrl: './upload-button.scss',
  host: { '(document:dragover)': 'over($event)', '(document:dragleave)': 'leave($event)', '(document:drop)': 'drop($event)' },
})
export class UploadButton {
  protected readonly upload = inject(UploadService);
  protected readonly dragging = signal(false);

  protected over(e: DragEvent): void {
    const files = !!e.dataTransfer?.types.includes('Files');
    this.dragging.set(files && !e.defaultPrevented);
    if (files) e.preventDefault();
  }

  protected leave(e: DragEvent): void {
    if (!e.relatedTarget) this.dragging.set(false);
  }

  protected async drop(e: DragEvent): Promise<void> {
    this.dragging.set(false);
    if (e.defaultPrevented || !e.dataTransfer?.types.includes('Files')) return;
    // Sonst öffnete der Browser die Datei und verließe die App.
    e.preventDefault();
    await this.upload.open(await droppedFiles(e.dataTransfer));
  }
}
