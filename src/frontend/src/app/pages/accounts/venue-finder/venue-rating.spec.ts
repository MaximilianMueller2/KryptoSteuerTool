import { knownProvider } from '../account-catalog';
import { Feature, Home, LEFT_OUT, Need, VENUES, Venue } from './venues';
import { NEEDS, Wishes, criteria, feeFor, moneyText, rank, rateText, reserveFor } from './venue-rating';

const wishes = (w: Partial<Wishes> = {}): Wishes => ({ home: 'DE', purpose: 'crypto', amount: 1000, priority: 'balanced', wallet: false, needs: [], ...w });
const venue = (name: string, v: Partial<Venue> = {}): Venue => ({
  name, system: name, licence: 'Aufsicht', crypto: { homes: ['DE'], fee: { percent: 0.25 }, how: '', wallet: true }, cash: 'separate', safety: '', stress: { level: null, text: '' }, sources: [{ title: 'Quelle', url: 'https://example.org' }], ...v,
});
const names = (w: Partial<Wishes> = {}, venues = VENUES) => rank(wishes(w), venues).map((r) => r.venue.name);

describe('Gebühr', () => {
  it('rechnet Prozentsatz, festen Betrag, Mindestgebühr und Zuschlag für kleine Aufträge', () => {
    expect(feeFor({ percent: 0.25 }, 1000)).toBeCloseTo(2.5);
    expect(feeFor({ percent: 0.25, fixed: 4.9 }, 1000)).toBeCloseTo(7.4);
    expect(feeFor({ percent: 0.05, min: 1.25 }, 1000)).toBeCloseTo(1.25);
    expect(feeFor({ percent: 0.05, min: 1.25 }, 10_000)).toBeCloseTo(5);
    const small = { fixed: 0, small: { below: 500, extra: 1 } };
    expect(feeFor(small, 499)).toBe(1);
    expect(feeFor(small, 500)).toBe(0);
  });
});

describe('Gebühr in Worten', () => {
  it('sagt, ob es ein Anteil oder ein fester Betrag ist', () => {
    expect(rateText({ percent: 0.25 }, 'DE')).toBe('0,25 % vom Kaufbetrag');
    expect(rateText({ fixed: 1 }, 'DE')).toBe('1,00 € je Kauf, egal wie groß');
    expect(rateText({ fixed: 0 }, 'DE')).toBe('kostenlos');
    expect(rateText({ fixed: 4.9, percent: 0.25 }, 'DE')).toBe('4,90 € plus 0,25 % vom Kaufbetrag');
    expect(rateText({ fixed: 0, small: { below: 500, extra: 1 } }, 'DE')).toBe('kostenlos ab 500 €, darunter 1,00 € je Kauf');
    expect(rateText({ percent: 0.18, min: 1.75, capPercent: 1 }, 'DE')).toBe('0,18 % vom Kaufbetrag, mindestens 1,75 €, höchstens 1 %');
    expect(rateText({ steps: [{ upTo: 500, fee: 3 }, { upTo: Infinity, fee: 9 }] }, 'CH')).toBe('je nach Kaufbetrag 3,00 CHF bis 9,00 CHF');
  });

  it('zeigt winzige Beträge nie als 0', () => {
    expect(moneyText(0.004, 'DE')).toBe('unter 1 Cent');
    expect(moneyText(0, 'DE')).toBe('0,00 €');
  });
});

