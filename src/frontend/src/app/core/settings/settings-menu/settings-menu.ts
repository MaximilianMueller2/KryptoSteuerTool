import { Component, ElementRef, inject } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { TEXT_SIZES, TextSize } from '../../text-size/text-size';

/** Zahnrad in der Kopfzeile: Schriftgröße der ganzen App und die Seiten, die man nur selten braucht. */
@Component({
  selector: 'ks-settings-menu',
  imports: [MatIconModule, RouterLink],
  templateUrl: './settings-menu.html',
  styleUrl: './settings-menu.scss',
  host: { '(document:click)': 'outside($event)', '(document:keydown.escape)': 'close()' },
})
export class SettingsMenu {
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
