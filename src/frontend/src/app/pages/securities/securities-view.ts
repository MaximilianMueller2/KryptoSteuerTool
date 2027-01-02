import { SecurityAction, SecurityDepot, SecurityKind, SecurityPaper, SecurityQuestion, SecurityQuestionView, SecuritySale, SecurityYear } from '../../core/api/securities-api';

export const KINDS: Record<SecurityKind, { name: string; note: string }> = {
  Stock: { name: 'Aktie', note: 'Anteil an einer einzelnen Firma' },
  EquityFund: { name: 'Aktienfonds', note: 'mehr als die Hälfte in Aktien, 30 % steuerfrei' },
  MixedFund: { name: 'Mischfonds', note: 'mindestens ein Viertel in Aktien, 15 % steuerfrei' },
  PropertyFund: { name: 'Immobilienfonds', note: 'mehr als die Hälfte in Immobilien, 60 % steuerfrei' },
  ForeignPropertyFund: { name: 'Auslands-Immobilienfonds', note: 'mehr als die Hälfte in Immobilien im Ausland, 80 % steuerfrei' },
  OtherFund: { name: 'Sonstiger Fonds', note: 'etwa Anleihen oder Geldmarkt, nichts steuerfrei' },
  Note: { name: 'Anleihe, ETN oder ETC', note: 'Geldforderung ohne Anspruch auf Gold oder Coins' },
  DeliveryNote: { name: 'ETC mit Lieferanspruch', note: 'etwa auf Gold, nach einem Jahr steuerfrei' },
  Derivative: { name: 'Derivat', note: 'Optionsschein, Knock-out, Zertifikat' },
};

const OF_CLASS: Record<SecurityPaper['class'], SecurityKind[]> = {
  Stock: ['Stock', 'EquityFund', 'MixedFund', 'PropertyFund', 'ForeignPropertyFund', 'OtherFund', 'Note', 'DeliveryNote', 'Derivative'],
  Etf: ['EquityFund', 'MixedFund', 'PropertyFund', 'ForeignPropertyFund', 'OtherFund', 'Note', 'DeliveryNote'],
  Etn: ['Note', 'DeliveryNote', 'EquityFund', 'OtherFund'],
  Derivative: ['Derivative', 'Note'],
};
/** Mögliche steuerliche Arten eines Papiers, die üblichen zuerst. */
export const kindsOf = (paper: SecurityPaper | undefined): SecurityKind[] => OF_CLASS[paper?.class ?? 'Stock'];

export const ACTIONS: Record<SecurityAction, { name: string; note: string }> = {
  Split: { name: 'Aktiensplit', note: 'Mehr Stücke desselben Papiers, der gesamte Kaufpreis bleibt gleich.' },
  Allotment: { name: 'Neue Stücke oder Rechte bekommen', note: 'Etwa Bezugsrechte oder eine Abspaltung. Der Kaufpreis steht in der Abrechnung, oft ist er 0 €.' },
  Income: { name: 'Dividende in Stücken oder Geld', note: 'Zählt als Ertrag. Der Betrag steht in der Abrechnung.' },
  Exchange: { name: 'Anderes Papier umgetauscht', note: 'Die Stücke ersetzen ein Papier, das du vorher hattest, etwa nach einer Fusion.' },
  FromOwnAccount: { name: 'Umzug aus einem eigenen Depot', note: 'Kauftag und Kaufpreis ziehen mit um.' },
  Redemption: { name: 'Zurückgezahlt oder abgerechnet', note: 'Zählt wie ein Verkauf zum ausgezahlten Betrag.' },
  Worthless: { name: 'Wertlos ausgebucht', note: 'Zählt wie ein Verkauf für 0 €.' },
  GivenAway: { name: 'Verschenkt oder an jemand anderen übertragen', note: 'Kein Verkauf. Der Kaufpreis geht auf die andere Person über.' },
  NoEffect: { name: 'Ändert nichts', note: 'Etwa die zweite Zeile eines Vorgangs, der schon gezählt ist.' },
};

/** Ein Verkauf, wie ihn der Nutzer kennt: Die Steuer trennt ihn nach den Käufen, aus denen die Stücke stammen. `null` heißt unbekannt, sobald ein Teil unbekannt ist. */
export interface SaleGroup { key: string; paper: string; account: string; disposedOn: string; quantity: number; costEur: number | null; proceedsEur: number; gainEur: number | null; free: 'all' | 'some' | 'none'; advanceMissing: boolean; parts: SecuritySale[] }

