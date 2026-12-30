import { Component, computed, inject, input, signal } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { ConnectionStore } from '../../stores/connection-store';
import { droppedFiles } from '../../upload/dropped-files';
import { UploadService } from '../../upload/upload-service';
import { areaOf } from '../areas';

/**
 * Weg zu den Konten, auf jeder Seite oben rechts: Sie sind die Grundlage für alles andere. Zeigt zugleich, ob der Abruf läuft oder gestört ist.
 * Dateien lassen sich außerdem irgendwo in die App ziehen; Felder, die sie selbst annehmen, gehen vor.
 */
@Component({
  selector: 'ks-accounts-button',
  imports: [MatIconModule, RouterLink],
  templateUrl: './accounts-button.html',
  styleUrl: './accounts-button.scss',
  host: { '(document:dragover)': 'over($event)', '(document:dragleave)': 'leave($event)', '(document:drop)': 'drop($event)' },
})
export class AccountsButton {
  readonly url = input.required<string>();
  private readonly connections = inject(ConnectionStore);
  private readonly upload = inject(UploadService);

  protected readonly dragging = signal(false);
  protected readonly here = computed(() => areaOf(this.url())?.id === 'accounts');
  /** Stand des Abrufs; `null` ohne angebundenes Konto. */
  protected readonly state = computed(() => {
    if (this.connections.running()) return { id: 'running', icon: 'sync', text: 'Aktualisiere …' };
    const live = this.connections.live();
    if (!live) return null;
    return live.failed ? { id: 'failed', icon: 'sync_problem', text: 'Abruf gestört' } : { id: 'live', icon: null, text: live.text };
  });
  protected readonly hint = computed(() => ['Konten verbinden und Dateien hochladen', this.state()?.text].filter(Boolean).join(' · '));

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
