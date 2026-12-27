import { AccountLedgerStatus } from '../../../core/api/models';
import { coverage } from './coverage';

const at = (d: string) => `${d}T00:00:00Z`;
const status = (o: Partial<AccountLedgerStatus>): AccountLedgerStatus => ({
  accountId: 'a', account: 'Kraken', platform: 'Kraken', identifier: null, transactionCount: 5, firstTransactionUtc: at('2025-01-01'), lastTransactionUtc: at('2025-04-01'),
  lastUpdatedUtc: at('2025-04-01'), state: 'Complete', completeUntilUtc: at('2025-04-01'), basis: 'File', gaps: [], nextSyncDeadlineUtc: null, hints: [], files: [], api: null, ...o,
});
const parts = (o: Partial<AccountLedgerStatus>, now = '2025-04-11') => coverage(status(o), Date.parse(at(now)))?.parts.map((p) => `${p.kind} ${Math.round(p.percent)}`);

describe('coverage', () => {
  it('zeigt bis zur letzten Datei belegt und danach offen', () => {
    expect(parts({})).toEqual(['covered 90', 'open 10']);
    expect(parts({ completeUntilUtc: at('2025-04-11') })).toEqual(['covered 100']);
  });

  it('zeichnet Lücken dazwischen und fehlende Zeit davor ein', () => {
    expect(parts({ state: 'Gap', completeUntilUtc: at('2025-01-21'), lastTransactionUtc: at('2025-04-11'), gaps: [{ fromUtc: at('2025-01-21'), toUtc: at('2025-02-10') }] }))
      .toEqual(['covered 20', 'gap 20', 'covered 60']);
    expect(parts({ historyMissingBeforeUtc: at('2025-01-01'), completeUntilUtc: at('2025-04-11') })).toEqual(['gap 8', 'covered 92']);
  });

  it('zeichnet ohne Buchungen nichts', () => {
    expect(coverage(status({ firstTransactionUtc: null, completeUntilUtc: null }), Date.now())).toBeNull();
  });
});
