import { ApplicationConfig, LOCALE_ID, provideBrowserGlobalErrorListeners } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import { GERMAN } from './core/german';
import { provideHttpClient, withFetch } from '@angular/common/http';
import { PreloadAllModules, TitleStrategy, provideRouter, withPreloading } from '@angular/router';
import { AppTitle } from './core/app-name';
import { routes } from './app.routes';

registerLocaleData(GERMAN);

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideHttpClient(withFetch()),
    // Die Seiten laden nach dem Start im Hintergrund, damit der erste Klick auf einen Reiter nicht wartet.
    provideRouter(routes, withPreloading(PreloadAllModules)),
    { provide: TitleStrategy, useClass: AppTitle },
    { provide: LOCALE_ID, useValue: 'de' },
  ],
};