describe('Rangfolge', () => {
  it('zeigt nur, was es am Wohnort für den Zweck gibt', () => {
    expect(names()).toContain('Bitvavo');
    expect(names()).not.toContain('ING');
    expect(names({ home: 'CH' })).not.toContain('Bitvavo');
    expect(names({ purpose: 'stocks' })).not.toContain('Bitvavo');
    for (const r of rank(wishes({ purpose: 'both' }), VENUES)) expect(r.venue.crypto && r.venue.stocks, r.venue.name).toBeTruthy();
  });

  it('lässt auf Wunsch nur Anbieter mit belegter Auszahlung auf die eigene Wallet übrig', () => {
    const list = [venue('Ja'), venue('Nein', { crypto: { homes: ['DE'], fee: { percent: 0 }, how: '', wallet: false } }), venue('Offen', { crypto: { homes: ['DE'], fee: { percent: 0 }, how: '', wallet: null } })];
    expect(names({}, list)).toHaveLength(3);
    expect(names({ wallet: true }, list)).toEqual(['Ja']);
    // Bei Aktien gibt es keine Wallet; der Wunsch spielt dann keine Rolle.
    expect(names({ wallet: true, purpose: 'stocks' })).toContain('ING');
  });

  it('gewichtet, was dir am wichtigsten ist', () => {
    const cheap = venue('Billig', { crypto: { homes: ['DE'], fee: { percent: 0.1 }, how: '', wallet: true }, stress: { level: 1, text: '' } });
    const steady = venue('Stabil', { crypto: { homes: ['DE'], fee: { percent: 1 }, how: '', wallet: true }, stress: { level: 2, text: '' } });
    const safe = venue('Sicher', { crypto: { homes: ['DE'], fee: { percent: 1 }, how: '', wallet: true }, cash: 'guarantee', stress: { level: 1, text: '' } });
    expect(names({ priority: 'cost' }, [steady, safe, cheap])[0]).toBe('Billig');
    expect(names({ priority: 'safety' }, [steady, cheap, safe])[0]).toBe('Sicher');
    expect(names({ priority: 'stress' }, [safe, cheap, steady])[0]).toBe('Stabil');
  });

  it('wertet Unbelegtes nie als gut', () => {
    const open = venue('Offen');
    const proven = venue('Belegt', { stress: { level: 2, text: '' } });
    expect(names({}, [open, proven])).toEqual(['Belegt', 'Offen']);
    expect(criteria(open, wishes()).find((c) => c.id === 'stress')?.level).toBeNull();
  });

  it('nennt einen unbekannten Kursaufschlag und stuft die Kosten dann nie als niedrig ein', () => {
    const hidden = venue('Aufschlag', { crypto: { homes: ['DE'], fee: { fixed: 1 }, spread: true, how: '', wallet: true } });
    const cost = criteria(hidden, wishes()).find((c) => c.id === 'cost')!;
    expect(cost.level).toBe(2);
    expect(rank(wishes(), [hidden])[0].cost).toEqual({ crypto: 1, stocks: null, open: true });
  });

  it('bewertet den Steuerabzug nur bei Aktien und nur, wo er belegt ist', () => {
    const ids = (w: Partial<Wishes>, name: string) => criteria(VENUES.find((v) => v.name === name)!, wishes(w)).map((c) => [c.id, c.level]);
    expect(ids({ purpose: 'stocks' }, 'ING')).toContainEqual(['tax', 3]);
    expect(ids({ purpose: 'stocks' }, 'Interactive Brokers')).toContainEqual(['tax', 1]);
    expect(ids({}, 'Bitvavo').map(([id]) => id)).not.toContain('tax');
    expect(ids({ purpose: 'stocks', home: 'CH' }, 'Interactive Brokers').map(([id]) => id)).not.toContain('tax');
  });
});

describe('Benötigte Funktionen', () => {
  const offer = (percent: number, can?: Partial<Record<Need, Feature>>) => ({ crypto: { homes: ['DE', 'AT'] as Home[], fee: { percent }, how: '', wallet: true, can } });
  const futures = venue('Futures', offer(1, { leverage: { level: 3, text: 'Futures bis 10-fach.' } }));
  const margin = venue('Kredit', offer(1, { leverage: { level: 2, text: 'Kredithandel.' } }));
  const none = venue('Billig', offer(0, { leverage: { level: 1, text: 'Kein Hebel.' } }));
  const open = venue('Offen', offer(0));

  it('stellt den nach vorn, der nachweislich kann, was gebraucht wird, auch wenn er teurer ist', () => {
    expect(names({}, [futures, margin, none])[0]).toBe('Billig');
    expect(names({ needs: ['leverage'] }, [none, open, margin, futures]).slice(0, 2)).toEqual(['Futures', 'Kredit']);
  });

  it('stellt volle Funktionen vor eingeschränkte, aber nie vor jemanden, der alles kann', () => {
    const cheapMargin = venue('Kredit billig', { ...offer(0, { leverage: { level: 2, text: 'Kredit.' }, staking: { level: 2, text: 'Wenig.' } }), cash: 'guarantee' });
    const fullButGap = venue('Lücke', offer(0, { leverage: { level: 3, text: 'Futures.' } }));
    expect(names({ needs: ['leverage'] }, [cheapMargin, futures])[0]).toBe('Futures');
    expect(names({ needs: ['leverage', 'staking'] }, [fullButGap, cheapMargin])[0]).toBe('Kredit billig');
  });

  it('nennt, was fehlt oder nicht belegt ist, und wertet beides nicht als vorhanden', () => {
    const missing = (v: Venue) => rank(wishes({ needs: ['leverage', 'staking'] }), [v])[0].missing;
    expect(missing(futures)).toEqual([{ id: 'staking', label: 'Staking', absent: false }]);
    expect(missing(none)).toEqual([{ id: 'leverage', label: 'Hebel und Futures', absent: true }, { id: 'staking', label: 'Staking', absent: false }]);
    expect(rank(wishes(), [none])[0].missing).toEqual([]);
  });

  it('zeigt gebrauchte Funktionen zuerst und nur, wenn sie gewählt sind', () => {
    expect(criteria(futures, wishes()).map((c) => c.id)).not.toContain('leverage');
    expect(criteria(futures, wishes({ needs: ['leverage'] }))[0]).toEqual({ id: 'leverage', label: 'Hebel und Futures', level: 3, text: 'Futures bis 10-fach.' });
    expect(criteria(none, wishes({ needs: ['leverage'] }))[0].word).toBe('fehlt');
  });

  it('verlangt bei „beides“ die Funktion auf beiden Seiten', () => {
    const half = venue('Halb', { ...offer(1, { orders: { level: 1, text: 'Nur sofort.' } }), stocks: { homes: ['DE'], fee: { fixed: 1 }, how: '', can: { orders: { level: 3, text: 'Stop-Loss.' } } } });
    const c = criteria(half, wishes({ purpose: 'both', needs: ['orders'] }))[0];
    expect(c.level).toBe(1);
    expect(c.text).toBe('Krypto: Nur sofort. Aktien: Stop-Loss.');
    expect(criteria(half, wishes({ purpose: 'stocks', needs: ['orders'] }))[0].level).toBe(3);
  });

  it('beachtet Wohnorte, an denen es die Funktion nicht gibt, und übergeht, was zum Zweck nicht passt', () => {
    const v = venue('Teils', offer(1, { plan: { level: 3, text: 'Sparplan.', except: ['AT'] } }));
    expect(criteria(v, wishes({ needs: ['plan'] }))[0].level).toBe(3);
    expect(criteria(v, wishes({ needs: ['plan'], home: 'AT' }))[0].level).toBe(1);
    // Staking gibt es bei Aktien nicht; die Antwort von vorher zählt dann nicht mit.
    for (const r of rank(wishes({ purpose: 'stocks', needs: ['staking'] }), VENUES)) expect(r.missing, r.venue.name).toEqual([]);
  });

  it('empfiehlt zum Hebeln eine Börse mit zugelassenen Futures statt Bitvavo', () => {
    for (const home of ['DE', 'AT', 'EEA'] as const) {
      const list = rank(wishes({ home, needs: ['leverage'] }), VENUES);
      expect(list[0].criteria[0], home).toMatchObject({ id: 'leverage', level: 3 });
      expect(list.slice(0, 3).map((r) => r.venue.name).sort(), home).toEqual(['Coinbase', 'Kraken', 'OKX']);
    }
  });

  it('beschreibt jede angegebene Funktion und bietet nur passende an', () => {
    for (const v of VENUES) for (const side of [v.crypto, v.stocks]) for (const [need, f] of Object.entries(side?.can ?? {})) {
      expect(f.text, `${v.name} ${need}`).toMatch(/\.$/);
      expect(NEEDS.find((n) => n.id === need)!.purposes, `${v.name} ${need}`).toContain(side === v.crypto ? 'crypto' : 'stocks');
    }
  });
});

