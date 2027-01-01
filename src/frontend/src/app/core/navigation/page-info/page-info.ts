import { CdkConnectedOverlay, CdkOverlayOrigin, ConnectedPosition } from '@angular/cdk/overlay';
import { Component, DestroyRef, computed, inject, input, signal } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { PageViews } from '../page-views';

/** Info-Zeichen neben einer Überschrift. Es öffnet beim Zeigen oder Antippen, was darunter zu sehen ist; der Text schwebt so nicht lose auf der Seite. */
@Component({ selector: 'ks-page-info', imports: [CdkConnectedOverlay, CdkOverlayOrigin, MatIconModule], templateUrl: './page-info.html', styleUrl: './page-info.scss' })
export class PageInfo {
  /** Nur an der Überschrift der Seite: nennt auch, welche Frage jede Ansicht beantwortet. */
  readonly views = input(false);

  private readonly page = inject(PageViews);
  private readonly pinned = signal(false);
  private readonly near = signal(false);
  protected readonly open = computed(() => this.pinned() || this.near());
  protected readonly questions = computed(() => (this.views() ? this.page.shown().filter((v) => v.question) : []));
  protected readonly positions: ConnectedPosition[] = [
    // Der Rand zum Bildschirm steckt im Text selbst, so bleibt er auf dem Handy auf beiden Seiten gleich.
    { originX: 'start', originY: 'bottom', overlayX: 'start', overlayY: 'top', offsetY: 4 },
    { originX: 'start', originY: 'top', overlayX: 'start', overlayY: 'bottom', offsetY: -4 },
  ];
  private timer?: ReturnType<typeof setTimeout>;

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  /** Mit der Maus reicht Zeigen; der Weg vom Zeichen zum Text schließt ihn nicht gleich wieder. */
  protected point(event: PointerEvent | null, here: boolean): void {
    if (event && event.pointerType !== 'mouse') return;
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.near.set(here), here ? 150 : 250);
  }

  protected toggle(): void {
    this.pinned.set(!this.pinned());
    if (!this.pinned()) this.near.set(false);
  }

  protected close(): void {
    clearTimeout(this.timer);
    this.pinned.set(false);
    this.near.set(false);
  }
}