/** Fasst die Teile eines Verkaufs zusammen, in der Reihenfolge der Liste. */
export function salesOf(sales: readonly SecuritySale[]): SaleGroup[] {
  const groups = new Map<string, SecuritySale[]>();
  for (const s of sales) groups.set(s.bookingId, [...(groups.get(s.bookingId) ?? []), s]);
  const sum = (parts: SecuritySale[], of: (s: SecuritySale) => number | null): number | null => parts.reduce<number | null>((a, s) => { const v = of(s); return a === null || v === null ? null : a + v; }, 0);
  return [...groups].map(([key, parts]) => {
    const free = parts.filter((s) => s.taxFree).length;
    return {
      key, parts, paper: parts[0].paper, account: parts[0].account, disposedOn: parts[0].disposedOn, quantity: sum(parts, (s) => s.quantity)!, costEur: sum(parts, (s) => s.costEur),
      proceedsEur: sum(parts, (s) => s.proceedsEur)!, gainEur: sum(parts, (s) => s.gainEur), free: free === 0 ? 'none' : free === parts.length ? 'all' : 'some', advanceMissing: parts.some((s) => s.advanceMissing),
    };
  });
}

export const euros = (v: number): string => `${v < 0 && Math.abs(v) >= 0.005 ? '−' : ''}${Math.abs(v).toLocaleString('de-DE', { minimumFractionDigits: 2, maximumFractionDigits: 2 })} €`;
export const pieces = (v: number): string => Math.abs(v).toLocaleString('de-DE', { maximumFractionDigits: 6 });
export const day = (iso: string): string => iso.split('-').reverse().join('.');

const METAL = /\b(xetra-?gold|gold|silber|silver|platin|platinum|palladium)\b/i;

/** Frage in einem Satz, dazu die Folge in einem zweiten. */
export function wording(v: SecurityQuestionView): { title: string; text: string } {
  const q = v.question;
  const paper = v.paper ?? 'dieses Papier';
  const at = v.account ? ` bei ${v.account}` : '';
  switch (q.type) {
    case 'Kind': return { title: `Was für ein Papier ist ${paper}?`, text: METAL.test(paper) ? 'Kannst du dir das Metall liefern lassen, zählt ein Verkauf wie bei Goldmünzen und steht auf keiner Steuerbescheinigung. Es steht im Factsheet oder in den Fragen und Antworten des Anbieters unter „Lieferanspruch“ oder „Auslieferung“.' : 'Davon hängt ab, wie viel steuerfrei bleibt. Es steht im Factsheet des Anbieters, oft unter „Teilfreistellung“ oder „Aktienquote“. Bis dahin rechnet die App ohne steuerfreien Teil.' };
    case 'Action': return { title: `Was geschah am ${day(q.on!)} mit ${paper}?`, text: `${moved(q)}${at}. Der Broker nennt dazu nur „${q.event}“; die Abrechnung in deinem Postfach dort erklärt es.` };
    case 'Booking':
      return q.amountEur === null
        ? { title: `Wie viel Euro waren es am ${day(q.on!)} bei ${paper}?`, text: `${(q.quantity ?? 0) < 0 ? 'Verkauf' : 'Kauf'} von ${pieces(q.quantity ?? 0)} Stück${at}, ohne Betrag in Euro. Er steht in der Abrechnung, nach allen Gebühren.` }
        : { title: `Stimmt die Buchung vom ${day(q.on!)}?`, text: `${paper === 'dieses Papier' ? 'Steuer' : paper}${at}, ${euros(q.amountEur)}. ${q.event ?? 'Der Import war sich hier nicht sicher.'}` };
    case 'Purchase': return { title: `Wann und für wie viel hast du ${paper} gekauft?`, text: `Zu ${pieces(q.quantity ?? 0)} verkauften Stück${at} fehlt der Kauf in deinen Dateien. Ohne ihn ist der Gewinn unbekannt und zählt nicht mit.` };
    case 'FundPrice': return { title: `Was war ${paper} im Jahr ${q.year} wert?`, text: 'Fonds werden jedes Jahr ein wenig versteuert, auch ohne Verkauf (Vorabpauschale). Dafür braucht es den Kurs am Jahresanfang und am Jahresende oder den Betrag aus der Abrechnung.' };
    case 'OldFund': return { title: `${paper} wurde vor 2018 gekauft`, text: `Dafür gilt eine Übergangsregel, die die App nicht rechnet. Der Verkauf${at} zählt hier nicht mit; der Betrag steht in der Abrechnung oder Steuerbescheinigung.` };
  }
}

