import { Route, Routes } from '@angular/router';
import type { WorldId } from './core/api/market-api';

/** Seite eines Markts neben Bitcoin; `data.world` nennt ihn. */
const world = (id: WorldId, path: string, name: string): Route => ({
  path: `markt/${path}`, data: { world: id }, title: `Marktlage ${name}`,
  loadComponent: () => import('./pages/market/world-page/world-page').then((m) => m.WorldPage),
});

export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    loadComponent: () => import('./pages/start/start-page/start-page').then((m) => m.StartPage),
    title: 'Start',
  },
  {
    path: 'steuer',
    loadComponent: () => import('./pages/tax-overview/tax-overview').then((m) => m.TaxOverview),
    title: 'Steuer',
  },
  {
    path: 'meldung/neu',
    loadComponent: () => import('./pages/filing/filing-wizard/filing-wizard').then((m) => m.FilingWizard),
    title: 'Krypto prüfen',
  },
  {
    path: 'meldung/:id',
    loadComponent: () => import('./pages/filing/filing-page/filing-page').then((m) => m.FilingPage),
    title: 'Krypto-Report',
  },
  {
    path: 'steuererklaerung',
    loadComponent: () => import('./pages/tax-return/profiles-page/profiles-page').then((m) => m.ProfilesPage),
    title: 'Steuererklärung',
  },
  {
    path: 'steuererklaerung/profil/neu',
    loadComponent: () => import('./pages/tax-return/profile-page/profile-page').then((m) => m.ProfilePage),
    title: 'Neues Profil',
  },
  {
    path: 'steuererklaerung/profil/:id',
    loadComponent: () => import('./pages/tax-return/profile-page/profile-page').then((m) => m.ProfilePage),
    title: 'Profil',
  },
  {
    path: 'steuererklaerung/:id',
    loadComponent: () => import('./pages/tax-return/return-page/return-page').then((m) => m.ReturnPage),
    title: 'Steuererklärung',
  },
  {
    path: 'konten',
    loadComponent: () => import('./pages/accounts/accounts-page').then((m) => m.AccountsPage),
    title: 'Konten',
  },
  {
    path: 'konten/finden',
    loadComponent: () => import('./pages/accounts/venue-finder/venue-finder').then((m) => m.VenueFinder),
    title: 'Passende Börse finden',
  },
  {
    path: 'cockpit',
    loadComponent: () => import('./pages/wealth/wealth-page/wealth-page').then((m) => m.WealthPage),
    title: 'Vermögen',
  },
  {
    path: 'markt',
    loadComponent: () => import('./pages/market/market-overview/market-overview').then((m) => m.MarketOverview),
    title: 'Marktlage',
  },
  {
    path: 'markt/bitcoin',
    loadComponent: () => import('./pages/market/market-page/market-page').then((m) => m.MarketPage),
    title: 'Marktlage Bitcoin',
  },
  world('og', 'og-coins', 'OG-Coins'),
  world('alts', 'altcoins', 'Altcoins'),
  world('stocks', 'aktien', 'Aktien'),
  world('commodities', 'rohstoffe', 'Rohstoffe'),
  {
    path: 'markt/indikatoren',
    loadComponent: () => import('./pages/bitcoin/bitcoin-page/bitcoin-page').then((m) => m.BitcoinPage),
    title: 'Bitcoin-Indikatoren',
  },
  {
    path: 'markt/prognose',
    loadComponent: () => import('./pages/market/forecast-page/forecast-page').then((m) => m.ForecastPage),
    title: 'Kursprognose',
  },
  {
    path: 'coins',
    loadComponent: () => import('./pages/coins/coins-page/coins-page').then((m) => m.CoinsPage),
    title: 'Coin-Check',
  },
  {
    path: 'coins/:symbol',
    loadComponent: () => import('./pages/coins/coin-page/coin-page').then((m) => m.CoinPage),
    title: 'Coin-Steckbrief',
  },
  {
    path: 'status',
    loadComponent: () => import('./pages/health/health-page').then((m) => m.HealthPage),
    title: 'Status',
  },
  // Frühere Adressen.
  { path: 'markt/coins', redirectTo: 'coins' },
  { path: 'markt/coins/:symbol', redirectTo: 'coins/:symbol' },
  { path: 'bitcoin', redirectTo: 'markt/indikatoren' },
  { path: 'markt/ki', redirectTo: 'markt/prognose' },
  { path: 'meldung', pathMatch: 'full', redirectTo: 'meldung/neu' },
  { path: 'import', redirectTo: 'meldung/neu' },
  { path: 'kurse', redirectTo: 'meldung/neu' },
  { path: 'pruefung', redirectTo: 'meldung/neu' },
  { path: 'steuerreport', redirectTo: 'steuer' },
  { path: 'steuerjahr', redirectTo: 'steuer' },
  { path: '**', redirectTo: '' },
];
