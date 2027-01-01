import { Component, computed, input, linkedSignal, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { SpendingMonth, SpendingView } from '../../../core/api/finance-api';
import { BarPeriod, PeriodBars } from '../../../core/charts/period-bars/period-bars';
import { formatDay, formatEur, formatEurShort } from '../../../core/charts/scales';
import { entryId } from '../../../core/navigation/sub-page';
import { isCovered, windowOf } from '../../wealth/cash-flow/flow-topics';
import { noticeable } from '../budget/budget-view';
import { Assignment, CategoryList } from '../category-list/category-list';
import { percentOf, readingOf, wordOf } from '../saving-rate/saving-view';
import { shareText, sharesOf } from '../shares/shares-view';
import { CategoryRow, isWhole, summaryOf, titleOf, totalOf } from '../spending-view';

const long = new Intl.DateTimeFormat('de-DE', { month: 'long', year: 'numeric', timeZone: 'UTC' });
const short = new Intl.DateTimeFormat('de-DE', { month: 'short', timeZone: 'UTC' });
const dateOf = (key: string) => new Date(`${key}-01T00:00:00Z`);
const keyOf = (m: SpendingMonth) => m.month.slice(0, 7);
const nameOf = (key: string) => long.format(dateOf(key));

/** Ab diesem Betrag und Teil des Monats fragt die App nach einer Zahlung, die sie nicht zuordnen konnte. */
const UNCLEAR_TIMES = 4, UNCLEAR_PART = 0.2;

/** Das Jahr in Säulen, darunter der gewählte Monat und wofür das Geld war. */
@Component({ selector: 'ks-spending', imports: [CategoryList, MatButtonModule, MatButtonToggleModule, MatIconModule, PeriodBars, RouterLink], templateUrl: './spending.html', styleUrl: './spending.scss' })
export class Spending {
  readonly view = input.required<SpendingView>();
  readonly busy = input(false);
  /** Monat, um den es laut Adresse geht (`2026-11`). */
  readonly wanted = input<string | null>(null);
  readonly assigned = output<Assignment>();

  protected readonly series = [{ name: 'Ausgaben', color: 'var(--ks-c2)' }, { name: 'Voraussichtlich noch', color: 'repeating-linear-gradient(135deg, var(--ks-c2) 0 2px, transparent 2px 6px)' }];
  // Eigene Wahl; neue Daten setzen sie nie zurück. `null`: noch nichts gewählt.
  protected readonly ownEnd = signal<string | null>(null);
  protected readonly ownMonth = linkedSignal<string | null>(() => this.wanted());
  /** Alle gezeigten Monate zusammen; der einzelne Monat bleibt dabei gemerkt, damit der Weg zurück da ist. */
  protected readonly all = linkedSignal({ source: this.wanted, computation: () => false });
  protected readonly entryId = entryId;

  protected readonly window = computed(() => windowOf(this.view().months.map((m) => ({ key: keyOf(m), values: [totalOf(m)] })), this.ownEnd()));
  /** Zuerst steht der laufende Monat da; ist von ihm noch nichts bekannt, der davor. */
  private readonly preset = computed(() => {
    const months = this.view().months;
    const [last, before] = [months[months.length - 1], months[months.length - 2]];
    return keyOf(before && totalOf(last) === 0 && this.view().knownUntil < last.month ? before : last);
  });
  protected readonly picked = computed(() => {
    const shown = this.window().shown;
    // Wer im Bild zu anderen Jahren blättert, sieht dort den neuesten Monat.
    return this.all() ? null : (shown.find((p) => p.key === (this.ownMonth() ?? this.preset())) ?? shown[shown.length - 1]).key;
  });
  private readonly end = computed(() => this.view().saving?.now?.end ?? null);
  /** Im Bild steht der laufende Monat bis zum Ende gedacht. */
  private readonly toCome = (key: string, spent: number): number => (this.end()?.month.startsWith(key) ? Math.max(0, this.end()!.spent - spent) : 0);
  protected readonly bars = computed<BarPeriod[]>(() => this.window().shown.map((p, i) => {
    const more = this.toCome(p.key, p.values[0]);
    return { ...p, values: [p.values[0], more], label: short.format(dateOf(p.key)).slice(0, 3), sub: i === 0 || p.key.endsWith('-01') ? `’${p.key.slice(2, 4)}` : ' ', text: `${nameOf(p.key)}: ${formatEur(p.values[0])} ausgegeben${more >= 1 ? `, bis Monatsende voraussichtlich ${formatEur(Math.round(p.values[0] + more))}` : ''}` };
  }));
  protected readonly limit = computed(() => { const l = this.view().saving?.limit ?? null; return l !== null && l > 0 ? l : null; });
  /** Was die Zeichen im Bild bedeuten; nur was wirklich zu sehen ist. */
  protected readonly legend = computed(() => [
    ...(this.bars().some((b) => b.values[1] >= 1) ? ['Gestreift: voraussichtlich noch bis Monatsende.'] : []), ...(this.limit() !== null ? [`Gestrichelt: Bis ${formatEur(Math.round(this.limit()!))} im Monat hältst du deine Sparrate.`] : []),
  ].join(' '));
  protected readonly axis = computed(() => (Math.max(this.limit() ?? 0, ...this.bars().map((p) => p.values[0] + p.values[1])) >= 1e5 ? formatEurShort : (v: number) => `${v.toLocaleString('de-DE', { maximumFractionDigits: 2 }).replace('-', '−')} €`));

  private readonly windowMonths = computed(() => {
    const keys = new Set(this.window().shown.map((p) => p.key));
    return this.view().months.filter((m) => keys.has(keyOf(m)));
  });
  protected readonly year = computed(() => {
    const [months, view] = [this.windowMonths(), this.view()];
    const [first, last] = [keyOf(months[0]), keyOf(months[months.length - 1])];
    const s = summaryOf(view, months, formatEur);
    const whole = months.filter((m) => isWhole(m, view));
    const top = whole.length > 1 ? whole.reduce((a, b) => (totalOf(b) > totalOf(a) ? b : a)) : null;
    return {
      title: months.length === 1 ? nameOf(first) : `${first.slice(0, 4) === last.slice(0, 4) ? nameOf(first).split(' ')[0] : nameOf(first)} – ${nameOf(last)}`,
      spent: formatEur(s.spent), average: s.average === null ? null : formatEur(s.average), top: top && { key: keyOf(top), name: nameOf(keyOf(top)).split(' ')[0], spent: formatEur(totalOf(top)) },
    };
  });
  /** Dieselben Zahlen zum Nachlesen, neueste zuerst. */
  protected readonly table = computed(() => {
    const saving = new Map((this.view().saving?.months ?? []).map((m) => [m.month.slice(0, 7), m]));
    return this.windowMonths().map((m) => {
      const s = saving.get(keyOf(m));
      return { key: keyOf(m), name: nameOf(keyOf(m)), whole: isWhole(m, this.view()), spent: formatEur(totalOf(m)), income: s && s.income > 0 ? formatEur(s.income) : '–', rate: s && s.rate !== null ? percentOf(s.rate) : '–', word: s?.level ? wordOf(s.level, false) : null };
    }).reverse();
  });

  protected readonly chosen = computed(() => (this.picked() ? this.windowMonths().filter((m) => keyOf(m) === this.picked()) : this.windowMonths()));
  protected readonly keys = computed(() => this.chosen().map(keyOf));
  /** Was vom Einkommen der gezeigten Monate nicht ausgegeben wurde; die Sparrate und das Ziel dazu stehen unter „Sparen und Ziele“. */
  protected readonly left = computed(() => {
    const r = this.view().saving && readingOf(this.view().saving!, this.keys());
    if (!r) return null;
    return { label: r.left < 0 ? 'Mehr als eingenommen' : r.running ? 'Bleibt voraussichtlich übrig' : 'Übrig geblieben', value: formatEur(Math.round(Math.abs(r.left))), rate: `${percentOf(Math.abs(r.rate))} vom Einkommen` };
  });
  protected readonly shares = computed(() => sharesOf(this.view(), this.chosen()));
  protected readonly summary = computed(() => {
    const [s, shares] = [summaryOf(this.view(), this.chosen(), formatEur), this.shares()];
    const share = (r: CategoryRow): CategoryRow => ({ ...r, share: shares && r.spent > 0 ? shareText(shares.of(r.id)) : undefined });
    return { ...s, rows: s.rows.map(share) };
  });
  /** Eine große Zahlung ohne Zuordnung entscheidet allein über den Monat; dann fragt die App nach, statt still zu urteilen. */
  protected readonly unclear = computed(() => {
    const key = this.picked();
    if (!key || !this.view().saving) return null;
    const p = this.view().payments.filter((x) => x.category === 'Unknown' && x.amount < 0 && x.day.startsWith(key)).sort((a, b) => a.amount - b.amount)[0];
    return p && -p.amount >= Math.max(UNCLEAR_TIMES * noticeable(this.view().saving?.income), UNCLEAR_PART * totalOf(this.chosen()[0])) ? { payment: p, amount: formatEur(-p.amount), name: titleOf(p), day: formatDay(p.day) } : null;
  });
  protected readonly figures = computed(() => {
    const [months, s] = [this.chosen(), this.summary()];
    return {
      title: this.picked() ? `${nameOf(keyOf(months[0]))}${isWhole(months[0], this.view()) || months[0] === this.view().months[0] ? '' : ' (bisher)'}` : months.length === 1 ? this.year().title : `Alle ${months.length} Monate`,
      spent: formatEur(s.spent), average: s.average === null ? null : formatEur(s.average), usual: s.usual === null ? null : formatEur(s.usual), saved: s.saved && formatEur(s.saved.spent),
    };
  });
  /** Was in den gezeigten Monaten fehlt; ohne Hinweis sähe Unbekanntes aus wie nichts. */
  protected readonly gap = computed(() => {
    const { bankSince } = this.view();
    if (bankSince === null) return 'Bisher nur deine Kartenzahlungen. Miete, Lastschriften und Überweisungen fehlen, bis dein Bankkonto verbunden ist.';
    if (!isCovered(this.window().shown[0].key, bankSince)) return `Umsätze deiner Bank kennt die App ab dem ${formatDay(bankSince)}. Davor stehen hier nur Kartenzahlungen.`;
    return null;
  });
  protected readonly known = computed(() => (this.picked() && this.picked()! >= this.view().knownUntil.slice(0, 7) ? `Vollständig bis ${formatDay(this.view().knownUntil)}.` : null));

  protected pick(key: string): void {
    this.ownMonth.set(key);
    this.all.set(false);
  }

  /** Der Monat davor (−1) oder danach (1), auch über die gezeigten zwölf hinaus. */
  protected beside(by: -1 | 1): string | null {
    const keys = this.view().months.map(keyOf);
    return keys[keys.indexOf(this.picked()!) + by] ?? null;
  }

  protected step(by: -1 | 1): void {
    const key = this.beside(by);
    if (!key) return;
    if (!this.window().shown.some((p) => p.key === key)) this.ownEnd.set(by < 0 ? this.window().older : this.window().newer);
    this.ownMonth.set(key);
  }
}
