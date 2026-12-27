import { TestBed } from '@angular/core/testing';
import { el, text } from '../../../testing';
import { GrindView } from '../../../core/api/forecast-api';
import { grindOf } from '../testing';
import { GrindPhases } from './grind-phases';

describe('GrindPhases', () => {
  const open = async (grind: GrindView) => {
    const fixture = TestBed.createComponent(GrindPhases);
    fixture.componentRef.setInput('grind', grind);
    fixture.componentRef.setInput('name', 'Solana');
    await fixture.whenStable();
    return fixture;
  };
  const plain = (value: string | null | undefined) => value?.replace(/\s+/g, ' ');

  it('nennt Bitcoins Phase, die Chance auf die nächste und vergleicht die früheren', async () => {
    const f = await open(grindOf());
    expect(plain(text(f, 'grind-now'))).toMatch(/Gerade Bärenmarkt.*52 % unter seinem Hoch/);
    expect(plain(text(f, 'grind-next'))).toMatch(/64 % Chance.*28 % ?\(19 bis 38 %\).*50 Tage bis 8 Monate/);
    expect(plain(text(f, 'grind-past'))).toMatch(/Apr\. bis Juni 2023.*−18 %.*−42 %.*Solana bei −31 %.*Aug\. bis Okt\. 2020/);
    expect(plain((f.nativeElement as HTMLElement).textContent!)).toContain('Fiel Bitcoin im Bullenmarkt um 18 %, verlor Solana im Mittel 40 %. Stand Bitcoin wieder am Hoch, lag Solana in 2 von 3 Fällen noch darunter.');
  });

  it('sagt, wenn gerade eine läuft, und kommt ohne Vergangenheit aus', async () => {
    const f = await open(grindOf({ phase: 'Correction', fromHigh: -0.2, next: null, past: [{ from: '2024-01-01', to: '2024-02-04', open: true, bitcoin: -0.2, coin: -0.35, coinAfter: -0.3 }] }));
    expect(plain(text(f, 'grind-now'))).toContain('Läuft gerade');
    expect(el(f, 'grind-next')).toBeNull();
    expect(plain(text(f, 'grind-past'))).toContain('34 Tage, läuft noch');
    f.componentRef.setInput('grind', grindOf({ phase: 'Rise', past: [] }));
    await f.whenStable();
    expect(el(f, 'grind-past')).toBeNull();
  });
});
