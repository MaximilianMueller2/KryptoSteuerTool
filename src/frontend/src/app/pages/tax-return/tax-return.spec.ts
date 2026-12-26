import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { ProfilesPage } from './profiles-page/profiles-page';
import { ProfilePage } from './profile-page/profile-page';
import { ReturnPage } from './return-page/return-page';
import { el, setup, text } from '../../testing';
import { ProfileCard, ProfileOverview, TaxReturnView } from '../../core/api/models';

const card = (over: Partial<ProfileCard> = {}): ProfileCard => ({
  id: 'p1', kind: 'Person', displayName: 'Alex Muster', readable: true, maskedTaxId: '•••• 719', maskedTaxNumber: null, taxOffice: 'Musterstadt', legalForm: null,
  missing: [], accounts: [{ id: 'a1', name: 'Bitget', platform: 'Bitget' }], returns: [], ...over,
});
const overview = (profiles: ProfileCard[], over: Partial<ProfileOverview> = {}): ProfileOverview => ({ profiles, unassignedAccounts: [], years: [2026, 2025, 2024], ...over });

const route = (id: string | null) => [{ provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap(id ? { id } : {}) } } }];

const view = (over: Partial<TaxReturnView> = {}): TaxReturnView => ({
  id: 'r1', profileId: 'p1', profileName: 'Alex Muster', year: 2025,
  areas: [
    { area: 'CryptoSpot', selected: true, hasData: true, summary: '12 Verkäufe' }, { area: 'Futures', selected: false, hasData: false, summary: 'Keine Futures im Jahr' },
    { area: 'Employment', selected: true, hasData: false, summary: '' },
  ],
  inputs: { commuteByCar: true }, checks: [{ severity: 'Error', text: 'Im Profil fehlt noch: IBAN.', target: 'profile' }],
  estimate: null, estimateNote: 'Trage Bruttolohn und Lohnsteuer ein.', benefits: [], ideas: [],
  forms: [{ name: 'Anlage SO', title: 'Krypto', note: null, lines: [{ line: '58', label: 'Zurechnung', value: '1.990', copy: '1990', hint: null }] }],
  linesVerified: true, deadline: { mandatory: '2026-07-31', voluntary: '2029-12-31', likelyMandatory: true, mandatoryPassed: true, reason: 'Grund.' },
  filingId: null, submittedAtUtc: null, updatedAtUtc: '2026-12-25T10:00:00Z', ...over,
});

describe('ProfilesPage', () => {
  it('zeigt je Profil eine Karte mit gekürzter Steuer-ID, Jahren und Vorgabe letztes Jahr', async () => {
    const { http, create } = setup(ProfilesPage);
    const fixture = create();
    http.expectOne('/api/tax-profiles').flush(overview([
      card({ returns: [{ id: 'r1', year: 2025, updatedAtUtc: '2026-12-01T00:00:00Z', submittedAtUtc: null }] }),
      card({ id: 'p2', kind: 'Company', displayName: 'Muster GmbH', legalForm: 'GmbH', missing: ['Steuernummer'], accounts: [] }),
    ], { unassignedAccounts: [{ id: 'a2', name: 'Bitvavo', platform: 'Bitvavo' }] }));
    await fixture.whenStable();

    const person = el(fixture, 'profile-p1')!;
    expect(person.textContent).toContain('•••• 719');
    expect(person.querySelector('[data-testid="return-2025"]')?.getAttribute('href')).toBe('/steuererklaerung/r1');
    // Ein weiteres Jahr ist die Ausnahme und klappt erst auf Wunsch auf; leere Angaben fehlen ganz.
    expect(person.querySelector('[data-testid="create"]')).toBeNull();
    expect(person.textContent).not.toContain('Steuernummer');
    const company = el(fixture, 'profile-p2')!;
    expect(company.querySelector('[data-testid="create"]')).toBeNull();
    expect(company.textContent).toContain('Steuernummer');
    expect(text(fixture, 'unassigned')).toContain('Bitvavo');

    // 2025 gibt es schon, 2026 läuft noch: Vorgabe ist 2024.
    (person.querySelector('[data-testid="another"]') as HTMLButtonElement).click();
    await fixture.whenStable();
    (person.querySelector('[data-testid="create"]') as HTMLButtonElement).click();
    const request = http.expectOne('/api/tax-returns');
    expect(request.request.body).toEqual({ profileId: 'p1', year: 2024 });
  });

  it('ohne Profil führt sie zum Anlegen', async () => {
    const { http, create } = setup(ProfilesPage);
    const fixture = create();
    http.expectOne('/api/tax-profiles').flush(overview([]));
    await fixture.whenStable();
    expect(text(fixture, 'empty')).toContain('Lege zuerst dein Profil an');
    expect(el(fixture, 'new-profile')?.getAttribute('href')).toBe('/steuererklaerung/profil/neu');
  });
});

