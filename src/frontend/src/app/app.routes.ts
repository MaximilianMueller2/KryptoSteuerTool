import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    loadComponent: () => import('./pages/home/home-page').then((m) => m.HomePage),
    title: 'Übersicht – Krypto-Steuer',
  },
  {
    path: 'meldung/neu',
    loadComponent: () => import('./pages/filing/filing-wizard/filing-wizard').then((m) => m.FilingWizard),
    title: 'Krypto prüfen – Krypto-Steuer',
  },
  {
    path: 'meldung/:id',
    loadComponent: () => import('./pages/filing/filing-page/filing-page').then((m) => m.FilingPage),
    title: 'Krypto-Report – Krypto-Steuer',
  },
  {
    path: 'steuererklaerung',
    loadComponent: () => import('./pages/tax-return/profiles-page/profiles-page').then((m) => m.ProfilesPage),
    title: 'Steuererklärung – Krypto-Steuer',
  },
  {
    path: 'steuererklaerung/profil/neu',
    loadComponent: () => import('./pages/tax-return/profile-page/profile-page').then((m) => m.ProfilePage),
    title: 'Neues Profil – Krypto-Steuer',
  },
  {
    path: 'steuererklaerung/profil/:id',
    loadComponent: () => import('./pages/tax-return/profile-page/profile-page').then((m) => m.ProfilePage),
    title: 'Profil – Krypto-Steuer',
  },
  {
    path: 'steuererklaerung/:id',
    loadComponent: () => import('./pages/tax-return/return-page/return-page').then((m) => m.ReturnPage),
    title: 'Steuererklärung – Krypto-Steuer',
  },
  {
    path: 'konten',
    loadComponent: () => import('./pages/accounts/accounts-page').then((m) => m.AccountsPage),
    title: 'Konten – Krypto-Steuer',
  },
  {
    path: 'cockpit',
    loadComponent: () => import('./pages/wealth/wealth-page/wealth-page').then((m) => m.WealthPage),
    title: 'Cockpit – Krypto-Steuer',
  },
  {
    path: 'markt',
    loadComponent: () => import('./pages/market/market-page/market-page').then((m) => m.MarketPage),
    title: 'Marktlage – Krypto-Steuer',
  },
  {
    path: 'markt/indikatoren',
    loadComponent: () => import('./pages/bitcoin/bitcoin-page/bitcoin-page').then((m) => m.BitcoinPage),
    title: 'Indikatoren – Krypto-Steuer',
  },
  {
    path: 'markt/prognose',
    loadComponent: () => import('./pages/market/forecast-page/forecast-page').then((m) => m.ForecastPage),
    title: 'Prognose – Krypto-Steuer',
  },
  {
    path: 'markt/coins',
    loadComponent: () => import('./pages/coins/coins-page/coins-page').then((m) => m.CoinsPage),
    title: 'Coins – Krypto-Steuer',
  },
  {
    path: 'markt/coins/:symbol',
    loadComponent: () => import('./pages/coins/coin-page/coin-page').then((m) => m.CoinPage),
    title: 'Coin-Steckbrief – Krypto-Steuer',
  },
  {
    path: 'status',
    loadComponent: () => import('./pages/health/health-page').then((m) => m.HealthPage),
    title: 'Status – Krypto-Steuer',
  },
  // Frühere Adressen.
  { path: 'bitcoin', redirectTo: 'markt/indikatoren' },
  { path: 'markt/ki', redirectTo: 'markt/prognose' },
  { path: 'meldung', pathMatch: 'full', redirectTo: 'meldung/neu' },
  { path: 'import', redirectTo: 'meldung/neu' },
  { path: 'kurse', redirectTo: 'meldung/neu' },
  { path: 'pruefung', redirectTo: 'meldung/neu' },
  { path: 'steuerreport', redirectTo: '' },
  { path: 'steuerjahr', redirectTo: '' },
  { path: '**', redirectTo: '' },
];
