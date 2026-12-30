import { Component, Injector, computed, inject } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { AiStore } from '../ai-store';

/** Knopf „KI“ in der Kopfzeile: zeigt, ob eine KI verbunden ist, und öffnet die eine Stelle zum Einrichten. Das Fenster lädt erst beim ersten Öffnen. */
@Component({ selector: 'ks-ai-button', imports: [MatIconModule], templateUrl: './ai-button.html', styleUrl: './ai-button.scss' })
export class AiButton {
  private readonly injector = inject(Injector);
  private readonly store = inject(AiStore);
  protected readonly connected = computed(() => this.store.connected().length > 0);
  protected readonly label = computed(() => (this.connected() ? `KI: verbunden mit ${this.store.connected().join(' und ')}` : 'KI verbinden'));

  constructor() {
    this.store.load();
  }

  protected async open(): Promise<void> {
    const { openAi } = await import('../ai-sheet/open');
    openAi(this.injector);
  }
}
