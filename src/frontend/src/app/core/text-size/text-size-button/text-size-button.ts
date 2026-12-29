import { Component, ElementRef, inject } from '@angular/core';
import { TEXT_SIZES, TextSize } from '../text-size';

/** Knopf „Aa“ in der Kopfzeile: Schrift der ganzen App größer stellen. */
@Component({
  selector: 'ks-text-size-button',
  templateUrl: './text-size-button.html',
  styleUrl: './text-size-button.scss',
  host: { '(document:click)': 'outside($event)', '(document:keydown.escape)': 'close()' },
})
export class TextSizeButton {
  protected readonly text = inject(TextSize);
  protected readonly sizes = TEXT_SIZES;
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  protected toggle(): void {
    this.text.open.update((o) => !o);
  }

  protected close(): void {
    this.text.open.set(false);
  }

  protected outside(e: Event): void {
    if (!this.host.nativeElement.contains(e.target as Node)) this.close();
  }
}
