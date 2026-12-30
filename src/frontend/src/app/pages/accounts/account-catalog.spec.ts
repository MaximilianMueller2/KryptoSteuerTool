import { PROVIDERS, apiOf, knownProvider, missingInfo, platformLabel, providerOf, searchProviders } from './account-catalog';

const names = (query: string) => searchProviders(query).map((p) => p.name);

describe('Anbieter-Suche', () => {
  it('findet Anbieter am Wortanfang zuerst, unabhängig von Groß- und Kleinschreibung', () => {
    expect(names('byb')).toEqual(['Bybit']);
    expect(names('BIT')[0]).toBe('Bitget');
    expect(names('bit').indexOf('Bitvavo')).toBeLessThan(names('bit').indexOf('Bybit'));
  });

  it('kennt andere Schreibweisen und frühere Namen', () => {
    expect(names('Huobi')).toEqual(['HTX']);
    expect(names('ibkr')).toEqual(['Interactive Brokers']);
    expect(knownProvider('ByBit')?.name).toBe('Bybit');
    expect(platformLabel('ByBit')).toBe('Bybit');
  });

  it('verzeiht einen Tippfehler, erfindet aber keine Treffer', () => {
    expect(names('karken')).toEqual(['Kraken', 'Kraken Futures']);
    expect(names('binanse')).toEqual(['Binance']);
    expect(names('Dorfbank')).toEqual([]);
  });

  it('zeigt ohne Suchtext alle Anbieter', () => {
    expect(searchProviders('  ')).toHaveLength(PROVIDERS.length);
  });
});

describe('Bankkonten', () => {
  it('trennt Depot und Bankkonto derselben Bank', () => {
    expect(knownProvider('ING')?.type).toBe('Broker');
    expect(providerOf('ING', 'Bank')).toMatchObject({ type: 'Bank', bank: true });
    expect(providerOf('Dorfbank', 'Bank')).toMatchObject({ type: 'Bank', bank: true });
    expect(platformLabel('Sparkasse', 'Bank')).toBe('Sparkasse');
    expect(platformLabel('ScalableCapital', 'Broker')).toBe('Scalable Capital');
    expect(providerOf('Postbank', 'Broker').type).toBe('Broker');
    expect(missingInfo({ type: 'Bank' })).toEqual([]);
  });
});

describe('Anbieter-Katalog', () => {
  it('hat eindeutige Namen und Schreibweisen', () => {
    // Dieselbe Bank darf es einmal als Depot und einmal als Bankkonto geben.
    for (const list of [PROVIDERS.filter((p) => p.type === 'Bank'), PROVIDERS.filter((p) => p.type !== 'Bank')]) {
      const all = list.flatMap((p) => [...new Set([p.name, p.platform, ...(p.aliases ?? [])].map((n) => n.toLowerCase().replace(/[^a-z0-9]/g, '')))]);
      expect(all.filter((n, i) => all.indexOf(n) !== i)).toEqual([]);
    }
  });

  it('verweist nur auf vorhandene Logos und auf sichere Hilfeseiten', async () => {
    // Ohne Typen von Node im Projekt; der Test läuft in Node.
    const { existsSync } = (await import('node:fs' as string)) as { existsSync(path: string): boolean };
    for (const p of PROVIDERS) {
      if (p.logo) expect(existsSync(`public/logos/${p.logo}.svg`), p.name).toBe(true);
      if (p.export.help) expect(p.export.help, p.name).toMatch(/^https:\/\//);
    }
  });

  it('verspricht Abruf und direktes Einlesen nur, wo die App es kann', () => {
    expect(PROVIDERS.filter((p) => p.api).map((p) => p.name)).toEqual(['Bitget', 'Bitvavo', 'Bybit', 'Kraken', 'Kraken Futures', 'Coinbase']);
    expect(PROVIDERS.filter((p) => p.bank && p.type !== 'Bank').map((p) => p.name)).toEqual(['Trade Republic']);
    expect(PROVIDERS.filter((p) => p.type === 'Bank').every((p) => p.bank && !p.export.direct)).toBe(true);
    expect(PROVIDERS.filter((p) => p.export.direct).map((p) => p.name)).toEqual(['Trade Republic', 'Scalable Capital', 'Bitget', 'Bitvavo', 'Bybit', 'Kraken', 'Coinbase']);
    expect(apiOf('ByBit')?.key).toBe('bybit');
    expect(apiOf('kraken')?.key).toBe('kraken');
    expect(apiOf('Kraken Futures')?.key).toBe('kraken-futures');
    expect(apiOf('OKX')).toBeUndefined();
    expect(PROVIDERS.filter((p) => p.api && p.foreignApi)).toEqual([]);
  });

  it('nennt bei jedem Anbieter, wo die Kennung steht', () => {
    for (const p of PROVIDERS) expect(p.identifierHint.length, p.name).toBeGreaterThan(20);
  });
});
