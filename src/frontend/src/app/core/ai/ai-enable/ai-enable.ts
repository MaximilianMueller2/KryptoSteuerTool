import { Component, Injector, inject, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { showAi } from '../show-ai';

/** Knopf für Stellen, an denen die KI helfen könnte und noch aus ist. Eingeschaltet wird immer im Fenster „KI“, nie auf der Seite selbst. */
@Component({ selector: 'ks-ai-enable', imports: [MatButtonModule], templateUrl: './ai-enable.html' })
export class AiEnable {
  private readonly injector = inject(Injector);
  readonly look = input<'filled' | 'outlined'>('filled');

  protected open(): void {
    void showAi(this.injector);
  }
}
