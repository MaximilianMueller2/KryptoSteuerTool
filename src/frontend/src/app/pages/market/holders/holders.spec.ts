import { setup, text } from '../../../testing';
import { marketView } from '../testing';
import { Holders } from './holders';

describe('Wale und Kleinanleger', () => {
  it('nennt Adressen, Veränderung und Anteil je Größenklasse', async () => {
    const fixture = setup(Holders).create();
    fixture.componentRef.setInput('view', marketView());
    await fixture.whenStable();
    expect(text(fixture, 'holders')).toContain('mehr als 10.000 BTC');
    expect(text(fixture, 'holder-addresses')).toContain('93−1');
    expect(text(fixture, 'holders')).toContain('+3,4 %');
    expect(fixture.nativeElement.textContent).toContain('93 Adressen halten jeweils mehr als 10.000 Bitcoin, zusammen 30 % aller Coins.');
  });
});
