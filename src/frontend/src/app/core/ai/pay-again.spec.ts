import { payAgain } from './pay-again';

describe('payAgain', () => {
  const now = Date.parse('2026-12-30T12:00:00Z');
  afterEach(() => vi.restoreAllMocks());

  it('fragt nur nach, solange die letzte Prüfung keinen Tag alt ist', () => {
    const ask = vi.spyOn(window, 'confirm').mockReturnValue(false);
    expect(payAgain(undefined, now)).toBe(true);
    expect(payAgain('2026-12-29T12:00:00Z', now)).toBe(true);
    expect(ask).not.toHaveBeenCalled();
    expect(payAgain('2026-12-30T09:30:00Z', now)).toBe(false);
    expect(ask.mock.calls[0][0]).toContain('erst 2 Stunden alt');
    expect(payAgain('2026-12-30T10:55:00Z', now)).toBe(false);
    expect(ask.mock.calls[1][0]).toContain('erst eine Stunde alt');
    ask.mockReturnValue(true);
    expect(payAgain('2026-12-30T11:55:00Z', now)).toBe(true);
    expect(ask.mock.calls[2][0]).toContain('weniger als eine Stunde');
  });
});
