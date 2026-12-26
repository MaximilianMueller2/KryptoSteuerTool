export interface KindInfo {
  title: string;
  help: string;
  icon: string;
  /** Lösung ist ein fehlender Export: Knopf, der zum Hochladen springt. */
  needsData?: boolean;
}

/** Verständliche Überschrift und Erklärung je Befundart, in der Reihenfolge der Anzeige. */
export const KINDS: Record<string, KindInfo> = {
  UnknownAcquisition: {
    title: 'Vor deinem Export gekauft',
    icon: 'history',
    help: 'Diese Coins lagen schon auf dem Konto, als dein Export beginnt. Hast du einen älteren Export, lade ihn hoch. Sonst nimm den Kurs von damals (die Haltefrist beginnt dann auch erst an dem Tag) oder trage ein, was du bezahlt hast.',
    needsData: true,
  },
  MissingPrice: {
    title: 'Euro-Kurs fehlt',
    icon: 'euro',
    help: 'Die App hat bei Bitget, Bitvavo und Binance keinen Kurs gefunden. Schlage ihn zu diesem Zeitpunkt nach (z. B. bei CoinGecko) und trage ihn ein.',
  },
  UnmatchedTransferOut: {
    title: 'Wohin ging diese Auszahlung?',
    icon: 'call_made',
    help: 'Coins haben ein Konto verlassen, aber bei keinem anderen Konto kommen sie an. Gingen sie an dich selbst, ist das steuerfrei.',
  },
  UnmatchedTransferIn: {
    title: 'Woher kam diese Einzahlung?',
    icon: 'call_received',
    help: 'Die App kennt Kaufdatum und Kaufpreis dieser Coins nicht. Lade den Export des Kontos hoch, von dem sie kamen.',
    needsData: true,
  },
  NegativeHolding: {
    title: 'Mehr verkauft als vorhanden',
    icon: 'remove_circle',
    help: 'Meist fehlt ein älterer Export oder eine Einzahlung von einem anderen Konto. Lade ihn hoch, dann löst sich der Punkt.',
    needsData: true,
  },
  TransactionNeedsReview: {
    title: 'Kurz ansehen',
    icon: 'visibility',
    help: 'Diese Buchungen wertet die App nicht aus, meist geht es um Aktien oder Optionsscheine. Für Krypto spielen sie dann keine Rolle.',
  },
};

export const OTHER: KindInfo = { title: 'Weitere Hinweise', icon: 'info', help: 'Bitte ansehen.' };

/** Folge anderer Punkte: kein eigener Punkt zum Klären, nur ein Hinweis. */
export const BLOCKED = 'AssetBlocked';
