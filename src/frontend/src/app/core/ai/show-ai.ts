import { Injector } from '@angular/core';

/** Öffnet das Fenster „KI“, die eine Stelle zum Einschalten. Es lädt erst beim ersten Öffnen. */
export async function showAi(injector: Injector): Promise<void> {
  (await import('./ai-sheet/open')).openAi(injector);
}
