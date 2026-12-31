export interface KindInfo {
  title: string;
  /** In zwei Worten für „Zu erledigen“ und den Bestand. */
  short?: string;
  help: string;
  icon: string;
  /** Lösung ist ein fehlender Export: Knopf, der zum Hochladen springt. */
  needsData?: boolean;
}

/** Verständliche Überschrift und Erklärung je Befundart, in der Reihenfolge der Anzeige. */
export const KINDS: Record<string, KindInfo> = {
  UnknownAcquisition: {
    title: 'Vor deinem Export gekauft',
    short: 'Kaufpreis fehlt',
    icon: 'history',
    help: 'Diese Coins lagen schon auf dem Konto, als dein Export beginnt. Hast du einen älteren Export, lade ihn hoch. Sonst nimm den Kurs von damals (die Haltefrist beginnt dann auch erst an dem Tag) oder trage ein, was du bezahlt hast.',
    needsData: true,
  },
  MissingPrice: {
    title: 'Euro-Kurs fehlt',
    short: 'Euro-Kurs fehlt',
    icon: 'euro',
    help: 'Die App hat bei Bitvavo, Bitget, Binance, Bybit und OKX keinen Kurs gefunden. Schlage ihn zu diesem Zeitpunkt nach (z. B. bei CoinGecko) und trage ihn ein.',
  },
  UnmatchedTransferOut: {
    title: 'Wohin ging diese Auszahlung?',
    short: 'Auszahlung ungeklärt',
    icon: 'call_made',
    help: 'Gingen die Coins an dich selbst, ist das steuerfrei: Tippe das Ziel an. Verkauft, verschenkt oder verloren? Dann lass den Punkt offen und frage eine Steuerberatung.',
  },
  UnmatchedTransferIn: {
    title: 'Woher kam diese Einzahlung?',
    short: 'Einzahlung ungeklärt',
    icon: 'call_received',
    help: 'Die App kennt Kaufdatum und Kaufpreis dieser Coins nicht. Lade den Export des Kontos hoch, von dem sie kamen.',
    needsData: true,
  },
  UnknownInflow: {
    title: 'Coins ohne Kauf in deinen Dateien',
    short: 'Herkunft ungeklärt',
    icon: 'help_center',
    help: 'Diese Coins waren laut Datei da, aber wie du sie bekommen hast, steht nicht darin. Du musst das nicht mehr wissen: Nimm den Kurs von damals, dann zählt nur der Gewinn seitdem. Der Report weist das als Schätzung aus.',
  },
  NegativeHolding: {
    title: 'Mehr verkauft als vorhanden',
    short: 'Kauf fehlt',
    icon: 'remove_circle',
    help: 'Für einen Teil dieser Coins findet die App in keiner Datei einen Zugang. Hast du sie von einer anderen Börse oder Wallet geschickt, lade deren Export hoch. Sonst sag der App, was du noch weißt.',
    needsData: true,
  },
  TransactionNeedsReview: {
    title: 'Kurz ansehen',
    short: 'Buchung ansehen',
    icon: 'visibility',
    help: 'Diese Buchungen wertet die App nicht aus. Bei Aktien und Optionsscheinen ist das in Ordnung. Kamen dabei Coins dazu, fragt die App später nach dem Kaufpreis, falls sie ihn braucht.',
  },
};

export const OTHER: KindInfo = { title: 'Weitere Hinweise', icon: 'info', help: 'Bitte ansehen.' };

/** Fragen nach dem Kauf, für die es den Kurs von damals als Vorschlag gibt. */
export const OPENING_KINDS = ['UnknownAcquisition', 'UnknownInflow'];

/** Reine Hinweise zu den Daten: Sie halten nichts auf und zählen nicht als offen. */
export const HINTS: Record<string, string> = {
  FuturesUncovered: 'Futures-Verluste größer als der bekannte Bestand',
  MissingFutures: 'Ein Teil deiner Futures-Geschichte fehlt',
};

/** Folge anderer Punkte: kein eigener Punkt zum Klären, nur ein Hinweis. */
export const BLOCKED = 'AssetBlocked';
