import { inject } from '@angular/core';
import { Route, Router, Routes } from '@angular/router';
import type { WorldId } from './core/api/market-api';
import type { ClassId } from './core/navigation/areas';

/** Marktlage von Coins neben Bitcoin; `data.world` nennt den Markt. */
const coins = (id: WorldId, path: string, name: string): Route => ({
  path: `markt/krypto/lage/${path}`, data: { world: id }, title: `Marktlage ${name}`,
  loadComponent: () => import('./pages/market/world-page/world-page').then((m) => m.WorldPage),
});

/** Marktlage der Aktienmärkte oder Rohstoffe. */
const assets = (id: WorldId, path: string, name: string): Route => ({
  path: `markt/${path}/lage`, data: { world: id }, title: `Marktlage ${name}`,
  loadComponent: () => import('./pages/market/asset-page/asset-page').then((m) => m.AssetPage),
});

/** Indikatoren einer Anlageklasse. */
const indicators = (id: ClassId, path: string, name: string): Route => ({
  path: `markt/${path}/indikatoren`, data: { class: id }, title: `Indikatoren ${name}`,
  loadComponent: () => import('./pages/indicators/indicator-page/indicator-page').then((m) => m.IndicatorPage),
});

/** Kursprognose für Aktien oder Rohstoffe; Krypto hat eine eigene Seite. */
const outlook = (id: ClassId, path: string, name: string): Route => ({
  path: `markt/${path}/prognose`, data: { class: id }, title: `Kursprognose ${name}`,
  loadComponent: () => import('./pages/outlook/outlook-page/outlook-page').then((m) => m.OutlookPage),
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
    path: 'steuer/wertpapiere',
    loadComponent: () => import('./pages/securities/securities-page/securities-page').then((m) => m.SecuritiesPage),
    title: 'Aktien und Fonds',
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
    path: 'finanzplan',
    loadComponent: () => import('./pages/finance/finance-page/finance-page').then((m) => m.FinancePage),
    title: 'Finanzplan',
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
    // Der Bestand stand früher hier; alte Lesezeichen führen weiter dorthin.
    canActivate: [(to) => to.fragment !== 'bestand' || inject(Router).createUrlTree(['/cockpit'], { fragment: 'bestand' })],
    loadComponent: () => import('./pages/accounts/accounts-page').then((m) => m.AccountsPage),
    title: 'Konten',
  },
  {
    // Hierher schickt die Bank den Browser nach der Anmeldung zurück.
    path: 'zurueck',
    loadComponent: () => import('./pages/accounts/bank-return/bank-return').then((m) => m.BankReturnPage),
    title: 'Konto verbinden',
  },
  {
    path: 'konten/finden',
    loadComponent: () => import('./pages/accounts/venue-finder/venue-finder').then((m) => m.VenueFinder),
    title: 'Passende Börse finden',
  },
  {
    path: 'konten/hilfe',
    loadComponent: () => import('./pages/accounts/accounts-help/accounts-help').then((m) => m.AccountsHelp),
    title: 'Hilfe zu deinen Konten',
  },
  {
    path: 'cockpit',
    loadComponent: () => import('./pages/wealth/wealth-page/wealth-page').then((m) => m.WealthPage),
    title: 'Vermögen',
  },
  {
    path: 'markt',
    loadComponent: () => import('./pages/market/market-overview/market-overview').then((m) => m.MarketOverview),
    title: 'Alle Märkte',
  },
  {
    path: 'markt/krypto/lage',
    loadComponent: () => import('./pages/market/market-page/market-page').then((m) => m.MarketPage),
    title: 'Marktlage Bitcoin',
  },
  coins('og', 'og-coins', 'Ältere Coins'),
  coins('alts', 'altcoins', 'Neuere Coins'),
  assets('stocks', 'aktien', 'Aktien'),
  assets('commodities', 'rohstoffe', 'Rohstoffe'),
  indicators('crypto', 'krypto', 'Krypto'),
  indicators('stocks', 'aktien', 'Aktien'),
  indicators('commodities', 'rohstoffe', 'Rohstoffe'),
  outlook('stocks', 'aktien', 'Aktien'),
  outlook('commodities', 'rohstoffe', 'Rohstoffe'),
  {
    path: 'markt/krypto/prognose',
    loadComponent: () => import('./pages/market/forecast-page/forecast-page').then((m) => m.ForecastPage),
    title: 'Kursprognose Krypto',
  },
  {
    path: 'markt/krypto/coins',
    loadComponent: () => import('./pages/coins/coins-page/coins-page').then((m) => m.CoinsPage),
    title: 'Coin-Check',
  },
  {
    path: 'markt/krypto/coins/:symbol',
    loadComponent: () => import('./pages/coins/coin-page/coin-page').then((m) => m.CoinPage),
    title: 'Coin-Steckbrief',
  },
  {
    path: 'markt/aktien/check',
    loadComponent: () => import('./pages/equities/equities-page/equities-page').then((m) => m.EquitiesPage),
    title: 'Aktien-Check',
  },
  {
    path: 'markt/aktien/check/:id',
    loadComponent: () => import('./pages/equities/equity-page/equity-page').then((m) => m.EquityPage),
    title: 'Aktien-Check',
  },
  { path: 'ueber', title: 'Über die App', loadComponent: () => import('./pages/about/about-page/about-page').then((m) => m.AboutPage) },
  { path: 'begriffe', title: 'Begriffe einfach erklärt', loadComponent: () => import('./pages/words/words-page/words-page').then((m) => m.WordsPage) },
  { path: 'daten', title: 'Deine Daten', loadComponent: () => import('./pages/privacy/privacy-page/privacy-page').then((m) => m.PrivacyPage) },
  {
    path: 'status',
    loadComponent: () => import('./pages/health/health-page').then((m) => m.HealthPage),
    title: 'Status',
  },
  // Anlageklasse ohne Seite: ihre erste.
  { path: 'markt/wissen', title: 'Geldanlage verstehen', loadComponent: () => import('./pages/knowledge/knowledge-page/knowledge-page').then((m) => m.KnowledgePage) },
  { path: 'markt/krypto', pathMatch: 'full', redirectTo: 'markt/krypto/lage' },
  { path: 'markt/aktien', pathMatch: 'full', redirectTo: 'markt/aktien/lage' },
  { path: 'markt/rohstoffe', pathMatch: 'full', redirectTo: 'markt/rohstoffe/lage' },
  { path: 'markt/aktien/lage/krisen', title: 'Krisen-Barometer', loadComponent: () => import('./pages/risk/risk-page/risk-page').then((m) => m.RiskPage) },
  // Frühere Adressen.
  { path: 'markt/aktien/lage/black-swan', redirectTo: 'markt/aktien/lage/krisen' },
  { path: 'markt/bitcoin', redirectTo: 'markt/krypto/lage' },
  { path: 'markt/og-coins', redirectTo: 'markt/krypto/lage/og-coins' },
  { path: 'markt/altcoins', redirectTo: 'markt/krypto/lage/altcoins' },
  { path: 'markt/indikatoren', redirectTo: 'markt/krypto/indikatoren' },
  { path: 'markt/prognose', redirectTo: 'markt/krypto/prognose' },
  { path: 'markt/ki', redirectTo: 'markt/krypto/prognose' },
  { path: 'markt/coins', pathMatch: 'full', redirectTo: 'markt/krypto/coins' },
  { path: 'markt/coins/:symbol', redirectTo: 'markt/krypto/coins/:symbol' },
  { path: 'coins', pathMatch: 'full', redirectTo: 'markt/krypto/coins' },
  { path: 'coins/:symbol', redirectTo: 'markt/krypto/coins/:symbol' },
  { path: 'bitcoin', redirectTo: 'markt/krypto/indikatoren' },
  { path: 'meldung', pathMatch: 'full', redirectTo: 'meldung/neu' },
  { path: 'import', redirectTo: 'meldung/neu' },
  { path: 'kurse', redirectTo: 'meldung/neu' },
  { path: 'pruefung', redirectTo: 'meldung/neu' },
  { path: 'steuerreport', redirectTo: 'steuer' },
  { path: 'steuerjahr', redirectTo: 'steuer' },
  { path: '**', redirectTo: '' },
];
