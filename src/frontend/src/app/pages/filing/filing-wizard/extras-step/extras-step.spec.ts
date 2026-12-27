import { TestBed } from '@angular/core/testing';
import { ExtrasStep } from './extras-step';
import { FilingDraft } from '../../filing-draft';
import { OverviewStore } from '../../../../core/stores/overview-store';
import { el, emptyOverview, flushOverview, setup, text } from '../../../../testing';
import { AccountStats } from '../../../../core/api/models';

const bitget: AccountStats = {
  id: 'b1', name: 'Bitget', platform: 'Bitget', type: 'Exchange', transactions: 10, years: [2025], imports: 1, lastImportAtUtc: null, identifier: null,
};
const tr: AccountStats = {
  id: 't1', name: 'Trade Republic', platform: 'TradeRepublic', type: 'Broker', transactions: 5, years: [2025], imports: 1, lastImportAtUtc: null, identifier: 'Depot 123',
};

describe('ExtrasStep', () => {
  it('pflegt die Kennung je Konto fürs Kontenverzeichnis und speichert sie', async () => {
    const { http, create } = setup(ExtrasStep, [FilingDraft]);
    TestBed.inject(FilingDraft).year.set(2025);
    TestBed.inject(OverviewStore).overview.set({ ...emptyOverview, accountStats: [bitget, tr] });
    const fixture = create();
    await fixture.whenStable();

    // Nur Konten, bei denen etwas fehlt.
    expect(el(fixture, 'identifier-Trade Republic')).toBeNull();
    expect(el(fixture, 'identifier-missing')).not.toBeNull();

    const input = el(fixture, 'identifier-Bitget') as HTMLInputElement;
    input.value = 'UID 4711';
    input.dispatchEvent(new Event('input'));
    input.dispatchEvent(new Event('blur'));
    const patch = http.expectOne((r) => r.method === 'PATCH' && r.url === '/api/accounts/b1');
    expect(patch.request.body).toEqual({ identifier: 'UID 4711' });
    patch.flush({ ...bitget, identifier: 'UID 4711', country: 'SC', subAccount: null });
    flushOverview(http, { accountStats: [{ ...bitget, identifier: 'UID 4711' }, tr] });
    await fixture.whenStable();

    expect(el(fixture, 'identifier-saved-Bitget')).not.toBeNull();
  });

  it('zeigt den Reform-Entwurf erst für Jahre, die er betrifft', async () => {
    const { create } = setup(ExtrasStep, [FilingDraft]);
    const draft = TestBed.inject(FilingDraft);
    draft.year.set(2025);
    draft.reform.set(true);
    const fixture = create();
    await fixture.whenStable();
    expect(el(fixture, 'reform')).toBeNull();
    expect(draft.request().applyReform2027).toBe(false);

    draft.year.set(2027);
    await fixture.whenStable();
    expect(el(fixture, 'reform')).not.toBeNull();
  });

  it('speichert nicht, wenn sich die Kennung nicht geändert hat', async () => {
    const { http, create } = setup(ExtrasStep, [FilingDraft]);
    TestBed.inject(OverviewStore).overview.set({ ...emptyOverview, accountStats: [bitget] });
    const fixture = create();
    await fixture.whenStable();

    (el(fixture, 'identifier-Bitget') as HTMLInputElement).dispatchEvent(new Event('blur'));
    http.expectNone((r) => r.method === 'PATCH');
  });

  it('belegt den Verlustvortrag aus den Vorjahren der Daten vor', async () => {
    const { http, create } = setup(ExtrasStep, [FilingDraft]);
    const draft = TestBed.inject(FilingDraft);
    draft.year.set(2025);
    const fixture = create();
    await fixture.whenStable();

    const req = http.expectOne('/api/tax/loss-carry');
    expect(req.request.body).toEqual({ year: 2025, applyReform2027: false });
    req.flush({
      year: 2025, carryInEur: 1000.004, firstDataYear: 2023, openFindings: 0,
      years: [
        { year: 2023, carryInEur: 0, fromFiling: false, cryptoNetEur: -1000, otherPrivateSalesEur: 0, totalGainEur: -1000, belowFreigrenze: true, usedEur: 0, carryOutEur: 1000, openFindings: 0 },
        { year: 2024, carryInEur: 1000, fromFiling: false, cryptoNetEur: 200, otherPrivateSalesEur: 0, totalGainEur: 200, belowFreigrenze: true, usedEur: 0, carryOutEur: 1000, openFindings: 0 },
      ],
    });
    await fixture.whenStable();

    expect(draft.lossCarry()).toBe(1000);
    expect((el(fixture, 'extras-rare') as HTMLDetailsElement).open).toBe(true);
    expect(text(fixture, 'loss-auto-value')).toContain('1.000,00');
    expect(text(fixture, 'loss-year-2023')).toContain('-1.000,00');
    expect(el(fixture, 'loss-apply')).toBeNull();
  });

  it('überschreibt einen von Hand eingetragenen Vortrag nicht und bietet den berechneten Wert an', async () => {
    const { http, create } = setup(ExtrasStep, [FilingDraft]);
    const draft = TestBed.inject(FilingDraft);
    draft.year.set(2025);
    draft.lossCarry.set(250);
    draft.lossCarryEdited.set(true);
    const fixture = create();
    await fixture.whenStable();

    http.expectOne('/api/tax/loss-carry').flush({
      year: 2025, carryInEur: 1000, firstDataYear: 2024, openFindings: 2,
      years: [{ year: 2024, carryInEur: 0, fromFiling: false, cryptoNetEur: -1000, otherPrivateSalesEur: 0, totalGainEur: -1000, belowFreigrenze: true, usedEur: 0, carryOutEur: 1000, openFindings: 2 }],
    });
    await fixture.whenStable();

    expect(draft.lossCarry()).toBe(250);
    expect(text(fixture, 'loss-findings')).toContain('2');
    (el(fixture, 'loss-apply') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(draft.lossCarry()).toBe(1000);
    expect(draft.lossCarryEdited()).toBe(false);
  });

  it('weist darauf hin, wenn es keine Vorjahresdaten gibt', async () => {
    const { http, create } = setup(ExtrasStep, [FilingDraft]);
    TestBed.inject(FilingDraft).year.set(2024);
    const fixture = create();
    await fixture.whenStable();

    http.expectOne('/api/tax/loss-carry').flush({ year: 2024, carryInEur: 0, firstDataYear: 2024, openFindings: 0, years: [] });
    await fixture.whenStable();

    expect((el(fixture, 'extras-rare') as HTMLDetailsElement).open).toBe(false);
    expect(text(fixture, 'loss-auto')).toContain('Aus früheren Jahren sind keine Daten da');
  });
});
