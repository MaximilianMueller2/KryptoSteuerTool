import { CrashResult, RiskReview, RiskSign, RiskTopic, RiskView } from '../../core/api/risk-api';

const sign = (id: string, name: string, change: Partial<RiskSign> = {}): RiskSign => ({
  id, name, area: 'economy', value: '+1,0 %', limit: 'unter −10 %', active: false, close: false, reading: `Stand ${name}.`, why: `Warum ${name}.`,
  record: { since: 1961, months: 90, phases: 9, after: 0.2, else: 0.05, steady: true }, ...change,
});

export const crashResult = (change: Partial<CrashResult> = {}): CrashResult => ({
  day: '2026-11-01', chance: 0.05, usual: 0.068, active: 1,
  signs: [sign('curve', 'Zinskurve', { area: 'credit' }), sign('trend', 'Trend', { area: 'prices', close: true }), sign('permits', 'Baugenehmigungen'), sign('oil', 'Ölpreis', { active: true, value: '+67,6 %' })],
  context: [sign('policy', 'Politische Unsicherheit', { area: 'politics', active: true, record: { since: 1987, months: 30, phases: 1, after: 0.03, else: 0.06, steady: false } }), sign('sahm', 'Sahm Rule', { record: null })],
  steps: [[0, 368, 20, 0.02, 0.024], [1, 230, 30, 0.05, 0.05], [2, 114, 18, 0.11, 0.1], [3, 50, 9, 0.3, 0.2], [4, 0, 0, null, 0.3]].map(([count, months, phases, share, chance]) => ({ count, months, phases, share, chance }) as CrashResult['steps'][0]),
  crashes: [
    { peak: '2007-10-01', trough: '2009-02-01', depth: -0.53, before: 2, chance: 0.12, warned: '2006-11-01', lost: 0 },
    { peak: '2020-01-01', trough: '2020-03-01', depth: -0.23, before: 0, chance: 0.03, warned: '2020-03-01', lost: -0.23 },
    { peak: '2030-01-01', trough: '2030-03-01', depth: -0.2, before: 1, chance: 0.03, warned: null, lost: null },
  ],
  record: { since: 1961, months: 778, skill: 0.053, alarms: 13, alarmsRight: 4 },
  history: { start: '1957-01-01', days: [6000, 6031, 6061], chances: [0.05, 0.1, 0.04] }, missing: ['Bankkredite'], ...change,
});

const TOPICS: RiskTopic[] = ['bubble', 'taiwan', 'war', 'nature'];

export const riskReview = (change: Partial<RiskReview> = {}): RiskReview => ({
  id: 'r1', createdAtUtc: '2026-12-27T10:00:00Z', provider: 'gemini', model: 'gemini-test', costUsd: null, usage: null, chance: 0.12, appChance: 0.05, crashed: null, queries: [], sources: [{ url: 'https://a.example/1', title: 'Seite A' }],
  report: {
    summary: 'Die Lage ist angespannt.', probability: 12, reason: 'Zölle und hohe Bewertungen.', against: 'Die Gewinne wachsen.',
    scenarios: TOPICS.map((topic, i) => ({ topic, probability: 30 - i * 9, crash: 30, trend: i === 3 ? 'unknown' : 'rising', text: `Stand ${topic}.`, threat: i ? '' : 'Frist im Januar', sign: 'Zeichen', url: i ? null : 'https://a.example/1' })),
    dates: [{ when: '20.01.2027', what: 'Entscheid', url: null }],
  }, ...change,
});

export const riskView = (change: Partial<Omit<RiskView, 'ai'>> & { ai?: Partial<RiskView['ai']> } = {}): RiskView => ({
  chance: 0.05, level: 'Usual', app: crashResult(), refreshing: false, ...change,
  ai: {
    providers: [{ id: 'gemini', name: 'Gemini', hasKey: true }, { id: 'claude', name: 'Claude', hasKey: false }],
    running: false, error: null, weekly: false, state: null, weight: 0, endsAtUtc: null, reviews: [], ...change.ai,
  },
});
