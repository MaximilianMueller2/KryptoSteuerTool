import { TestBed } from '@angular/core/testing';
import { GENERIC, PROVIDERS } from '../../account-catalog';
import { FileGuide } from './file-guide';
import { el } from '../../../../testing';

async function show(name: string) {
  const fixture = TestBed.createComponent(FileGuide);
  fixture.componentRef.setInput('provider', PROVIDERS.find((p) => p.name === name) ?? GENERIC[0]);
  fixture.componentRef.setInput('name', name);
  await fixture.whenStable();
  return fixture;
}

describe('FileGuide', () => {
  it('sagt bei unbekannten Wegen, wonach man suchen soll, statt einen Menüpfad zu erfinden', async () => {
    const fixture = await show('Dorfbank');
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('suche nach „Export“');
    expect(el(fixture, 'guide-help')).toBeNull();
  });

  it('zeigt Beispiele, deren Spaltenzahl zur Vorlage passt', async () => {
    const fixture = await show('OKX');
    const lines = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('dd')).map((d) => d.textContent ?? '');
    expect(lines.length).toBeGreaterThan(3);
    for (const line of lines) expect(line.split(','), line).toHaveLength(10);
  });
});
