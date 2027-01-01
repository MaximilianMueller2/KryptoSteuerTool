interface Files { readFileSync(path: string, encoding: string): string; readdirSync(path: string, options: { recursive: boolean; encoding: string }): string[] }
const { readFileSync, readdirSync } = (await import('node:fs' as string)) as Files;

const files = (ending: string): { name: string; text: string }[] =>
  readdirSync('src', { recursive: true, encoding: 'utf8' }).filter((f) => f.endsWith(ending)).map((name) => ({ name, text: readFileSync(`src/${name}`, 'utf8') }));

/** Regeln einer Datei: Auswahl und Inhalt, ohne Kommentare und Verschachtelung. */
const rules = (scss: string): { selector: string; body: string }[] =>
  [...scss.replace(/\/\*[\s\S]*?\*\/|\/\/.*/g, '').matchAll(/([^{};]+)\{([^{}]*)\}/g)].map((m) => ({ selector: m[1].trim(), body: m[2] }));

/** Hält docs/35-design.md fest, damit neue Seiten nicht wieder anders aussehen als die übrigen. */
describe('Design', () => {
  const styles = files('.scss');

  it('kennt nur wenige Eckenradien', () => {
    const allowed = new Set(['0', '2px', '4px', '8px', '12px', '14px', '50%']);
    const odd = styles.flatMap((f) => [...f.text.matchAll(/border-radius: ?([^;}]+)/g)].filter((m) => m[1].trim().split(/\s+/).some((r) => !allowed.has(r))).map((m) => `${f.name}: ${m[1]}`));
    expect(odd).toEqual([]);
  });

  it('hebt Flächen unter dem Zeiger überall gleich leicht hervor', () => {
    const odd = styles.flatMap((f) => rules(f.text).filter((r) => r.selector.includes(':hover') && !/\.on\b|\.main\b|\.active\b/.test(r.selector) && /background:(?! ?(?:var\(--ks-hover|none))/.test(r.body)).map((r) => `${f.name}: ${r.selector}`));
    expect(odd).toEqual([]);
  });

  it('lässt Zeilen mit Trennlinie eckig bis zum Rand der Karte laufen', () => {
    const rows = styles.flatMap((f) => rules(f.text).filter((r) => r.body.includes('var(--ks-row)')).map((r) => ({ f, row: r.selector.split(',').map((s) => s.replace(/:hover|:focus-visible/g, '').trim()) })));
    expect(rows.length).toBeGreaterThan(8);
    const round = rows.flatMap(({ f, row }) => rules(f.text).filter((r) => r.selector.split(',').some((s) => row.includes(s.trim())) && /border-radius:(?! ?0)/.test(r.body)).map((r) => `${f.name}: ${r.selector}`));
    expect(round).toEqual([]);
  });

  it('nutzt für mehrere Antworten überall dieselbe Auswahl mit Kästchen', () => {
    const own = /mat-button-toggle-group[^>]*\bmultiple\b|mat-chip-listbox|selected \? 'check_circle'/g;
    expect(files('.html').flatMap((f) => [...f.text.matchAll(own)].map((m) => `${f.name}: ${m[0]}`))).toEqual([]);
  });

  // Das Zeichen für KI steht nur am Knopf in der Kopfzeile, dort auf ausdrücklichen Wunsch.
  it('verzichtet auf verspielte Symbole', () => {
    const playful = /(?:<mat-icon[^>]*>|icon: ?'|icon=")(savings|auto_awesome|lightbulb|celebration|rocket\w*|emoji_\w+|bolt|local_fire_department|star|favorite)\b/g;
    expect(files('.html').concat(files('.ts')).filter((f) => !f.name.endsWith('.spec.ts') && !f.name.endsWith('ai-button.html')).flatMap((f) => [...f.text.matchAll(playful)].map((m) => `${f.name}: ${m[1]}`))).toEqual([]);
  });
});

export {};
