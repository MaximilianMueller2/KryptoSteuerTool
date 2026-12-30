import { HintsView } from '../../../core/api/finance-api';
import { Holding } from '../../../core/api/models';
import { StaleAccount } from '../../../core/freshness/stale-accounts';
import { TaxStep } from '../../tax-overview/tax-steps';
import { TodoInput, todoItems } from './todo-items';

const step = (id: TaxStep['id'], done: boolean, link: string): TaxStep => ({ id, done, link: [link], title: '', text: '', state: '', tone: 'open', action: '' });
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
    expect(item).toEqual({ id: 'unclear', text: '2 Ausgaben noch nicht zugeordnet', link: ['/finanzplan'], query: { ansicht: 'ungeklaert' }, urgent: false });
  });

  it('sammelt Offenes aus allen Bereichen, Dringendes zuerst', () => {
    const holding = (asset: string, open: boolean) => ({ asset, open }) as Holding;
    const items = todoItems({
      ...none, steps: [step('data', true, '/konten'), step('crypto', false, '/meldung/neu'), step('return', false, '/steuererklaerung')],
      holdings: [holding('AAA', true), holding('AAA', true), holding('BBB', true), holding('CCC', false)], stale: [stale('old'), stale('newer'), stale('failed')], hints: hints({ bank: false }),
    });
    expect(items.map((i) => i.text)).toEqual(['Krypto: 2 Coins unvollständig', '1 Konto: Abruf gestört', '2 Konten vielleicht nicht aktuell', 'Kein Bankkonto verbunden', 'Steuer 2025: 2 Schritte offen']);
    expect(items.at(-1)?.link).toEqual(['/meldung/neu']);
  });

  it('übernimmt die Hinweise des Finanzplans mit ihrer Stelle', () => {
    const items = todoItems({ ...none, hints: hints({ hints: [{ id: 'double:x', kind: 'Double', name: 'Laden', amount: 12, day: '2026-12-01', likely: false, idea: null }] }) });
    expect(items).toEqual([{ id: 'double:x', text: 'Vielleicht doppelt bezahlt: Laden', link: ['/finanzplan'], query: { ansicht: 'regelmaessig' }, urgent: true }]);
  });
});
