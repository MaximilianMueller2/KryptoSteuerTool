import { formatAmount, parseAmount } from './money';

describe('parseAmount', () => {
  it.each([
    ['41.234,56', 41234.56], ['41234,5', 41234.5], ['41.234', 41234], ['41234.56', 41234.56], ['1.234.567,00 €', 1234567], ['-200', -200], ['−5,10', -5.1], ['', null],
  ])('%s', (text, value) => expect(parseAmount(text as string)).toBe(value));

  it.each(['abc', '1,234,5', '12.34.5', '1,234.56'])('%s ist kein Betrag', (text) => expect(parseAmount(text)).toBeUndefined());

  it('zeigt Beträge deutsch', () => {
    expect(formatAmount(41234.5)).toBe('41.234,50');
    expect(formatAmount(200)).toBe('200');
    expect(formatAmount(null)).toBe('');
  });
});
