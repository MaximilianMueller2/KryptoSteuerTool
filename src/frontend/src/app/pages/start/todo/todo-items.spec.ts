import { HintsView } from '../../../core/api/finance-api';
import { Holding } from '../../../core/api/models';
import { StaleAccount } from '../../../core/freshness/stale-accounts';
import { TaxStep } from '../../tax-overview/tax-steps';
import { TodoInput, todoItems } from './todo-items';

const step = (id: TaxStep['id'], done: boolean, link: string): TaxStep => ({ id, done, link: [link], title: id === 'crypto' ? 'Krypto prüfen' : id, text: '', state: '', tone: 'open', action: '' });
const hints = (change: Partial<HintsView> = {}): HintsView => ({ bank: true, free: null, readyFrom: null, last: null, hints: [], refreshing: false, ...change }) as HintsView;
const none: TodoInput = { year: 2025, steps: [step('data', true, '/konten')], holdings: [], stale: [], hints: hints() };
const stale = (reason: StaleAccount['reason']): StaleAccount => ({ id: reason, name: 'Börse', platform: 'Börse', reason, text: '' });

describe('Zu erledigen', () => {
  it('nennt nichts, wenn nichts offen ist oder die Zahlen noch fehlen', () => {
    expect(todoItems(none)).toEqual([]);
    expect(todoItems({ ...none, steps: null, hints: null })).toEqual([]);
  });

  it('führt von ungeklärten Ausgaben direkt zur Liste', () => {
    const [item] = todoItems({ ...none, hints: { ...none.hints!, unclear: { count: 2, spent: 90 } } });
    expect(item).toEqual({ id: 'unclear', text: '2 Ausgaben noch nicht zugeordnet', why: 'Zusammen 90,00 €. Bis dahin fehlen sie in den Kategorien.', link: ['/finanzplan'], query: { ansicht: 'ungeklaert' }, urgent: false });
  });

  it('sammelt Offenes aus allen Bereichen, Dringendes zuerst', () => {
    const holding = (asset: string, open: boolean) => ({ asset, open }) as Holding;
    const items = todoItems({
      ...none, steps: [step('data', true, '/konten'), step('crypto', false, '/meldung/neu'), step('return', false, '/steuererklaerung')],
      holdings: [{ ...holding('AAA', true), gap: { kind: 'NegativeHolding', year: 2024, asset: 'AAA' } }, { ...holding('AAA', true), gap: { kind: 'NegativeHolding', year: 2024, asset: 'AAA' } }, { ...holding('BBB', true), gap: { kind: 'MissingPrice', year: 2025, asset: 'DDD' } }, holding('CCC', false)], stale: [stale('old'), stale('failed')], hints: hints({ bank: false }),
    });
    expect(items.map((i) => i.text)).toEqual(['AAA: Kauf fehlt', 'BBB: wartet auf DDD, Euro-Kurs fehlt', 'Börse: Abruf gestört', 'Börse: vielleicht nicht aktuell', 'Kein Bankkonto verbunden', 'Steuer 2025: Krypto prüfen']);
    expect(items.at(-1)?.link).toEqual(['/meldung/neu']);
    // Jeder Punkt führt genau dorthin, wo man ihn klärt.
    expect(items[0].query).toEqual({ schritt: 'pruefen', coin: 'AAA', jahr: 2024 });
    expect(items[1].query).toEqual({ schritt: 'pruefen', coin: 'DDD', jahr: 2025 });
    expect(items[2].query).toEqual({ konto: 'failed' });
  });

  it('nennt drei mit Namen und fasst den Rest zusammen', () => {
    const items = todoItems({ ...none, holdings: ['A', 'B', 'C', 'D', 'E'].map((asset) => ({ asset, open: true }) as Holding) });
    expect(items.map((i) => i.text)).toEqual(['A: Punkt offen', 'B: Punkt offen', 'C: Punkt offen', '2 weitere Coins mit offenen Punkten']);
  });

  it('übernimmt die Hinweise des Finanzplans mit ihrer Stelle', () => {
    const items = todoItems({ ...none, hints: hints({ hints: [{ id: 'double:x', kind: 'Double', name: 'Laden', amount: 12, day: '2026-12-01', likely: false, idea: null }] }) });
    expect(items).toEqual([{ id: 'double:x', text: 'Vielleicht doppelt bezahlt: Laden', why: expect.stringContaining('12'), link: ['/finanzplan'], query: { ansicht: 'regelmaessig', eintrag: 'double:x' }, urgent: true }]);
  });
});
