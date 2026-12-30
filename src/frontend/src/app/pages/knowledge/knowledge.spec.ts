import { KnowledgeView, MixRecord } from '../../core/api/knowledge-api';
import { el, setup, text } from '../../testing';
import { KnowledgePage } from './knowledge-page/knowledge-page';
import { linesOf, rowsOf } from './knowledge-view';

const mix = (stocks: number, growth: number, fall: number): MixRecord => ({ weights: { stocks, bonds: 1 - stocks, cash: 0, gold: 0 }, growth, swing: 0.1, fall, losses: [0.2, 0.08, 0.004, 0], oneOff: { better: 0.6, worstNow: -0.2, worstSplit: -0.1 }, path: [1, 1.31, 1.59] });
const view: KnowledgeView = {
  world: { from: '2000-07-01', to: '2026-11-01', months: 316, growth: 0.061, swing: 0.141, worst: { peak: '2000-08-01', low: '2009-02-01', fall: 0.56, back: '2014-05-01' }, inflation: 1.9 },
  mixes: { from: '2001-01-01', to: '2001-03-01', months: 2, mixes: [mix(0, 0.02, 0.05), mix(0.4, 0.05, 0.2)] },
};

describe('Geldanlage verstehen', () => {
  it('benennt Mischungen nur nach ihrem Aktienanteil', () => {
    expect(rowsOf(view.mixes)).toMatchObject([{ name: 'Ohne Aktien', text: '100 % Anleihen', fallWidth: 25 }, { name: '40 % Aktien', text: '40 % Aktien, 60 % Anleihen', growth: '5,0 %', losses: ['20 %', '8 %', 'nie', 'nie'], worstSplit: '−10 %' }]);
  });

  it('verbindet Monatsenden Tag für Tag', () => {
    const [line] = linesOf(view.mixes);
    expect(line.values.length).toBe(31 + 28 + 1);
    expect([line.values[0], line.values[1], line.values[31], line.values[59]]).toEqual([1, expect.closeTo(1.01, 6), 1.31, 1.59]);
  });

  it('sagt zuerst, dass sie für alle gleich ist, fragt nie nach eigenen Daten und empfiehlt nichts', async () => {
    const { http, create } = setup(KnowledgePage);
    const fixture = create();
    await fixture.whenStable();
    http.expectOne('/api/market/knowledge').flush(view);
    await fixture.whenStable();
    http.verify();
    expect(text(fixture, 'knowledge-same')).toContain('kennt deine Zahlen nicht und empfiehlt dir nichts');
    expect(text(fixture, 'knowledge-world')).toContain('−56 % verloren weltweite Aktien von August 2000 bis Februar 2009.');
    // Nichts ist hervorgehoben oder vorausgewählt.
    expect((fixture.nativeElement as HTMLElement).querySelector('.mixes .on, .mixes [aria-pressed]')).toBeNull();
    expect((fixture.nativeElement as HTMLElement).textContent).not.toMatch(/passt zu dir|für dich|solltest|empfehlenswert/i);
  });

  it('wartet, solange Kurse fehlen', async () => {
    const { http, create } = setup(KnowledgePage);
    const fixture = create();
    await fixture.whenStable();
    http.expectOne('/api/market/knowledge').flush(null, { status: 204, statusText: 'No Content' });
    await fixture.whenStable();
    expect(text(fixture, 'knowledge-loading')).toContain('Kurse seit 2000');
    expect(el(fixture, 'mixes')).toBeNull();
  });
});
