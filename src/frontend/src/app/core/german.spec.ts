import { formatNumber, registerLocaleData } from '@angular/common';
import { GERMAN, signOf } from './german';

describe('Deutsche Zahlen', () => {
  it('schreiben Verluste mit einem Minuszeichen, nicht mit einem Bindestrich', () => {
    registerLocaleData(GERMAN, 'de-test');
    expect(formatNumber(-1234.56, 'de-test', '1.2-2')).toBe('−1.234,56');
    expect(formatNumber(1234.56, 'de-test', '1.2-2')).toBe('1.234,56');
  });
});

describe('Vorzeichen', () => {
  it('steht nicht vor einem Wert, der auf null rundet', () => {
    expect([-0.04, 0, 0.04].map((v) => signOf(v))).toEqual(['', '', '']);
    expect([-0.06, 0.06].map((v) => signOf(v))).toEqual(['−', '+']);
    expect(signOf(-0.4, 0)).toBe('');
  });
});
