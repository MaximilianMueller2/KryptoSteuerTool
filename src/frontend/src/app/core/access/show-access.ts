import { Injector } from '@angular/core';
import { AccessGuide } from './access-guide';

/** Öffnet das Fenster für einen Zugang und ruft `saved`, wenn er danach gespeichert ist. Es lädt erst beim ersten Öffnen. */
export async function showAccess(injector: Injector, guide: AccessGuide, saved: () => void): Promise<void> {
  const [{ AccessWindow }, { openSteps }] = await Promise.all([import('./access-window/access-window'), import('../steps/open-steps')]);
  openSteps<InstanceType<typeof AccessWindow>, boolean>(injector, AccessWindow, guide.name, guide)?.afterClosed().subscribe((ok) => { if (ok) saved(); });
}
