import { Component, DestroyRef, ElementRef, afterNextRender, computed, inject, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { AlertStack } from './alert-stack';

/**
 * Fehlermeldung, die von oben hereinkommt und beim Scrollen im Blick bleibt, egal wo auf der Seite etwas nicht geklappt hat.
 * Sie verschwindet nie von selbst: Wer langsam liest, soll sie zu Ende lesen können. Ein eigener Knopf („Erneut versuchen“) darf mit hinein.
 *
 * Als `popover` liegt sie über allem, auch über offenen Fenstern, und kein Behälter der Seite schneidet sie ab.
 * Beim Schließen muss die Seite ihren Fehlertext löschen (`closed`), sonst erschiene derselbe Fehler beim nächsten Mal nicht mehr.
 *
 * Nicht hierher gehört, was einen Zustand beschreibt und stehen bleiben muss: Hinweise direkt an einem Eingabefeld, die Störung eines
 * Kontos an seiner Karte und Seiten, die ohne Daten sonst leer wären.
 */
@Component({
  selector: 'ks-alert',
  imports: [MatButtonModule, MatIconModule],
  templateUrl: './alert.html',
  styleUrl: './alert.scss',
  host: { role: 'alert', popover: 'manual', '[style.--top.px]': 'stack.top()', '[style.--shift.px]': 'shift()' },
})
export class Alert {
  readonly icon = input('error');
  /** `false`, wenn die Seite ohne die Meldung leer dastünde. */
  readonly closable = input(true);
  readonly closed = output<void>();
  protected readonly stack = inject(AlertStack);
  protected readonly shift = computed(() => this.stack.shiftOf(this));

  constructor() {
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    const destroyed = inject(DestroyRef);
    destroyed.onDestroy(() => this.stack.remove(this));
    afterNextRender(() => {
      host.showPopover?.();
      const measure = () => this.stack.set(this, host.offsetHeight);
      measure();
      // Große Schrift oder ein schmaleres Fenster machen sie höher.
      if (typeof ResizeObserver === 'undefined') return;
      const sizes = new ResizeObserver(measure);
      sizes.observe(host);
      destroyed.onDestroy(() => sizes.disconnect());
    });
  }
}