describe('Passt zu dieser App', () => {
  it('verspricht den Abruf einer Kryptobörse nie für Aktien', () => {
    const kraken = VENUES.find((v) => v.name === 'Kraken')!;
    const app = (purpose: Wishes['purpose']) => criteria(kraken, wishes({ purpose })).find((c) => c.id === 'app')!;
    expect(app('crypto')).toMatchObject({ level: 3, text: 'Buchungen kommen von selbst in die App.' });
    expect(app('both')).toMatchObject({ level: 2, text: 'Krypto kommt von selbst in die App, Aktien nicht.' });
    expect(app('stocks').level).toBe(1);
  });
});

describe('Reservekonto', () => {
  it('nimmt den nächstbesten Anbieter mit eigener Technik', () => {
    const list = rank(wishes(), [venue('A', { system: 'Bank' }), venue('B', { system: 'Bank' }), venue('C')]);
    expect(list.map((r) => r.venue.name)).toEqual(['A', 'B', 'C']);
    expect(reserveFor(list)?.venue.name).toBe('C');
    expect(reserveFor(list.slice(0, 2))).toBeNull();
  });
});

describe('Angaben zu den Anbietern', () => {
  it('belegt jeden Anbieter mit Quellen und findet ihn in der Liste zum Anlegen', () => {
    for (const v of VENUES) {
      expect(v.sources.length, v.name).toBeGreaterThan(0);
      for (const s of v.sources) expect(s.url, v.name).toMatch(/^https:\/\//);
      expect(knownProvider(v.name)?.name, v.name).toBe(v.name);
      expect(v.crypto || v.stocks, v.name).toBeTruthy();
    }
    expect(new Set(VENUES.map((v) => v.name)).size).toBe(VENUES.length);
  });

  it('hat für jeden Wohnort und Zweck eine Empfehlung mit Reserve', () => {
    for (const home of ['DE', 'AT', 'CH', 'EEA'] as const)
      for (const purpose of ['crypto', 'stocks', 'both'] as const) {
        const list = rank(wishes({ home, purpose }), VENUES);
        expect(list.length, `${home} ${purpose}`).toBeGreaterThan(0);
      }
  });

  it('nennt Anbieter ohne Zulassung mit Grund und Quelle und empfiehlt sie nie', () => {
    expect(LEFT_OUT.map((l) => l.name)).toEqual(expect.arrayContaining(['Binance', 'Bitget']));
    for (const l of LEFT_OUT) {
      expect(l.reason && l.source.url, l.name).toBeTruthy();
      if (l.purposes.includes('crypto')) expect(names(), l.name).not.toContain(l.name);
    }
  });
});
