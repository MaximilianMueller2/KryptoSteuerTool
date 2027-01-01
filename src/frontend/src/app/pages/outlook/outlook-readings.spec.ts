import { horizonOf, outlookView } from './testing';
import { amountsOf, buyOf, factorsOf, hiddenReading, mainHorizon, rangesOf, swingReading, tilesOf } from './outlook-readings';

const plain = (s: string | undefined) => s?.replace(/\s/g, ' ');

describe('Deutungen der Kursprognose', () => {
  it('nennt ohne eigenen Preis den Abstand zu heute und sonst gerundete Preise', () => {
    const index = amountsOf(outlookView());
    expect(plain(index.span(87, 127))).toBe('−13 % bis +27 %');
    expect(plain(index.zone(null, 45))).toBe('−55 % und tiefer');
    expect(plain(index.price(100.2))).toBe('±0 %');
    expect(index.now).toBe('');

    const gold = amountsOf(outlookView({ unit: 'Unze', price: 3369 }));
    expect(plain(gold.now)).toBe('3.370 €');
    expect(plain(gold.span(2931, 4279))).toBe('2.930 – 4.280 €');
    expect(plain(gold.zone(null, 2500))).toBe('unter 2.500 €');
    expect(gold.note).toBe('Gerechnet ab dem Schlusskurs vom 24.12.2026. Preise je Unze.');
    expect(plain(amountsOf(outlookView({ unit: 'Kilogramm', price: 0.3127, currency: 'USD' })).now)).toBe('0,31 $');
  });

  it('spricht für ein Jahr oder den längsten kürzeren Zeitraum', () => {
    const v = outlookView();
    expect(mainHorizon(v)!.months).toBe(12);
    const short = outlookView({ outlook: { ...v.outlook, horizons: [horizonOf(1), horizonOf(3), horizonOf(12, { state: 'Unsure', range: null }), horizonOf(24)] } });
    expect(mainHorizon(short)!.months).toBe(3);
    expect(tilesOf(short)[0].title).toBe('In 3 Monaten');
    const none = outlookView({ outlook: { ...v.outlook, horizons: [horizonOf(1, { state: 'Thin', range: null, record: null })] } });
    expect(mainHorizon(none)).toBeNull();
  });

  it('gibt nur verlässliche Spannen weiter und sagt, was fehlt', () => {
    const ranges = rangesOf(outlookView());
    expect(ranges.map((r) => r.days)).toEqual([30, 90, 180, 365, 730]);
    expect(ranges[3].prices.map(Math.round)).toEqual([87, 98, 109, 119, 127]);
    expect(hiddenReading(outlookView())).toBe('Für 3 Jahre trafen die Spannen früher nicht verlässlich genug. Für 5 Jahre reicht die Geschichte nicht.');
    const all = outlookView({ outlook: { ...outlookView().outlook, horizons: [horizonOf(1, { state: 'Thin' }), horizonOf(12, { state: 'Thin' })] } });
    expect(hiddenReading(all)).toBe('Die Kursgeschichte ist noch für jeden Zeitraum zu kurz.');
    const two = outlookView({ outlook: { ...outlookView().outlook, horizons: [horizonOf(12), horizonOf(24, { state: 'Thin' }), horizonOf(36, { state: 'Thin' }), horizonOf(60, { state: 'Thin' })] } });
    expect(hiddenReading(two)).toBe('Für 2 Jahre, 3 Jahre und 5 Jahre reicht die Geschichte nicht.');
  });

  it('ordnet die Schwankung ein', () => {
    const swing = (now: number) => swingReading(outlookView({ outlook: { ...outlookView().outlook, swing: now } }))!.name;
    expect([swing(0.3), swing(0.2), swing(0.1)]).toEqual(['unruhig', 'wie üblich', 'ruhig']);
    expect(swingReading(outlookView({ outlook: { ...outlookView().outlook, swing: null } }))).toBeNull();
  });

  it('nennt die günstige Zone als Preis oder als Abstand', () => {
    const tile = (v = outlookView()) => { const t = tilesOf(v).find((x) => x.view === 'kaufen')!; return plain(`${t.value}, ${t.about}`); };
    expect(tile()).toBe('ab −36 %, gegenüber heute');
    expect(tile(outlookView({ unit: 'Barrel' }))).toBe('ab 64,00 €, −36 % bis dahin');
    const buy = outlookView().buy!;
    expect(tile(outlookView({ buy: { ...buy, zone: 0 } }))).toContain('Zone 1 von 3');
    expect(tile(outlookView({ buy: { ...buy, trust: 'None' } }))).toContain('keine verlässliche');
    expect(buyOf(outlookView({ buy: null }))).toBeNull();
    expect(buyOf(outlookView())!.hits![0]).toBeCloseTo(0.46);
  });

  it('lässt den Schnitt von 200 Wochen nur dort zählen, wo er half', () => {
    const counts = (kind: 'stocks' | 'commodities', monthly: boolean, id = '') => factorsOf(kind, monthly, id).filter((f) => f.counts).map((f) => f.name);
    expect(counts('stocks', false)).toEqual(['Anstieg aller Aktienmärkte', 'Schwankung']);
    expect(counts('commodities', false)).toEqual(['Schwankung']);
    expect(counts('commodities', true)).toEqual(['Schwankung', '200-Week MA']);
    expect(counts('commodities', false, 'oil')).toEqual(['Schwankung', 'Öllager der USA']);
    expect(counts('commodities', false, 'gas')).toEqual(['Schwankung']);
  });
});
