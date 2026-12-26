import { AiRange } from '../../core/api/ai-api';
import { outcomeText, recordText, shift } from './ai-readings';
import { analysisOf } from './testing';

const plain = (text: string) => text.replace(/\s/g, ' ');

describe('KI in der Prognose in Worten', () => {
  it('vergleicht nach 90 Tagen mit beiden Angaben', () => {
    expect(outcomeText(analysisOf())).toBeNull();
    const text = plain(outcomeText(analysisOf({ outcome: { direction: 'down', change: -14.25 } }))!);
    expect(text).toContain('−14,3 %, also „Fallend“');
    expect(text).toContain('die KI 25 % angegeben, die App 24 %');
  });

  it('sagt, wie die KI eine Spanne verändert', () => {
    const range = (low: number, middle: number, high: number): AiRange => ({ days: 30, low, middle, high, reason: null });
    const app = range(80, 100, 125);
    expect(shift(app, range(80, 100.2, 125))).toBe('Unverändert übernommen.');
    expect(plain(shift(app, range(75, 95, 117.2)))).toBe('Mitte 5,0 % tiefer.');
    expect(shift(app, range(70, 100, 140))).toBe('Breitere Spanne.');
    expect(plain(shift(app, range(95, 105, 115)))).toBe('Mitte 5,0 % höher, engere Spanne.');
  });

  it('nennt ehrlich, wer näher lag, und warnt bei wenigen Fällen', () => {
    const r = { provider: 'gemini' as const, checks: 6, aiInside: 5, appInside: 4, aiError: 0.041, appError: 0.052 };
    expect(plain(recordText('Gemini', r))).toBe('Gemini lag näher am späteren Kurs: Gemini im Schnitt 4,1 % daneben, die App 5,2 %. In der Spanne lag er bei Gemini 5-mal, bei der App 4-mal von 6. Das sind zu wenige Fälle für ein Urteil.');
    expect(recordText('Gemini', { ...r, aiError: 0.07, checks: 30 })).toMatch(/^Die App allein lag näher.*30\.$/);
    expect(recordText('Gemini', { ...r, aiError: 0.0525 })).toMatch(/^Beide lagen gleich nah/);
  });
});
