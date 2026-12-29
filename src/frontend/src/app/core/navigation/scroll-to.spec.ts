import { scrollToSection } from './scroll-to';

describe('Sprung zu einem Abschnitt', () => {
  const add = (id: string) => {
    const target = document.createElement('section');
    target.id = id;
    const jump = vi.fn();
    target.scrollIntoView = jump;
    document.body.append(target);
    return jump;
  };
  const settle = () => new Promise((r) => setTimeout(r));
  afterEach(() => document.querySelectorAll('section').forEach((s) => s.remove()));

  it('wartet, bis die Seite den Abschnitt zeigt', async () => {
    scrollToSection(document, 'spaeter');
    const jump = add('spaeter');
    await settle();
    expect(jump).toHaveBeenCalledTimes(1);
  });

  it('rückt nach, solange darüber noch etwas lädt', async () => {
    let grown: () => void = vi.fn();
    vi.stubGlobal('ResizeObserver', class { constructor(f: () => void) { grown = f; } observe = vi.fn(); disconnect() { grown = vi.fn(); } });
    const jump = add('unten');
    scrollToSection(document, 'unten');
    grown();
    expect(jump).toHaveBeenCalledTimes(1);
    const target = document.getElementById('unten')!;
    target.getBoundingClientRect = () => ({ top: 900 }) as DOMRect;
    grown();
    expect(jump).toHaveBeenCalledTimes(2);
    document.dispatchEvent(new Event('pointerdown'));
    target.getBoundingClientRect = () => ({ top: 1500 }) as DOMRect;
    grown();
    expect(jump).toHaveBeenCalledTimes(2);
    vi.unstubAllGlobals();
  });

  it('lässt die Seite stehen, wenn man sie inzwischen selbst bewegt', async () => {
    scrollToSection(document, 'zu-spaet');
    document.dispatchEvent(new Event('wheel'));
    const jump = add('zu-spaet');
    await settle();
    expect(jump).not.toHaveBeenCalled();
  });
});
