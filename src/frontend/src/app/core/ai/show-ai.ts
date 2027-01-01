import { Injector } from '@angular/core';

/** Öffnet das Fenster „KI“: was sie kann, was sie darf, ein- und ausschalten. Es lädt erst beim ersten Öffnen. */
export async function showAi(injector: Injector): Promise<void> {
  (await import('./ai-sheet/open')).openAi(injector);
}

/** Öffnet gleich die Schritte zum Einschalten. */
export async function setUpAi(injector: Injector): Promise<void> {
  const [{ AiSetup }, { openSteps }] = await Promise.all([import('./ai-setup/ai-setup'), import('../steps/open-steps')]);
  openSteps(injector, AiSetup, 'KI einschalten');
}
