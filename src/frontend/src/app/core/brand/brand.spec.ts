import { el, setup, text } from '../../testing';
import { Brand } from './brand';

describe('Logo', () => {
  it('zeigt Zeichen, Name und Slogan und führt zum Überblick', () => {
    const f = setup(Brand).create();
    f.detectChanges();
    expect(text(f, 'brand')).toContain('Benouly');
    expect(text(f, 'brand')).toContain('Total Financial Control');
    expect(el(f, 'brand')!.getAttribute('href')).toBe('/');
    expect(el(f, 'brand')!.getAttribute('aria-label')).toBe('Benouly FA, zum Überblick');
    expect(el(f, 'brand')!.querySelector('img')!.getAttribute('src')).toBe('benouly.svg');
  });
});
