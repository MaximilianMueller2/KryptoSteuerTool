import { DataGroup, PrivacyView } from '../../../core/api/privacy-api';

/** Was gespeichert ist, in Worten. Reihenfolge der Seite. */
export const GROUPS: { id: DataGroup; icon: string; label: string; about: string }[] = [
  { id: 'Accounts', icon: 'account_balance_wallet', label: 'Konten', about: 'Name, Anbieter, Kennung und Stand' },
  { id: 'Bookings', icon: 'swap_horiz', label: 'Buchungen', about: 'Käufe, Verkäufe und Transfers' },
  { id: 'Files', icon: 'description', label: 'Originaldateien', about: 'Exporte und Abrufe, unverändert als Beleg' },
  { id: 'Bank', icon: 'account_balance', label: 'Bankumsätze', about: 'Tag und Betrag; Empfänger und Zweck verschlüsselt' },
  { id: 'Tax', icon: 'receipt_long', label: 'Steuerangaben und Belege', about: 'Name, Steuer-ID, Einkommen' },
  { id: 'Finance', icon: 'payments', label: 'Angaben zum Finanzplan', about: 'Regeln, Ziele, Versicherungen, Fragen an die KI' },
  { id: 'Wealth', icon: 'home', label: 'Besitz und Kredite', about: 'Was du selbst eingetragen hast' },
  { id: 'Access', icon: 'key', label: 'Zugänge', about: 'Schlüssel zum Lesen und öffentliche Adressen' },
  { id: 'Ai', icon: 'manage_search', label: 'KI-Analysen zum Markt', about: 'Ohne deine Finanzdaten entstanden' },
];

interface Provider { name: string; sees: string }

const EXCHANGE = 'Sieht nur, dass deine eigenen Daten abgeholt werden.';
const PROVIDERS: Record<string, Provider> = {
  bitget: { name: 'Bitget', sees: EXCHANGE }, bitvavo: { name: 'Bitvavo', sees: EXCHANGE }, bybit: { name: 'Bybit', sees: EXCHANGE },
  kraken: { name: 'Kraken', sees: EXCHANGE }, 'kraken-futures': { name: 'Kraken Futures', sees: EXCHANGE }, coinbase: { name: 'Coinbase', sees: EXCHANGE },
  bank: { name: 'Enable Banking', sees: 'Holt Kontostand und Umsätze bei deiner Bank und reicht sie an deinen Rechner weiter.' },
  scalable: { name: 'Scalable Capital', sees: 'Das Programm des Brokers läuft auf deinem Rechner und liefert den Stand. Es wird einmal von GitHub geladen, GitHub sieht dabei deine Internetadresse.' },
  wallet: { name: 'Blockchain-Dienste', sees: 'Sehen deine öffentlichen Adressen und könnten sie einander zuordnen.' },
};
const SERVICES: Record<string, Provider> = {
  anthropic: { name: 'Claude (Anthropic)', sees: 'Wird nicht mehr benutzt. Entfernen kannst du den Schlüssel oben rechts unter „KI“.' },
  gemini: { name: 'Gemini (Google)', sees: 'Bekommt öffentliche Marktdaten, wenn du eine Analyse startest.' },
  'enable-banking': { name: 'Schlüssel für Enable Banking', sees: 'Gilt für alle deine Banken, damit du ihn nur einmal hinterlegen musst.' },
  fred: { name: 'FRED (US-Notenbank)', sees: 'Sieht nur Abrufe von Wirtschaftsdaten.' },
  x: { name: 'X', sees: 'Sieht, welche Konten du verfolgst.' },
  'sec-contact': { name: 'US-Börsenaufsicht SEC', sees: 'Bekommt deine E-Mail-Adresse, weil sie das verlangt.' },
};

export interface Connection { id: string; name: string; detail: string | null; sees: string }

/** Jede Verbindung nach außen, die der Nutzer selbst eingerichtet hat. */
export function connectionsOf(view: PrivacyView): Connection[] {
  const unknown = (id: string): Provider => ({ name: id, sees: 'Hier hast du einen Zugang hinterlegt.' });
  const accounts = view.accesses.filter((a) => a.provider !== 'bank-setup').map((a) => {
    const p = PROVIDERS[a.provider] ?? unknown(a.provider);
    return { id: `${a.accountId}-${a.provider}`, name: a.account, detail: p.name === a.account ? null : p.name, sees: p.sees };
  });
  const consent = view.aiConsent;
  const services = view.services.map((id) => {
    const s = SERVICES[id] ?? unknown(id);
    return { id, name: s.name, detail: null, sees: s.sees };
  });
  return [...accounts, ...services, ...(consent ? [{ id: 'ai-consent', name: 'Eigene Finanzfragen an eine KI', detail: 'erlaubt', sees: 'Bekommt mit jeder Frage gerundete Summen aus deinem Finanzplan und auf Knopfdruck die Namen unbekannter Läden.' }] : [])];
}
