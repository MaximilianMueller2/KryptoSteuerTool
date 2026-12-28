import { knownProvider } from '../account-catalog';
import { LEFT_OUT, VENUES, Venue } from './venues';
import { Wishes, criteria, feeFor, rank, reserveFor } from './venue-rating';

const wishes = (w: Partial<Wishes> = {}): Wishes => ({ home: 'DE', purpose: 'crypto', amount: 1000, priority: 'balanced', wallet: false, ...w });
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
