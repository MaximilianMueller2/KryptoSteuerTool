import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    loadComponent: () => import('./home/home-page').then((m) => m.HomePage),
    title: 'Übersicht – Krypto-Steuer',
  },
  {
    path: 'import',
    loadComponent: () => import('./imports/import-page').then((m) => m.ImportPage),
    title: '1 · Daten – Krypto-Steuer',
  },
  {
    path: 'kurse',
    loadComponent: () => import('./prices/prices-page').then((m) => m.PricesPage),
    title: '2 · Kurse – Krypto-Steuer',
  },
  {
    path: 'pruefung',
    loadComponent: () => import('./review/review-page').then((m) => m.ReviewPage),
    title: '3 · Prüfen – Krypto-Steuer',
  },
  {
    path: 'steuerreport',
    loadComponent: () => import('./overview/overview-page').then((m) => m.OverviewPage),
    title: '4 · Steuerreport – Krypto-Steuer',
  },
  {
    path: 'konten',
    loadComponent: () => import('./accounts/accounts-page').then((m) => m.AccountsPage),
    title: 'Konten und Bestand – Krypto-Steuer',
  },
  {
    path: 'status',
    loadComponent: () => import('./health/health-page').then((m) => m.HealthPage),
    title: 'Status – Krypto-Steuer',
  },
  { path: 'steuerjahr', redirectTo: 'steuerreport' },
  { path: '**', redirectTo: '' },
];
