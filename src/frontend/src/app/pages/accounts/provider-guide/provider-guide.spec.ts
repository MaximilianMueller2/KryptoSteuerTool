import { TestBed } from '@angular/core/testing';
import { GENERIC, PROVIDERS } from '../account-catalog';
import { ProviderGuide } from './provider-guide';
import { el, text } from '../../../testing';

async function show(name: string, showApi = true) {
  const fixture = TestBed.createComponent(ProviderGuide);
  fixture.componentRef.setInput('provider', PROVIDERS.find((p) => p.name === name) ?? GENERIC[0]);
  fixture.componentRef.setInput('name', name);
  fixture.componentRef.setInput('showApi', showApi);
  await fixture.whenStable();
  return fixture;
}

describe('ProviderGuide', () => {
  it('sagt bei unbekannten Wegen, wonach man suchen soll, statt einen Menüpfad zu erfinden', async () => {
    const fixture = await show('Dorfbank');
    expect(text(fixture, 'guide-file')).toContain('suche nach „Export“');
    expect(el(fixture, 'guide-help')).toBeNull();
  });

  it('zeigt Beispiele, deren Spaltenzahl zur Vorlage passt', async () => {
    const fixture = await show('Kraken');
    const lines = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('dd')).map((d) => d.textContent ?? '');
    expect(lines.length).toBeGreaterThan(3);
    for (const line of lines) expect(line.split(','), line).toHaveLength(9);
  });

  it('wiederholt beim angelegten Konto die API-Schritte nicht', async () => {
    const fixture = await show('Bitget', false);
    expect(el(fixture, 'guide-api')).toBeNull();
    expect(el(fixture, 'guide-no-api')).toBeNull();
  });
});