describe('ProfilePage', () => {
  it('wählt beim ersten Profil alle Konten vor und zeigt Fehler der API', async () => {
    const { http, create } = setup(ProfilePage, route(null));
    const fixture = create();
    http.expectOne('/api/accounts').flush([{ id: 'a1', name: 'Bitget', type: 'Exchange', platform: 'Bitget', country: null, subAccount: null, identifier: null }]);
    http.expectOne('/api/tax-profiles').flush(overview([]));
    await fixture.whenStable();

    const first = el(fixture, 'f-firstName') as HTMLInputElement;
    first.value = 'Alex';
    first.dispatchEvent(new Event('input'));
    (el(fixture, 'save') as HTMLButtonElement).click();
    const request = http.expectOne({ method: 'POST', url: '/api/tax-profiles' });
    expect(request.request.body).toEqual({ kind: 'Person', data: { firstName: 'Alex' }, accountIds: ['a1'] });
    request.flush({ detail: 'Die Steuer-ID stimmt nicht.' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();
    expect(text(fixture, 'error')).toContain('Die Steuer-ID stimmt nicht.');
  });
});

describe('ReturnPage', () => {
  async function open(v = view()) {
    const { http, create } = setup(ReturnPage, route('r1'));
    const fixture = create();
    http.expectOne('/api/tax-returns/r1').flush(v);
    await fixture.whenStable();
    return { http, fixture };
  }

  function type(fixture: Awaited<ReturnType<typeof open>>['fixture'], key: string, value: string): void {
    const input = el(fixture, 'in-' + key) as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('change'));
  }

  it('speichert deutsche Beträge sofort und zeigt die neue Schätzung', async () => {
    const { http, fixture } = await open();
    expect(text(fixture, 'estimate')).toContain('Trage Bruttolohn');

    type(fixture, 'grossWage', '41.234,56');
    const first = http.expectOne({ method: 'PUT', url: '/api/tax-returns/r1' });
    expect(first.request.body).toEqual({ areas: ['CryptoSpot', 'Employment'], inputs: { commuteByCar: true, grossWage: 41234.56 } });

    // Zweite Änderung während des Speicherns: erst danach und mit beiden Werten.
    type(fixture, 'wageTax', '5.000');
    http.expectNone({ method: 'PUT', url: '/api/tax-returns/r1' });
    first.flush(view());
    const second = http.expectOne({ method: 'PUT', url: '/api/tax-returns/r1' });
    expect(second.request.body.inputs).toMatchObject({ grossWage: 41234.56, wageTax: 5000 });
    second.flush(view({ estimate: { taxableIncome: 0, incomeTax: 4000, capitalTax: 0, solidarity: 0, churchTax: 0, withheld: 5000, refund: 1000 } }));
    await fixture.whenStable();
    expect(text(fixture, 'estimate')).toMatch(/Voraussichtliche Erstattung\s*1\.000 €/);
  });

  it('öffnet nur die erste Gruppe und zeigt bei den anderen, was ausgefüllt ist', async () => {
    const { fixture } = await open(view({ inputs: { commuteByCar: true, commuteDays: 200, homeOfficeDays: 10 } }));
    const groups = [...(fixture.nativeElement as HTMLElement).querySelectorAll<HTMLDetailsElement>('details.group')];
    expect(groups.map((g) => g.open)).toEqual([true, false, false]);
    expect(groups[1].querySelector('[data-testid="filled"]')?.textContent).toContain('2 ausgefüllt');
    expect(groups[0].querySelector('[data-testid="filled"]')).toBeNull();
  });

  it('führt zum Klären der Krypto-Punkte und merkt sich den Rückweg', async () => {
    const { fixture } = await open(view({ checks: [{ severity: 'Error', text: '2 Punkte in deinen Krypto-Daten noch offen.', target: 'data' }] }));
    expect(el(fixture, 'to-data')?.getAttribute('href')).toBe('/meldung/neu?jahr=2025&schritt=pruefen&zurueck=r1');
  });

  it('nimmt Unlesbares nicht an', async () => {
    const { http, fixture } = await open();
    type(fixture, 'grossWage', '-5');
    await fixture.whenStable();
    http.expectNone({ method: 'PUT', url: '/api/tax-returns/r1' });
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Bitte ohne Minuszeichen');
  });

  it('nennt Frist, fehlende Angaben, Zeilen und die Grenze beim Absenden', async () => {
    const { fixture } = await open();
    expect(text(fixture, 'check-Error')).toContain('IBAN');
    expect(text(fixture, 'deadline')).toContain('31.07.2026 abgelaufen');
    expect(text(fixture, 'form-Anlage SO')).toContain('Zeile 58');
    expect(text(fixture, 'no-direct')).toContain('Hersteller-ID');
  });

  it('blendet Angaben abgewählter Bereiche aus und behält mindestens einen Bereich', async () => {
    const { http, fixture } = await open();
    expect(el(fixture, 'in-grossWage')).not.toBeNull();
    el(fixture, 'area-Employment')!.click();
    http.expectOne({ method: 'PUT', url: '/api/tax-returns/r1' }).flush(view());
    await fixture.whenStable();
    expect(el(fixture, 'in-grossWage')).toBeNull();
    el(fixture, 'area-CryptoSpot')!.click();
    http.expectNone({ method: 'PUT', url: '/api/tax-returns/r1' });
  });
});
