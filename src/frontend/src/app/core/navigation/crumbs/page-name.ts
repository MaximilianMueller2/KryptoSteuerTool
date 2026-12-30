import { DestroyRef, Injectable, effect, inject, signal } from '@angular/core';

/** Name der geöffneten Seite, wenn er erst mit ihren Daten feststeht, etwa der eines Coins. */
@Injectable({ providedIn: 'root' })
export class PageName {
  private readonly named = signal<{ owner: object; name: string } | null>(null);
  readonly name = () => this.named()?.name ?? null;

  set(owner: object, name: string | null): void {
    if (name) this.named.set({ owner, name });
    // Die nächste Seite hat sich vielleicht schon eingetragen.
    else this.named.update((n) => (n?.owner === owner ? null : n));
  }
}

/** Eine Seite sagt, wie sie im Pfad oben heißt. Nur im Konstruktor aufrufen. */
export function namePage(name: () => string | null | undefined): void {
  const [pages, owner] = [inject(PageName), {}];
  effect(() => pages.set(owner, name() ?? null));
  inject(DestroyRef).onDestroy(() => pages.set(owner, null));
}
