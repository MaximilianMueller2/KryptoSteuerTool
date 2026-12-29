/** Was wie ein Geheimnis einer Wallet aussieht. Es darf den Browser nie verlassen, deshalb prüft schon die Oberfläche; der Server prüft noch einmal genauer. */
export function secretIn(text: string): 'Seed-Phrase' | 'privater Schlüssel' | null {
  const value = text.trim();
  if (value.split(/\s+/).length >= 11) return 'Seed-Phrase';
  const base58 = /^[1-9A-HJ-NP-Za-km-z]+$/.test(value);
  const secret = /^(0x)?[0-9a-f]{64}$/i.test(value) || /^[a-z]prv[a-z0-9]{50,}$/i.test(value) || (base58 && (/^[5KL].{50,51}$/.test(value) || (value.length >= 86 && value.length <= 90)));
  return secret ? 'privater Schlüssel' : null;
}

/** Warnung dazu; sie wiederholt die Eingabe nicht. */
export const secretWarning = (kind: string): string =>
  `Das sieht nach ${kind === 'Seed-Phrase' ? 'einer Seed-Phrase' : 'einem privaten Schlüssel'} aus. Gib so etwas nirgends ein, auch nicht hier: Wer es kennt, kann dein Geld ausgeben. Die App braucht nur die öffentliche Adresse. Es wurde nichts gesendet oder gespeichert.`;
