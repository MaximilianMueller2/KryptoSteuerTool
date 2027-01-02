import { ENTRIES, find } from '../../../core/search/search-index';
import { WORDS_LIST } from '../../../core/words/glossary';
import { el, setup, text } from '../../../testing';
import { WordsPage } from './words-page';

describe('Begriffe', () => {
  const open = async (wort?: string) => {
    const fixture = setup(WordsPage).create();
    if (wort) fixture.componentRef.setInput('wort', wort);
    await fixture.whenStable();
    return fixture;
  };

  it('findet ein Wort auch unter seinem anderen Namen', async () => {
    const fixture = await open();
    const box = el(fixture, 'word-search') as HTMLInputElement;
    box.value = 'gleitender';
    box.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(text(fixture, 'word-group')).toContain('Moving Average (MA)');
    expect(fixture.nativeElement.querySelectorAll('dt').length).toBe(1);
    box.value = 'xyz';
    box.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(el(fixture, 'no-word')).not.toBeNull();
  });

  it('hebt das Wort aus der Suche hervor', async () => {
    const fixture = await open('rsi');
    expect(fixture.nativeElement.querySelector('.found dt').textContent).toBe('RSI');
  });

  it('hat eindeutige Kennungen und steht hinter den Seiten in der Suche', () => {
    expect(new Set(WORDS_LIST.map((w) => w.id)).size).toBe(WORDS_LIST.length);
    expect(find(ENTRIES, 'drawdown').find((e) => e.word)).toMatchObject({ title: 'Drawdown', link: '/begriffe', query: { wort: 'rueckschlag' } });
    expect(find(ENTRIES, 'haltefrist').map((e) => e.title).slice(0, 2)).toEqual(['Bestand', 'Haltefrist']);
  });

  it('gibt keinen Rat', () => {
    for (const w of WORDS_LIST) expect(w.text, w.id).not.toMatch(/solltest|lohnt|empfe|nutze|sichere dir/i);
  });
});
