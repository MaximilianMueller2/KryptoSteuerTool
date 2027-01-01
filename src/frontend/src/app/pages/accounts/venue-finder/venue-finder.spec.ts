import { ComponentFixture } from '@angular/core/testing';
import { el, setup, text } from '../../../testing';
import { VenueFinder } from './venue-finder';

describe('Passende Börse finden', () => {
  function open(): ComponentFixture<VenueFinder> {
    const fixture = setup(VenueFinder).create();
    fixture.detectChanges();
    return fixture;
  }
  const click = (f: ComponentFixture<VenueFinder>, id: string) => { el(f, id)!.click(); f.detectChanges(); };
  const best = (f: ComponentFixture<VenueFinder>) => el(f, 'best')!.getAttribute('data-venue');

  it('nennt ohne Eingabe sofort einen Anbieter mit Kosten, Reserve und Stand', () => {
    const f = open();
    expect(best(f)).toBeTruthy();
    expect(text(f, 'best')).toMatch(/\d,\d\d €/);
    expect(el(f, 'reserve')!.getAttribute('data-venue')).not.toBe(best(f));
    expect(text(f, 'asof')).toContain('28.12.2026');
    expect(text(f, 'asof')).toContain('nicht der ganze Markt');
  });

  it('richtet sich nach Wohnort, Zweck und Betrag', () => {
    const f = open();
    click(f, 'home-CH');
    click(f, 'purpose-stocks');
    expect(text(f, 'best')).toContain('CHF');
    click(f, 'home-DE');
    const at = (amount: number) => { click(f, `amount-${amount}`); return text(f, 'best-cost'); };
    expect(at(100)).not.toBe(at(10_000));
    expect(el(f, 'own-wallet')).toBeNull();
    click(f, 'purpose-crypto');
    expect(el(f, 'own-wallet')).not.toBeNull();
  });

  it('sagt, für welchen Betrag die Kosten gelten, woraus sie folgen und was andere Beträge kosten', () => {
    const f = open();
    const card = el(f, 'best')!;
    expect(card.textContent).toContain('wenn du für 1.000 € kaufst');
    expect(card.querySelector('[data-testid="rate"]')!.textContent).toBe('0,25 % vom Kaufbetrag');
    const rows = [...card.querySelectorAll('[data-testid="examples"] tr')].map((r) => [...r.querySelectorAll('th, td')].map((c) => c.textContent));
    expect(rows).toEqual([['Kauf für', '10 €', '100 €', '1.000 €', '10.000 €'], ['Kosten', '0,03 €', '0,25 €', '2,50 €', '25 €']]);
  });

  it('nimmt auch einen eigenen Betrag', () => {
    const f = open();
    const own = el(f, 'amount-own') as HTMLInputElement;
    own.value = '50';
    own.dispatchEvent(new Event('change'));
    f.detectChanges();
    expect(text(f, 'best')).toContain('wenn du für 50 € kaufst');
    expect(own.value).toBe('50');
    own.value = 'viel';
    own.dispatchEvent(new Event('change'));
    f.detectChanges();
    expect(text(f, 'best')).toContain('wenn du für 50 € kaufst');
    click(f, 'amount-100');
    expect(own.value).toBe('');
  });

  it('beantwortet, was bei einer Pleite passiert, und führt zum Anlegen des Kontos', () => {
    const f = open();
    expect(text(f, 'insolvency')).toContain('gehören dir');
    expect(text(f, 'insolvency')).toContain('Verleih');
    expect(el(f, 'best-add')!.getAttribute('href')).toContain('/konten?anbieter=');
  });

  it('sagt es, wenn andere gleichauf liegen, statt einen klaren Sieger vorzutäuschen', () => {
    const f = open();
    expect(el(f, 'tied')).toBeNull();
    click(f, 'purpose-stocks');
    expect(text(f, 'tied')).toContain('Trade Republic');
    expect(text(f, 'tied')).not.toContain(best(f));
  });

  it('zeigt die übrigen Anbieter zugeklappt und nennt, wer fehlt und warum', () => {
    const f = open();
    const others = [...(f.nativeElement as HTMLElement).querySelectorAll<HTMLDetailsElement>('[data-testid="other"]')];
    expect(others.length).toBeGreaterThan(3);
    expect(others.every((o) => !o.open)).toBe(true);
    expect(text(f, 'legend')).toContain('Kosten, Schutz bei Pleite, Erreichbar im Ansturm, Passt zu dieser App');
    expect(text(f, 'left-out')).toContain('Binance');
    expect(text(f, 'left-out')).toContain('MiCA');
  });

  it('fragt nach Funktionen und empfiehlt zum Hebeln einen anderen Anbieter als zum einfachen Kaufen', () => {
    const f = open();
    expect(text(f, 'need-several')).toBe('Mehreres möglich. Ohne Auswahl geht es ums einfache Kaufen und Halten.');
    expect(el(f, 'leverage-note')).toBeNull();
    const simple = best(f);
    click(f, 'need-leverage');
    expect(el(f, 'need-leverage')!.getAttribute('aria-checked')).toBe('true');
    expect(best(f)).not.toBe(simple);
    expect(text(f, 'best')).toContain('Futures');
    expect(text(f, 'legend')).toContain('Hebel und Futures, Kosten');
    click(f, 'need-leverage');
    expect(best(f)).toBe(simple);
  });

  it('warnt beim Hebeln sichtbar und sagt, was mit Bitget ist', () => {
    const f = open();
    click(f, 'need-leverage');
    expect(text(f, 'leverage-note')).toContain('ganze Einsatz');
    expect(text(f, 'leverage-note')).toContain('Bitget');
    click(f, 'purpose-stocks');
    expect(text(f, 'leverage-note')).not.toContain('Bitget');
    expect(el(f, 'need-staking')).toBeNull();
  });

  it('sagt, was dem Ersten fehlt und wer es kann', () => {
    const f = open();
    click(f, 'home-CH');
    expect(el(f, 'gaps')).toBeNull();
    click(f, 'need-coins');
    expect(text(f, 'gaps')).toContain('Viele Coins');
  });

  it('sagt es, wenn nichts passt', () => {
    const f = open();
    click(f, 'home-CH');
    click(f, 'purpose-both');
    expect(el(f, 'reserve')).toBeNull();
    expect(el(f, 'no-reserve')).not.toBeNull();
    click(f, 'own-wallet');
    expect(el(f, 'best') ?? el(f, 'none')).not.toBeNull();
  });

  it('behält die Antworten, solange die App offen ist', () => {
    const { create } = setup(VenueFinder);
    const first = create();
    first.detectChanges();
    click(first, 'home-AT');
    first.destroy();
    const again = create();
    again.detectChanges();
    expect(el(again, 'home-AT')!.getAttribute('aria-pressed')).toBe('true');
  });
});
