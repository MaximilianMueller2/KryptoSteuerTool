import { chartView, patternOf, studyOf, zoneOf } from './testing';
import { chartGlance, shortList, theories, theoryReading } from './chart-theories';
import { PATTERNS } from './chart-readings';

const plain = (s: string) => s.replaceAll('\u00a0', ' ');
const quiet = { trend: { state: 'Mixed' as const, since: 0, breakAt: null, broken: false }, patterns: [], zones: [] };

describe('Theorien zum Chart', () => {
  it('macht aus laufenden und wartenden Mustern je eine Theorie, Laufendes zuerst', () => {
    const forming = patternOf({ id: 'DoubleTop', up: false, state: 'Forming', entry: null, trigger: 104, stop: 114, target: 96 });
    const list = theories(chartView({ ...quiet, patterns: [forming, patternOf()] }), studyOf());
    expect(list.map((t) => [t.name, t.up, t.running, t.via, t.target, t.stop])).toEqual([['Double Bottom', true, true, null, 120, 105], ['Double Top', false, false, 104, 96, 114]]);
    expect(list[0].record?.cases).toBe(200);
  });

  it('nennt immer beide Richtungen und erfindet dafür kein Muster', () => {
    const list = theories(chartView({ ...quiet, patterns: [patternOf()], levels: [{ price: 101, touches: 4, isSupport: true }], swings: [{ index: 3, price: 90, isTop: false, label: null }] }), null);
    expect(list.map((t) => [t.name, t.up, t.via, t.target])).toEqual([['Double Bottom', true, null, 120], ['Support bricht', false, 101, 90]]);
    expect(list[1].pattern).toBeNull();
    // Auch ohne weiteres Tief darunter bleibt die Marke selbst wichtig.
    const open = theories(chartView({ ...quiet, patterns: [patternOf()], swings: [] }), null);
    expect([open[1].via, open[1].target]).toEqual([101, null]);
  });

  it('zeigt ein Muster ohne feste Richtung als zwei Theorien', () => {
    const line = (a: number, b: number) => [{ index: 10, price: a, label: null }, { index: 28, price: b, label: null }];
    const triangle = patternOf({ id: 'SymmetricTriangle', up: null, state: 'Forming', entry: null, trigger: 108, stop: null, target: null, outline: [line(120, 112), line(100, 108)] });
    const list = theories(chartView({ ...quiet, patterns: [triangle] }), null);
    expect(list.map((t) => [t.up, t.via, Math.round(t.target! * 10) / 10, t.stop])).toEqual([[true, 112, 134.4, 108], [false, 108, 90, 112]]);
    expect(new Set(list.map((t) => t.key)).size).toBe(2);
  });

  it('nimmt Trend und Zone auf, gebrochene nicht', () => {
    const names = (change: Parameters<typeof chartView>[0]) => theories(chartView({ patterns: [], levels: [], swings: [], ...change }), null).map((t) => t.name);
    expect(names({})).toEqual(['Bottom Zone', 'Aufwärtstrend']);
    expect(names({ trend: { state: 'Up', since: 1, breakAt: 100, broken: true }, zones: [zoneOf({ broken: 27 })] })).toEqual([]);
  });

  it('zeigt höchstens vier, aber keine Richtung unterschlagen', () => {
    const ups = (['DoubleBottom', 'BullishBat', 'BullishFlag', 'FallingWedge', 'CupAndHandle'] as const).map((id) => patternOf({ id }));
    const down = patternOf({ id: 'DoubleTop', up: false, state: 'Forming', entry: null, trigger: 104, stop: 114, target: 96 });
    const list = shortList(theories(chartView({ ...quiet, patterns: [...ups, down] }), null));
    expect(list.length).toBe(4);
    expect(list.at(-1)!.name).toBe('Double Top');
  });

  it('fasst die Lage in einem Wort und einem Satz zusammen', () => {
    const glance = (change: Parameters<typeof chartView>[0]) => {
      const v = chartView(change);
      const g = chartGlance(v, theories(v, null));
      return [g.word, plain(g.text)];
    };
    expect(glance({ ...quiet, patterns: [patternOf()] })).toEqual(['Eher positiv', 'Double Bottom läuft. Das gilt, solange der Kurs über 105 $ bleibt.']);
    expect(glance({ patterns: [patternOf()], zones: [] })).toEqual(['Eher positiv', 'Double Bottom und Aufwärtstrend laufen. Das gilt, solange der Kurs über 105 $ bleibt.']);
    const bat = patternOf({ id: 'BearishBat', up: false, stop: 118, target: 100 });
    expect(glance({ patterns: [patternOf(), bat], zones: [] })).toEqual(['Eher positiv', 'Double Bottom und Aufwärtstrend laufen, dagegen spricht: Bearish Bat. Das gilt, solange der Kurs über 105 $ bleibt.']);
    const forming = [patternOf({ state: 'Forming', entry: null, trigger: 115, stop: 100 }), patternOf({ id: 'DoubleTop', up: false, state: 'Forming', entry: null, trigger: 104, stop: 114, target: 96 })];
    expect(glance({ ...quiet, patterns: forming })).toEqual(['Unklar', 'Gerade gibt nichts die Richtung vor. Klarer wird es über 115 $ oder unter 104 $.']);
    expect(glance({ ...quiet, patterns: [patternOf(), patternOf({ id: 'BearishBat', up: false, stop: 118, target: 100 })] })).toEqual(['Unklar', 'Die Zeichen widersprechen sich. Klarer wird es über 118 $ oder unter 105 $.']);
  });

  it('sagt, was gilt, ohne eine Quote zu erfinden', () => {
    const [up, down] = theories(chartView({ ...quiet, patterns: [patternOf(), patternOf({ id: 'DoubleTop', up: false, state: 'Forming', entry: null, trigger: 104, stop: 114, target: 96 })] }), studyOf());
    expect(plain(theoryReading(up).rate)).toBe('Ging früher in 40 % der Fälle auf, zufällige Einstiege in 35 %.');
    expect(theoryReading(up).state).toBe('läuft');
    expect(plain(theoryReading(down).state)).toBe('erst unter 104 $');
    expect(theoryReading(down).rate).toBe('Zu wenige frühere Fälle für eine Trefferquote.');
    expect(PATTERNS.DoubleTop.name).toBe(down.name);
  });
});