const moved = (q: SecurityQuestion): string =>
  q.quantity ? `${pieces(q.quantity)} Stück wurden ${q.quantity > 0 ? 'eingebucht' : 'ausgebucht'}${q.amountEur ? ` und ${euros(q.amountEur)} verbucht` : ''}` : `${euros(q.amountEur ?? 0)} wurden verbucht`;

export const questionKey = (q: SecurityQuestion): string => [q.type, q.transactionId, q.accountId, q.assetId, q.year].join('|');

/** Passt die einbehaltene Steuer zu den Buchungen? Gesetzt ist die Spanne: bis zu 2.000 € Pauschbetrag, Kirchensteuer und ein paar Euro Rundung. */
export function verdict(d: SecurityDepot, open: boolean): { tone: 'ok' | 'warn' | 'open'; text: string } {
  const paid = d.values.taxWithheld - d.values.taxRefunded;
  if (!d.withholdsTax) return { tone: 'open', text: 'Ohne deutschen Steuerabzug: Die Werte gehören in die Steuererklärung.' };
  if (open || d.values.unknown > 0) return { tone: 'open', text: 'Für den Vergleich mit dem Broker fehlen noch Angaben.' };
  if (paid > Math.max(0, d.values.income) * 0.28 + 5) return { tone: 'warn', text: 'Der Broker hat mehr einbehalten, als deine Buchungen ergeben. Vergleiche mit der Jahressteuerbescheinigung.' };
  if (paid < Math.max(0, d.values.income - 2000) * 0.26375 - 5) return { tone: 'warn', text: 'Der Broker hat weniger einbehalten, als deine Buchungen ergeben. Gründe können ausländische Steuer oder ältere Verluste sein; die Jahressteuerbescheinigung zeigt es.' };
  return { tone: 'ok', text: 'Die einbehaltene Steuer passt zu deinen Buchungen.' };
}

export interface DepotLine { label: string; value: number; note?: string }

/** Woraus sich das Ergebnis eines Depots zusammensetzt; was null ist, fehlt. */
export function linesOf(d: SecurityDepot): DepotLine[] {
  const v = d.values;
  const lines: DepotLine[] = [
    { label: 'Dividenden', value: v.dividends }, { label: 'Zinsen', value: v.interest }, { label: 'Gewinne mit Aktien', value: v.stockGains }, { label: 'Verluste mit Aktien', value: -v.stockLosses },
    ...v.funds.map((f) => ({ label: KINDS[f.kind].name, value: f.taxable, note: f.total === f.taxable ? undefined : `von ${euros(f.total)}, der Rest ist steuerfrei` })),
    { label: 'Gewinne mit anderen Papieren', value: v.otherGains }, { label: 'Verluste mit anderen Papieren', value: -v.otherLosses },
    { label: 'Verluste mit Aktien aus Vorjahren', value: -v.stockLossIn }, { label: 'Andere Verluste aus Vorjahren', value: -v.otherLossIn },
    { label: 'Verluste mit Aktien, die ins nächste Jahr gehen', value: v.stockLossOut }, { label: 'Andere Verluste, die ins nächste Jahr gehen', value: v.otherLossOut },
  ];
  return lines.filter((l) => Math.abs(l.value) >= 0.005);
}

export interface YearSummary { income: number; paid: number; unpaid: number; privateSales: number; unknown: number }

/** `unpaid`: Erträge aus Depots, bei denen noch niemand Steuer abgeführt hat. */
export const summaryOf = (y: SecurityYear): YearSummary => {
  const sum = (of: (d: SecurityDepot) => number) => y.accounts.reduce((s, d) => s + of(d), 0);
  return {
    income: sum((d) => d.values.income), paid: sum((d) => d.values.taxWithheld - d.values.taxRefunded), unpaid: sum((d) => (d.withholdsTax ? 0 : d.values.income)),
    privateSales: sum((d) => d.values.privateSales), unknown: sum((d) => d.values.unknown),
  };
};
