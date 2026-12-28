import { CrashResult, RiskReview, RiskSign, RiskTopic, RiskView, WarningMoment, WarningScore } from '../../core/api/risk-api';

const sign = (id: string, name: string, change: Partial<RiskSign> = {}): RiskSign => ({
  id, name, area: 'economy', value: '+1,0 %', limit: 'unter −10 %', active: false, close: false, reading: `Stand ${name}.`, why: `Warum ${name}.`,
  record: { since: 1961, months: 90, phases: 9, after: 0.2, else: 0.05, steady: true }, ...change,
});

const moment = (before: number, score: number | null, credit: number | null, vix: boolean | null = null): WarningMoment => ({ before, score, areas: { credit, stress: vix === null ? null : Number(vix) }, signs: { policy: vix, sahm: null } });

export const warningScore = (change: Partial<WarningScore> = {}): WarningScore => ({
  value: 24.4, level: 'Normal', earlier: 31, fresh: ['Trend'], gone: ['Term Premium'], areas: [{ id: 'credit', active: 0, known: 0 }, { id: 'economy', active: 0, known: 2 }, { id: 'world', active: 2, known: 2 }],
  steps: [{ level: 'Normal', from: 0, to: 25, months: 520, phases: 11, followed: 3, share: 0.03 }, { level: 'Raised', from: 25, to: 40, months: 200, phases: 20, followed: 5, share: 0.12 }, { level: 'Critical', from: 40, to: 100, months: 50, phases: 13, followed: 2, share: 0.27 }],
  crises: [
    { peak: '1987-08-01', depth: -0.27, moments: [moment(24, null, null), moment(12, 29, 0), moment(6, 27, 0), moment(0, 36, 0)] }, { peak: '2000-09-01', depth: -0.33, moments: [moment(24, 29, 0), moment(12, 40, 0.5), moment(6, 31, 0.5), moment(0, 30, 0.5)] },
    { peak: '2007-10-01', depth: -0.53, moments: [moment(24, 18, 0.33), moment(12, 18, 0.33), moment(6, 19, 0.67), moment(0, 33, 0.83, true)] }, { peak: '2020-01-01', depth: -0.23, moments: [moment(24, 6, 0), moment(12, 14, 0), moment(6, 10, 0), moment(0, 12, 0, false)] },
  ],
  today: moment(0, 24.4, 0.17, true),
  combos: [
    { id: 'swings', name: 'Aktien und Anleihen schwanken stark', why: 'Kein ruhiger Hafen.', sides: [{ name: 'VIX hoch', active: false }, { name: 'Anleihen schwanken stark', active: false }], active: false, since: 1990, phases: 8, followed: 2, after: 0.19, else: 0.05 },
    { id: 'crowded', name: 'Viele Anleger auf Kredit und Verkaufsdruck', why: 'Zwang zu Verkäufen.', sides: [{ name: 'Viel geliehenes Geld', active: true }, { name: 'Kurse unter dem Trend', active: true }], active: true, since: 1977, phases: 14, followed: 2, after: 0.18, else: 0.03 },
  ],
  history: { start: '1957-01-01', days: [1500, 1531], chances: [10, 24] }, ...change,
});

export const crashResult = (change: Partial<CrashResult> = {}): CrashResult => ({
  day: '2026-11-01', chance: 0.05, usual: 0.068, active: 1,
  signs: [sign('curve', 'Zinskurve', { area: 'state' }), sign('trend', 'Trend', { area: 'investors', close: true }), sign('permits', 'Baugenehmigungen'), sign('oil', 'Ölpreis', { area: 'world', active: true, value: '+67,6 %' })],
  context: [sign('policy', 'Politische Unsicherheit', { area: 'world', active: true, record: { since: 1987, months: 30, phases: 1, after: 0.03, else: 0.06, steady: false } }), sign('sahm', 'Sahm Rule', { record: null })],
  steps: [[0, 368, 20, 0.02, 0.024], [1, 230, 30, 0.05, 0.05], [2, 114, 18, 0.11, 0.1], [3, 50, 9, 0.3, 0.2], [4, 0, 0, null, 0.3]].map(([count, months, phases, share, chance]) => ({ count, months, phases, share, chance }) as CrashResult['steps'][0]),
  crashes: [
    { peak: '2007-10-01', trough: '2009-02-01', depth: -0.53, before: 2, chance: 0.12, warned: '2006-11-01', lost: 0 },
    { peak: '2020-01-01', trough: '2020-03-01', depth: -0.23, before: 0, chance: 0.03, warned: '2020-03-01', lost: -0.23 },
    { peak: '2030-01-01', trough: '2030-03-01', depth: -0.2, before: 1, chance: 0.03, warned: null, lost: null },
  ],
  record: { since: 1961, months: 778, skill: 0.053, alarms: 13, alarmsRight: 4 },
  history: { start: '1957-01-01', days: [6000, 6031, 6061], chances: [0.05, 0.1, 0.04] }, missing: ['Bankkredite'], warning: warningScore(),
  stress: [
    { peak: '2007-10-01', fall: 16, recovery: 58, shares: -0.53, bonds: 0.21, gold: 0.22, oil: -0.44 }, { peak: '2020-01-01', fall: 2, recovery: null, shares: -0.23, bonds: null, gold: 0.02, oil: -0.49 },
    { peak: null, fall: 16, recovery: 58, shares: -0.53, bonds: 0.21, gold: 0.02, oil: -0.49 },
  ], ...change,
});

const TOPICS: RiskTopic[] = ['bubble', 'taiwan', 'war', 'nature'];

export const riskReview = (change: Partial<RiskReview> = {}): RiskReview => ({
  id: 'r1', createdAtUtc: '2026-12-27T10:00:00Z', provider: 'gemini', model: 'gemini-test', costUsd: null, usage: null, chance: 0.12, appChance: 0.05, crashed: null, queries: [], sources: [{ url: 'https://a.example/1', title: 'Seite A' }],
  report: {
    summary: 'Die Lage ist angespannt.', probability: 12, reason: 'Zölle und hohe Bewertungen.', against: 'Die Gewinne wachsen.',
    scenarios: TOPICS.map((topic, i) => ({ topic, probability: 30 - i * 9, crash: 30, trend: i === 3 ? 'unknown' : 'rising', text: `Stand ${topic}.`, threat: i ? '' : 'Frist im Januar', sign: 'Zeichen', url: i ? null : 'https://a.example/1' })),
    dates: [{ when: '20.01.2027', what: 'Entscheid', url: null }],
    gauges: [{ id: 'baltic', value: '1.900', when: '23.12.2026', stress: 'calm', text: 'Fracht ist normal teuer.', url: null }, { id: 'move', value: '118', when: '23.12.2026', stress: 'raised', text: 'Anleihen schwanken mehr.', url: 'https://a.example/1' }],
  }, ...change,
});

export const riskView = (change: Partial<Omit<RiskView, 'ai'>> & { ai?: Partial<RiskView['ai']> } = {}): RiskView => ({
  chance: 0.05, level: 'Usual', app: crashResult(), refreshing: false, ...change,
  ai: {
    providers: [{ id: 'gemini', name: 'Gemini', hasKey: true }, { id: 'claude', name: 'Claude', hasKey: false }],
    running: false, error: null, weekly: false, state: null, weight: 0, endsAtUtc: null, reviews: [], ...change.ai,
  },
});
