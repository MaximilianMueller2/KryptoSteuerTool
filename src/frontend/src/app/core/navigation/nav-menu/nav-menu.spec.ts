import { el, setup } from '../../../testing';
import { NavMenu } from './nav-menu';

describe('Hauptnavigation', () => {
  function open(url: string) {
    const fixture = setup(NavMenu).create();
    fixture.componentRef.setInput('url', url);
    fixture.detectChanges();
    return fixture;
  }

  it('zeigt fünf Ziele und keine Unterseiten; die Konten stehen für sich', () => {
    const f = open('/');
    const links = [...(f.nativeElement as HTMLElement).querySelectorAll('a')];
    expect(links.map((a) => a.querySelector('span')!.textContent)).toEqual(['Überblick', 'Vermögen', 'Finanzplan', 'Steuer', 'Markt']);
    expect(links.map((a) => a.getAttribute('href'))).toEqual(['/', '/cockpit', '/finanzplan', '/steuer', '/markt']);
    expect(el(f, 'home')?.getAttribute('aria-current')).toBe('page');
    expect(el(f, 'nav-accounts')).toBeNull();
  });

  it('hebt auch auf einer Unterseite ihren Bereich hervor', () => {
    const f = open('/markt/krypto/prognose');
    expect(el(f, 'nav-market')?.getAttribute('aria-current')).toBe('true');
    expect(el(f, 'nav-tax')?.hasAttribute('aria-current')).toBe(false);
    expect(el(f, 'home')?.hasAttribute('aria-current')).toBe(false);
  });
});
