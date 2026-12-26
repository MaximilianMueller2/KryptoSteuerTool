import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    loadComponent: () => import('./home/home-page').then((m) => m.HomePage),
    title: 'Start – Krypto-Steuer',
  },
  {
    path: 'meldung/neu',
    loadComponent: () => import('./filing/filing-wizard').then((m) => m.FilingWizard),
    title: 'Krypto prüfen – Krypto-Steuer',
  },
  {
    path: 'meldung/:id',
    loadComponent: () => import('./filing/filing-view').then((m) => m.FilingView),
    title: 'Krypto-Report – Krypto-Steuer',
  },
  {
    path: 'steuererklaerung',
    loadComponent: () => import('./tax-return/profiles-page').then((m) => m.ProfilesPage),
    title: 'Steuererklärung – Krypto-Steuer',
  },
  {
    path: 'steuererklaerung/profil/neu',
    loadComponent: () => import('./tax-return/profile-page').then((m) => m.ProfilePage),
    title: 'Neues Profil – Krypto-Steuer',
  },
  {
    path: 'steuererklaerung/profil/:id',
    loadComponent: () => import('./tax-return/profile-page').then((m) => m.ProfilePage),
    title: 'Profil – Krypto-Steuer',
  },
  {
    path: 'steuererklaerung/:id',
    loadComponent: () => import('./tax-return/return-page').then((m) => m.ReturnPage),
    title: 'Steuererklärung – Krypto-Steuer',
  },
  {
    path: 'konten',
    loadComponent: () => import('./accounts/accounts-page').then((m) => m.AccountsPage),
    title: 'Konten – Krypto-Steuer',
  },
  {
    path: 'status',
    loadComponent: () => import('./health/health-page').then((m) => m.HealthPage),
    title: 'Status – Krypto-Steuer',
  },
  // Frühere Adressen führen in die Formularstrecke.
  { path: 'import', redirectTo: 'meldung/neu' },
  { path: 'kurse', redirectTo: 'meldung/neu' },
  { path: 'pruefung', redirectTo: 'meldung/neu' },
  { path: 'steuerreport', redirectTo: '' },
  { path: 'steuerjahr', redirectTo: '' },
  { path: '**', redirectTo: '' },
];
