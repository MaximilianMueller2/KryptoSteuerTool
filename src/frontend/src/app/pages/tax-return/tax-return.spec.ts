import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { ProfilesPage } from './profiles-page/profiles-page';
import { ProfilePage } from './profile-page/profile-page';
import { ReturnPage } from './return-page/return-page';
import { el, setup, text } from '../../testing';
import { ProfileCard, ProfileData, ProfileDetail, ProfileOverview, TaxReturnView, WageDocument, WageMonthState, WageView } from '../../core/api/models';

const card = (over: Partial<ProfileCard> = {}): ProfileCard => ({
  id: 'p1', kind: 'Person', displayName: 'Alex Muster', readable: true, maskedTaxId: '•••• 719', maskedTaxNumber: null, taxOffice: 'Musterstadt', legalForm: null,
  missing: [], accounts: [{ id: 'a1', name: 'Bitget', platform: 'Bitget' }], returns: [], ...over,
});
const overview = (profiles: ProfileCard[], over: Partial<ProfileOverview> = {}): ProfileOverview => ({ profiles, unassignedAccounts: [], years: [2026, 2025, 2024], ...over });

const route = (id: string | null, query: Record<string, string> = {}, params = new BehaviorSubject(convertToParamMap(id ? { id } : {}))) =>
  [{ provide: ActivatedRoute, useValue: { paramMap: params, snapshot: { paramMap: params.value, queryParamMap: convertToParamMap(query) } } }];

/** Zwölf Monate als Kürzel: d = da, i = enthalten, f = fehlt, k = kein Job, s = später. */
const wages = (over: Partial<WageView> = {}, months = 'ffffffffffff'): WageView => {
  const states: Record<string, WageMonthState> = { d: 'Payslip', i: 'Included', f: 'Missing', k: 'NoJob', s: 'Later' };
  const list = [...months].map((c, i) => ({ month: i + 1, state: states[c] }));
  return { months: list, missing: list.filter((m) => m.state === 'Missing').map((m) => m.month), values: {}, unrecognised: [], source: null, parallelJobs: false, notes: [], documents: [], ...over };
};
const slip = (over: Partial<WageDocument> = {}): WageDocument => ({
  id: 'd1', fileName: 'maerz.pdf', uploadedAtUtc: '2026-01-10T10:00:00Z',
  entries: [{ kind: 'Payslip', year: 2025, fromMonth: 3, toMonth: 3, figures: { GrossWage: 3000, WageTax: 160 }, yearFigures: { GrossWage: 9000, WageTax: 480 }, notes: [], needsReview: false, corrected: false }], used: true, ...over,
});

const view = (over: Partial<TaxReturnView> = {}): TaxReturnView => ({
  id: 'r1', profileId: 'p1', profileName: 'Alex Muster', year: 2025,
  areas: [
    { area: 'CryptoSpot', selected: true, hasData: true, summary: '12 Verkäufe' }, { area: 'Futures', selected: false, hasData: false, summary: 'Keine Futures im Jahr' },
    { area: 'Employment', selected: true, hasData: false, summary: '' },
  ],
  inputs: { commuteByCar: true }, checks: [{ severity: 'Error', text: 'Im Profil fehlt noch: IBAN.', target: 'profile' }],
  estimate: null, estimateNote: 'Trage Bruttolohn und Lohnsteuer ein.', benefits: [], ideas: [],
  forms: [{ name: 'Anlage SO', title: 'Krypto', note: null, lines: [{ line: '58', label: 'Zurechnung', value: '1.990', copy: '1990', hint: null }] }],
  linesVerified: true, wages: wages(), deadline: { mandatory: '2026-07-31', voluntary: '2029-12-31', likelyMandatory: true, mandatoryPassed: true, reason: 'Grund.' },
  filingId: null, submittedAtUtc: null, updatedAtUtc: '2026-12-25T10:00:00Z', ...over,
});

