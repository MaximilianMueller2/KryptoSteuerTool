import { formatNumber, registerLocaleData } from '@angular/common';
import { GERMAN } from './german';

describe('Deutsche Zahlen', () => {
  it('schreiben Verluste mit einem Minuszeichen, nicht mit einem Bindestrich', () => {
    registerLocaleData(GERMAN, 'de-test');
    expect(formatNumber(-1806.23, 'de-test', '1.2-2')).toBe('−1.806,23');
    expect(formatNumber(1806.23, 'de-test', '1.2-2')).toBe('1.806,23');
  });
});
