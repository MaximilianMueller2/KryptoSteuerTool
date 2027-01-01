import { el, setup, text } from '../../../../testing';
import { SyncRuns } from './sync-runs';

it('lädt das Protokoll erst beim Öffnen und fasst gleiche Abrufe zusammen', async () => {
  const { http, create } = setup(SyncRuns);
  const fixture = create();
  fixture.componentRef.setInput('accountId', 'a');
  await fixture.whenStable();
  http.expectNone('/api/connections/a/runs');
  const details = el(fixture, 'sync-runs') as HTMLDetailsElement;
  details.open = true;
  details.dispatchEvent(new Event('toggle'));
  await fixture.whenStable();
  const run = { startedAtUtc: '2026-12-29T08:00:00Z', lastAtUtc: '2026-12-29T09:00:00Z', count: 12, new: 0, duplicates: 3, errors: 0, problem: null };
  http.expectOne('/api/connections/a/runs').flush([{ ...run, problem: 'Bitget ist nicht erreichbar.', count: 1 }, { ...run, startedAtUtc: '2026-12-29T07:00:00Z' }, { ...run, startedAtUtc: '2026-12-28T07:00:00Z', count: 1, new: 3 }]);
  await fixture.whenStable();
  expect(text(fixture, 'sync-runs')).toMatch(/nicht erreichbar.*nichts Neues · 12-mal seit.*3 neue Buchungen/);
});