describe('ProfilesPage', () => {
  it('zeigt je Profil eine Karte mit gekürzter Steuer-ID, Jahren und Vorgabe letztes Jahr', async () => {
    const { http, create } = setup(ProfilesPage);
    const fixture = create();
    http.expectOne('/api/tax-profiles').flush(overview([
      card({ returns: [{ id: 'r1', year: 2025, updatedAtUtc: '2026-12-01T00:00:00Z', submittedAtUtc: null, progress: 40 }] }),
      card({ id: 'p2', kind: 'Company', displayName: 'Muster GmbH', legalForm: 'GmbH', missing: ['Steuernummer'], accounts: [] }),
    ], { unassignedAccounts: [{ id: 'a2', name: 'Bitvavo', platform: 'Bitvavo' }] }));
    await fixture.whenStable();

    const person = el(fixture, 'profile-p1')!;
    expect(person.textContent).toContain('•••• 719');
    expect(text(fixture, 'progress-2025')).toContain('40 %');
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

  it('ohne Profil genügen Name und Jahr, um anzufangen', async () => {
    const { http, create } = setup(ProfilesPage);
    const fixture = create();
    http.expectOne('/api/tax-profiles').flush(overview([], { unassignedAccounts: [{ id: 'a2', name: 'Bitvavo', platform: 'Bitvavo' }] }));
    await fixture.whenStable();
    expect(el(fixture, 'new-profile')?.getAttribute('href')).toBe('/steuererklaerung/profil/neu');
    expect((el(fixture, 'start') as HTMLButtonElement).disabled).toBe(true);
    for (const [id, value] of [['start-first', 'Alex'], ['start-last', ' Muster ']]) {
      const input = el(fixture, id) as HTMLInputElement;
      input.value = value;
      input.dispatchEvent(new Event('input'));
    }
    await fixture.whenStable();
    const go = vi.spyOn(fixture.debugElement.injector.get(Router), 'navigate').mockResolvedValue(true);
    el(fixture, 'start')!.click();
    const profile = http.expectOne({ method: 'POST', url: '/api/tax-profiles' });
    expect(profile.request.body).toEqual({ kind: 'Person', data: { firstName: 'Alex', lastName: 'Muster' }, accountIds: ['a2'] });
    profile.flush({ id: 'p9' });
    const created = http.expectOne('/api/tax-returns');
    expect(created.request.body).toEqual({ profileId: 'p9', year: 2025 });
    created.flush({ id: 'r9' });
    expect(go).toHaveBeenCalledWith(['/steuererklaerung', 'r9']);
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

  it('übernimmt für die zweite Person eines Paares das Gemeinsame, aber nicht den Nachnamen', async () => {
    const { http, create } = setup(ProfilePage, route(null, { mit: 'p1' }));
    const fixture = create();
    http.expectOne('/api/accounts').flush([]);
    http.expectOne('/api/tax-profiles').flush(overview([card()]));
    http.expectOne('/api/tax-profiles/p1').flush({
      id: 'p1', kind: 'Person', displayName: 'Alex Muster', accountIds: [], data: { firstName: 'Alex', lastName: 'Muster', maritalStatus: 'married', marriedSince: '2020-05-02', city: 'Musterstadt' },
    });
    await fixture.whenStable();
    expect(el(fixture, 'couple')).not.toBeNull();
    (el(fixture, 'save') as HTMLButtonElement).click();
    expect(http.expectOne({ method: 'POST', url: '/api/tax-profiles' }).request.body.data)
      .toEqual({ maritalStatus: 'married', partnerId: 'p1', marriedSince: '2020-05-02', city: 'Musterstadt' });
  });
});

describe('ReturnPage', () => {
  const person = (data: ProfileData = {}, id = 'p1'): ProfileDetail => ({ id, kind: 'Person', displayName: 'Alex Muster', data, accountIds: ['a1'] });

  /** Öffnet die Seite mit allen Feldern; `questions` lässt die geführten Fragen stehen. */
  async function open(v = view(), questions: ProfileData | null = null) {
    const { http, create } = setup(ReturnPage, route('r1'));
    const fixture = create();
    http.expectOne('/api/tax-returns/r1').flush(v);
    http.expectOne('/api/tax-profiles/p1').flush(person(questions ?? {}));
    await fixture.whenStable();
    if (!questions) await toFields(fixture);
    return { http, fixture };
  }

  async function toFields(fixture: { whenStable(): Promise<unknown> } & Parameters<typeof el>[0]): Promise<void> {
    el(fixture, 'to-list')?.click();
    await fixture.whenStable();
    el(fixture, 'all-fields')!.click();
    await fixture.whenStable();
  }

  /** Wechselt zu „Ergebnis“ (1) oder „Abgabe“ (2). */
  async function part(fixture: { whenStable(): Promise<unknown> } & Parameters<typeof el>[0], index: number): Promise<void> {
    el(fixture, 'part-' + index)!.click();
    await fixture.whenStable();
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
    second.flush(view({ estimate: { taxableIncome: 0, incomeTax: 4000, capitalTax: 0, solidarity: 0, churchTax: 0, withheld: 5000, refund: 1000, persons: 1 } }));
    await fixture.whenStable();
    expect(text(fixture, 'estimate')).toMatch(/Voraussichtliche Erstattung\s*1\.000 €/);
  });

  const estimate = (refund: number, persons = 1) => ({ taxableIncome: 0, incomeTax: 4000, capitalTax: 0, solidarity: 0, churchTax: 0, withheld: 5000, refund, persons });
  const couple = { partnerProfileId: 'p2', partnerName: 'Kim', partnerReturnId: 'r2', separate: false, joint: estimate(1500, 2), ownRefund: 1200, partnerRefund: -300, partnerOpen: 2 };

  it('vergleicht gemeinsam und einzeln und merkt sich die Wahl für beide', async () => {
    const { http, fixture } = await open(view({ estimate: estimate(1500, 2), couple }));
    expect(text(fixture, 'estimate')).toMatch(/Erstattung, gemeinsam\s*1\.500 €/);
    expect(text(fixture, 'other-person')).toContain('2 offen');
    await part(fixture, 1);
    expect(text(fixture, 'joint')).toContain('+1.500 €');
    expect(text(fixture, 'separate')).toContain('+900 €');
    expect(text(fixture, 'couple-difference')).toContain('600 €');

    el(fixture, 'separate')!.querySelector('input')!.click();
    const request = http.expectOne({ method: 'PUT', url: '/api/tax-returns/r1/assessment' });
    expect(request.request.body).toEqual({ separate: true });
    request.flush(view({ estimate: estimate(1200), couple: { ...couple, separate: true } }));
    await fixture.whenStable();
    expect(text(fixture, 'estimate')).not.toContain('gemeinsam');
  });

  it('legt die Angaben der anderen Person an und lädt sie beim Wechsel neu', async () => {
    const params = new BehaviorSubject(convertToParamMap({ id: 'r1' }));
    const { http, create } = setup(ReturnPage, route('r1', {}, params));
    const fixture = create();
    http.expectOne('/api/tax-returns/r1').flush(view({ couple: { ...couple, partnerReturnId: null, joint: null, partnerRefund: null } }));
    http.expectOne('/api/tax-profiles/p1').flush(person());
    await fixture.whenStable();
    await part(fixture, 1);
    expect(text(fixture, 'joint')).toContain('Es fehlen noch Angaben');
    const go = vi.spyOn(fixture.debugElement.injector.get(Router), 'navigate').mockResolvedValue(true);
    (el(fixture, 'start-partner') as HTMLButtonElement).click();
    const request = http.expectOne('/api/tax-returns');
    expect(request.request.body).toEqual({ profileId: 'p2', year: 2025 });
    request.flush({ id: 'r2' });
    expect(go).toHaveBeenCalledWith(['/steuererklaerung', 'r2']);

    params.next(convertToParamMap({ id: 'r2' }));
    http.expectOne('/api/tax-returns/r2').flush(view({ id: 'r2', profileName: 'Kim Muster', profileId: 'p2', inputs: { grossWage: 20000 } }));
    http.expectOne('/api/tax-profiles/p2').flush(person({}, 'p2'));
    await fixture.whenStable();
    await toFields(fixture);
    type(fixture, 'wageTax', '100');
    expect(http.expectOne({ method: 'PUT', url: '/api/tax-returns/r2' }).request.body.inputs).toEqual({ grossWage: 20000, wageTax: 100 });
  });

  it('öffnet nur die Gruppe, die Belege nicht füllen, und zeigt bei den anderen, was ausgefüllt ist', async () => {
    const { fixture } = await open(view({ inputs: { commuteByCar: true, commuteDays: 200, homeOfficeDays: 10 } }));
    const groups = [...(fixture.nativeElement as HTMLElement).querySelectorAll<HTMLDetailsElement>('details.group')];
    expect(groups.map((g) => g.open)).toEqual([false, true, false, false]);
    expect(groups[1].querySelector('[data-testid="filled"]')?.textContent).toContain('2 ausgefüllt');
    expect(groups[0].querySelector('[data-testid="filled"]')).toBeNull();
  });

  it('zeigt Beträge aus den Belegen, lässt sie überschreiben und wieder übernehmen', async () => {
    const { http, fixture } = await open(view({ wages: wages({ values: { GrossWage: 9000, WageTax: 480.5 }, documents: [slip()] }, 'iidfffffffff') }));
    expect((el(fixture, 'in-grossWage') as HTMLInputElement).value).toBe('9.000');
    expect(text(fixture, 'missing')).toContain('April bis Dezember');
    expect(el(fixture, 'preliminary')).toBeNull();
    expect(text(fixture, 'filled')).toContain('2 ausgefüllt');

    type(fixture, 'grossWage', '9.100');
    const put = http.expectOne({ method: 'PUT', url: '/api/tax-returns/r1' });
    expect(put.request.body.inputs).toEqual({ commuteByCar: true, grossWage: 9100 });
    put.flush(view({ inputs: { commuteByCar: true, grossWage: 9100 }, wages: wages({ values: { GrossWage: 9000, WageTax: 480.5 }, documents: [slip()] }) }));
    await fixture.whenStable();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Laut Beleg 9.000 €');
    el(fixture, 'use-found')!.click();
    const reset = http.expectOne({ method: 'PUT', url: '/api/tax-returns/r1' });
    expect(reset.request.body.inputs.grossWage).toBeNull();
    reset.flush(view());
  });

  it('stellt nach dem Leeren den Betrag aus dem Beleg wieder her', async () => {
    const { http, fixture } = await open(view({ wages: wages({ values: { GrossWage: 9000 }, documents: [slip()] }) }));
    type(fixture, 'grossWage', '');
    expect((el(fixture, 'in-grossWage') as HTMLInputElement).value).toBe('9.000');
    http.expectOne({ method: 'PUT', url: '/api/tax-returns/r1' }).flush(view());
  });

  it('zeigt beim Vergleichen das Foto neben den Beträgen', async () => {
    const entry = { ...slip().entries[0], scanned: true, needsReview: true, notes: ['Aus einem Bild gelesen.'] };
    const { http, fixture } = await open(view({ wages: wages({ documents: [slip({ fileName: 'maerz.JPG', entries: [entry] })] }) }));
    expect(text(fixture, 'attention')).toContain('1 prüfen');
    el(fixture, 'edit-d1')!.click();
    await fixture.whenStable();
    expect(el(fixture, 'wage-picture')?.getAttribute('src')).toBe('/api/tax-returns/r1/wage-documents/d1/file');
    el(fixture, 'wage-save')!.click();
    expect(http.expectOne({ method: 'PUT', url: '/api/tax-returns/r1/wage-documents/d1' }).request.body.entries[0].figures).toEqual({ GrossWage: 3000, WageTax: 160 });
  });

  function choose(fixture: Awaited<ReturnType<typeof open>>['fixture'], ...names: string[]): void {
    const input = el(fixture, 'wage-files') as HTMLInputElement;
    Object.defineProperty(input, 'files', { configurable: true, value: names.map((n) => new File(['%PDF-'], n)) });
    input.dispatchEvent(new Event('change'));
  }

  it('lädt Belege hoch, meldet Probleme und fragt nach dem Passwort', async () => {
    const { http, fixture } = await open();
    choose(fixture, 'maerz.pdf', 'april.pdf');
    http.expectOne('/api/tax-returns/r1/wage-documents').flush({
      files: [{ fileName: 'maerz.pdf', status: 'Added', text: 'März 2025 gelesen.' }, { fileName: 'april.pdf', status: 'PasswordNeeded', text: 'Diese Datei ist mit einem Passwort geschützt.' }],
      profile: ['Steuer-ID'],
    });
    http.expectOne('/api/tax-returns/r1').flush(view({ wages: wages({ values: { GrossWage: 9000 }, documents: [slip()] }, 'iidfffffffff') }));
    await fixture.whenStable();
    expect(text(fixture, 'wage-result')).toContain('März 2025 gelesen.');
    expect(text(fixture, 'wage-result')).toContain('Im Steuerprofil ergänzt: Steuer-ID.');
    expect(text(fixture, 'month-1')).toContain('enthalten');

    (el(fixture, 'wage-password') as HTMLInputElement).value = '17051990';
    el(fixture, 'wage-unlock')!.click();
    const again = http.expectOne('/api/tax-returns/r1/wage-documents');
    expect((again.request.body as FormData).get('password')).toBe('17051990');
    expect((again.request.body as FormData).getAll('files')).toHaveLength(2);
    again.flush({ files: [], profile: [] });
    http.expectOne('/api/tax-returns/r1').flush(view());
  });

  it('nennt die Schätzung einen Zwischenstand, solange Monate fehlen, und lässt entbehrliche Belege ruhen', async () => {
    const estimate = { taxableIncome: 0, incomeTax: 4000, capitalTax: 0, solidarity: 0, churchTax: 0, withheld: 5000, refund: 1000, persons: 1 };
    const { fixture } = await open(view({ estimate, wages: wages({ values: { GrossWage: 9000, WageReplacement: 0 }, documents: [slip({ entries: [], used: false })] }) }));
    expect(text(fixture, 'preliminary')).toContain('Zwischenstand');
    expect(el(fixture, 'attention')).toBeNull();
    expect(text(fixture, 'doc-d1')).toContain('nicht mehr nötig');
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="filled"]')).toHaveLength(1);
  });

  it('merkt sich Monate ohne Job', async () => {
    const { http, fixture } = await open(view({ inputs: { monthsWithoutJob: [2] }, wages: wages({}, 'fkffffffffff') }));
    el(fixture, 'month-1')!.click();
    const put = http.expectOne({ method: 'PUT', url: '/api/tax-returns/r1' });
    expect(put.request.body.inputs.monthsWithoutJob).toEqual([1, 2]);
    put.flush(view());
  });

  it('lässt nicht lesbare Belege selbst ausfüllen', async () => {
    const { http, fixture } = await open(view({ wages: wages({ documents: [slip({ entries: [] })] }) }));
    expect(text(fixture, 'attention')).toContain('1 prüfen');
    el(fixture, 'edit-d1')!.click();
    await fixture.whenStable();
    expect((el(fixture, 'wage-save') as HTMLButtonElement).disabled).toBe(true);
    const gross = el(fixture, 'wage-0-grossWage') as HTMLInputElement;
    gross.value = '3.000';
    gross.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    el(fixture, 'wage-save')!.click();
    const put = http.expectOne({ method: 'PUT', url: '/api/tax-returns/r1/wage-documents/d1' });
    expect(put.request.body).toEqual({ entries: [{ kind: 'Payslip', year: 2025, fromMonth: 1, toMonth: 1, figures: { GrossWage: 3000 }, yearFigures: null }] });
    put.flush(view({ wages: wages({ documents: [slip()] }) }));
    await fixture.whenStable();
    expect(el(fixture, 'wage-save')).toBeNull();
    expect(text(fixture, 'doc-d1')).toContain('Abrechnung März');
  });

  it('führt zum Klären der Krypto-Punkte und merkt sich den Rückweg', async () => {
    const { fixture } = await open(view({ checks: [{ severity: 'Error', text: '2 Punkte in deinen Krypto-Daten noch offen.', target: 'data' }] }));
    await part(fixture, 1);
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
    await part(fixture, 1);
    expect(text(fixture, 'check-Error')).toContain('IBAN');
    await part(fixture, 2);
    expect(text(fixture, 'deadline')).toContain('31.07.2026 abgelaufen');
    expect(text(fixture, 'form-Anlage SO')).toContain('Zeile 58');
  });

  it('zeigt „Direkt senden“ gesperrt mit Grund, und mit Zulassung sendet der Knopf', async () => {
    const { fixture } = await open(view({ direct: { available: false, reason: 'Diese App hat noch keine Hersteller-ID.', receipt: null } }));
    await part(fixture, 2);
    expect((el(fixture, 'send') as HTMLButtonElement).disabled).toBe(true);
    expect(text(fixture, 'direct-why')).toMatch(/Noch nicht verfügbar\..*Hersteller-ID.*Mein ELSTER/);
    TestBed.resetTestingModule();

    const allowed = await open(view({ direct: { available: true, reason: null, receipt: null } }));
    await part(allowed.fixture, 2);
    vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    el(allowed.fixture, 'send')!.click();
    allowed.http.expectNone('/api/tax-returns/r1/send');
    el(allowed.fixture, 'send')!.click();
    allowed.http.expectOne('/api/tax-returns/r1/send').flush(view({ submittedAtUtc: '2026-06-01T10:00:00Z', direct: { available: true, reason: null, receipt: { sentAtUtc: '2026-06-01T10:00:00Z', ticket: 'erfunden-1' } } }));
    await allowed.fixture.whenStable();
    expect(text(allowed.fixture, 'submitted')).toContain('erfunden-1');
    expect(el(allowed.fixture, 'undo')).toBeNull();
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

  it('behält begonnene Lohnbeträge, wenn die Steuererklärung nebenher speichert', async () => {
    const { http, fixture } = await open(view({ wages: wages({ documents: [slip()] }) }));
    el(fixture, 'edit-d1')!.click();
    await fixture.whenStable();
    const gross = () => el(fixture, 'wage-0-grossWage') as HTMLInputElement;
    gross().value = '3.210';
    gross().dispatchEvent(new Event('change'));
    type(fixture, 'wageTax', '500');
    await fixture.whenStable();
    http.expectOne({ method: 'PUT', url: '/api/tax-returns/r1' }).flush(view({ inputs: { wageTax: 500 }, wages: wages({ documents: [slip()] }) }));
    await fixture.whenStable();
    expect(gross().value).toContain('3.210');
    expect((el(fixture, 'wage-save') as HTMLButtonElement).disabled).toBe(false);
  });

  const complete: ProfileData = { firstName: 'Alex', lastName: 'Muster', birthDate: '1990-01-01', street: 'Weg', houseNumber: '1', postalCode: '12345', city: 'Musterstadt', state: 'BY', maritalStatus: 'single', religion: 'VD', taxId: '86095742719', iban: 'DE02120300000000202051' };
  const put = (http: Awaited<ReturnType<typeof open>>['http']) => http.expectOne({ method: 'PUT', url: '/api/tax-returns/r1' });
  const at = (fixture: Awaited<ReturnType<typeof open>>['fixture'], id: string) => expect(el(fixture, 'question-' + id), id).not.toBeNull();

  it('stellt eine Frage nach der anderen und speichert jede Antwort sofort', async () => {
    const { http, fixture } = await open(view({ inputs: { answers: { income: 'done', children: 'no', wages: 'later', equipment: 'no', training: 'no', union: 'no', otherwork: 'no', savingsbonus: 'no', benefits: 'no' } } }), complete);
    // Bekanntes aus dem Profil und schon Gesehenes kommt nicht noch einmal.
    at(fixture, 'commute');
    expect(el(fixture, 'question-next')).toBeNull();
    el(fixture, 'answer-no')!.click();
    let request = put(http);
    expect(request.request.body.inputs.answers).toMatchObject({ income: 'done', children: 'no', wages: 'later', commute: 'no' });
    expect(request.request.body.inputs.progress).toBeGreaterThan(0);
    // Private Ausgaben zählen immer mit, sobald jemand die Fragen beantwortet.
    expect(request.request.body.areas).toContain('Expenses');
    request.flush(view({ inputs: request.request.body.inputs }));
    await fixture.whenStable();

    at(fixture, 'homeoffice');
    el(fixture, 'answer-yes')!.click();
    await fixture.whenStable();
    el(fixture, 'week-2')!.click();
    request = put(http);
    expect(request.request.body.inputs).toMatchObject({ homeOfficeDays: 92, answers: { homeoffice: 'yes' } });
    request.flush(view({ inputs: request.request.body.inputs }));
    await fixture.whenStable();
    at(fixture, 'homeoffice');
  });

  it('fragt ein Kapitel zuerst gesammelt und danach nur nach dem, was zutrifft', async () => {
    const { http, fixture } = await open(view({ inputs: { answers: { income: 'done', children: 'no', wages: 'later' } } }), complete);
    expect(text(fixture, 'bundle')).toContain('Was du nicht antippst, gilt als Nein.');
    expect(text(fixture, 'question-next')).toBe('Nichts davon');
    for (const id of ['commute', 'training', 'savingsbonus']) el(fixture, `tick-${id}`)!.click();
    await fixture.whenStable();
    expect(text(fixture, 'question-next')).toBe('Weiter');
    el(fixture, 'question-next')!.click();
    let request = put(http);
    expect(request.request.body.inputs).toMatchObject({ savingsBonus: true, answers: { commute: 'later', homeoffice: 'no', equipment: 'no', training: 'later', union: 'no', savingsbonus: 'yes', benefits: 'no' } });
    request.flush(view({ inputs: request.request.body.inputs }));
    await fixture.whenStable();

    // Das Ja steht schon, es fehlen nur die Angaben.
    at(fixture, 'commute');
    expect(el(fixture, 'answer-yes')!.getAttribute('aria-pressed')).toBe('true');
    el(fixture, 'question-next')!.click();
    request = put(http);
    request.flush(view({ inputs: request.request.body.inputs }));
    await fixture.whenStable();
    at(fixture, 'training');
  });

  it('merkt die ganze Sammelfrage für später vor', async () => {
    const { http, fixture } = await open(view({ inputs: { answers: { income: 'done', children: 'no', wages: 'later' } } }), complete);
    el(fixture, 'later')!.click();
    const request = put(http);
    expect(request.request.body.inputs.answers).toMatchObject({ commute: 'later', benefits: 'later' });
    request.flush(view({ inputs: request.request.body.inputs }));
    await fixture.whenStable();
    expect(el(fixture, 'bundle')).not.toBeNull();
    expect(el(fixture, 'tick-commute')).toBeNull();
    expect(el(fixture, 'tick-donations') ?? el(fixture, 'tick-basicpension')).not.toBeNull();
  });

  it('entfernt bei „Nein“ die Beträge und stellt sie bei „Ja“ wieder her', async () => {
    const { http, fixture } = await open(view({ inputs: { donations: 50, answers: { income: 'done' } } }), complete);
    el(fixture, 'to-list')!.click();
    await fixture.whenStable();
    expect(text(fixture, 'answer-donations')).toContain('50 €');
    el(fixture, 'answer-donations')!.click();
    await fixture.whenStable();
    el(fixture, 'answer-no')!.click();
    let request = put(http);
    expect(request.request.body.inputs).toMatchObject({ donations: null, answers: { donations: 'no' } });
    request.flush(view({ inputs: request.request.body.inputs }));
    await fixture.whenStable();
    el(fixture, 'to-list')!.click();
    await fixture.whenStable();
    el(fixture, 'answer-donations')!.click();
    await fixture.whenStable();
    el(fixture, 'answer-yes')!.click();
    request = put(http);
    expect(request.request.body.inputs.donations).toBe(50);
    request.flush(view());
  });

  it('merkt ein Ja ohne Betrag für später vor', async () => {
    const { http, fixture } = await open(view({ inputs: { answers: { income: 'done', children: 'no', wages: 'later', commute: 'no', homeoffice: 'no', union: 'no', otherwork: 'no', savingsbonus: 'no', benefits: 'no' } } }), complete);
    at(fixture, 'equipment');
    el(fixture, 'answer-yes')!.click();
    await fixture.whenStable();
    expect(el(fixture, 'no-amount')).not.toBeNull();
    el(fixture, 'question-next')!.click();
    const request = put(http);
    expect(request.request.body.inputs.answers.equipment).toBe('later');
    request.flush(view({ inputs: request.request.body.inputs }));
    await fixture.whenStable();
    at(fixture, 'training');
  });

  it('fragt bei Kindern nur, was zum Alter passt, und nimmt mehrere auf', async () => {
    const small = { name: 'Mia', birthDate: '2018-05-04', otherParent: 'Elsewhere' as const };
    const grown = { name: 'Ben', birthDate: '2004-05-04', otherParent: 'Elsewhere' as const, trainingMonths: 12 };
    const { http, fixture } = await open(view({ inputs: { children: [small, grown], answers: { income: 'done' } } }), complete);
    // Was schon eingetragen ist, gilt als beantwortet.
    el(fixture, 'to-list')!.click();
    await fixture.whenStable();
    expect(text(fixture, 'answer-children')).toContain('Mia, Ben');
    el(fixture, 'answer-children')!.click();
    await fixture.whenStable();
    const rows = [...(fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="child"]')];
    const has = (row: Element, id: string) => !!row.querySelector(`[data-testid="${id}"]`);
    expect([has(rows[0], 'child-childcare'), has(rows[0], 'child-trainingMonths')]).toEqual([true, false]);
    expect([has(rows[1], 'child-childcare'), has(rows[1], 'child-trainingMonths'), has(rows[1], 'child-awayMonths')]).toEqual([false, true, true]);

    const care = rows[0].querySelector<HTMLInputElement>('[data-testid="child-childcare"]')!;
    care.value = '2.400';
    care.dispatchEvent(new Event('change'));
    let request = put(http);
    expect(request.request.body.inputs.children).toEqual([{ ...small, childcare: 2400 }, grown]);
    request.flush(view({ inputs: request.request.body.inputs }));
    await fixture.whenStable();
    el(fixture, 'add-child')!.click();
    request = put(http);
    expect(request.request.body.inputs.children).toHaveLength(3);
    request.flush(view({ inputs: request.request.body.inputs }));
    await fixture.whenStable();
    expect(el(fixture, 'no-child')).not.toBeNull();
  });

  it('speichert Stammdaten im Profil und zeigt Fehler an der Frage', async () => {
    const { http, fixture } = await open(view({ areas: [], inputs: { answers: { income: 'done' } } }), { ...complete, maritalStatus: null });
    at(fixture, 'marital');
    el(fixture, 'pick-single')!.click();
    const wrong = http.expectOne({ method: 'PUT', url: '/api/tax-profiles/p1' });
    expect(wrong.request.body).toMatchObject({ kind: 'Person', accountIds: ['a1'], data: { firstName: 'Alex', maritalStatus: 'single' } });
    wrong.flush({ detail: 'Das passt nicht.' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();
    expect(text(fixture, 'interview-error')).toContain('Das passt nicht.');
    at(fixture, 'marital');
    el(fixture, 'pick-single')!.click();
    http.expectOne({ method: 'PUT', url: '/api/tax-profiles/p1' }).flush({ id: 'p1' });
    const request = put(http);
    expect(request.request.body.inputs.answers.marital).toBe('done');
    request.flush(view());
  });

  it('springt von einem Hinweis im Ergebnis zur passenden Frage', async () => {
    const { fixture } = await open(view({ checks: [{ severity: 'Warning', text: 'Für den Arbeitsweg braucht es Kilometer und Tage.', target: 'inputs', question: 'commute' }, { severity: 'Info', text: 'Nur ein Hinweis.', target: null }] }), complete);
    await part(fixture, 1);
    expect(text(fixture, 'hints')).toContain('Nur ein Hinweis.');
    el(fixture, 'to-question')!.click();
    await vi.waitFor(async () => {
      await fixture.whenStable();
      at(fixture, 'commute');
      expect(el(fixture, 'part-0')!.classList.contains('on')).toBe(true);
    });
  });

  it('sagt bei der Freigrenze, was noch offen ist, und führt zur Frage', async () => {
    const benefit = { title: 'Krypto-Gewinn liegt bisher unter der Freigrenze', text: 'Offen ist, ob du außerhalb der App etwas verkauft hast.', legalBasis: '§ 23 Abs. 3 Satz 5 EStG', effectEur: null, question: 'othersales' };
    const { fixture } = await open(view({ benefits: [benefit], checks: [{ severity: 'Warning', text: 'Von Börse A fehlen Buchungen aus 2025.', target: 'accounts' }] }), complete);
    await part(fixture, 1);
    expect(text(fixture, 'benefits')).toContain('bisher unter der Freigrenze');
    expect(el(fixture, 'to-accounts')!.getAttribute('href')).toBe('/konten');
    el(fixture, 'benefit-question')!.click();
    await vi.waitFor(async () => {
      await fixture.whenStable();
      at(fixture, 'othersales');
    });
  });
});
