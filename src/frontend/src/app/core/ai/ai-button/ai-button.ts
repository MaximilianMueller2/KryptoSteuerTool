import { Component, Injector, computed, inject } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { showAi } from '../show-ai';
import { AiStore } from '../ai-store';

/** Knopf „KI“ in der Kopfzeile: zeigt, ob eine KI eingeschaltet ist, und öffnet die eine Stelle dafür. Das Fenster lädt erst beim ersten Öffnen. */
@Component({ selector: 'ks-ai-button', imports: [MatIconModule], templateUrl: './ai-button.html', styleUrl: './ai-button.scss' })
export class AiButton {
  private readonly injector = inject(Injector);
  private readonly store = inject(AiStore);
  protected readonly connected = computed(() => !!this.store.active());
  protected readonly label = computed(() => (this.connected() ? `KI: eingeschaltet, ${this.store.active()!.name}` : 'KI einschalten'));

  constructor() {
    this.store.load();
  }

  protected open(): void {
    void showAi(this.injector);
  }
}
