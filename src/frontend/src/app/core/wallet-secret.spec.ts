import { secretIn, secretWarning } from './wallet-secret';

describe('Geheimnisse einer Wallet', () => {
  it('erkennt Seed-Phrase und private Schlüssel in den üblichen Schreibweisen', () => {
    expect(secretIn(` ${'abandon '.repeat(11)}about `)).toBe('Seed-Phrase');
    // Bekannte öffentliche Beispiele, keine echten Schlüssel.
    for (const key of ['0x' + 'a'.repeat(64), 'B'.repeat(64), 'xprv' + '9'.repeat(107), '5' + 'H'.repeat(50), 'K' + 'w'.repeat(51), '2'.repeat(88)]) expect(secretIn(key)).toBe('privater Schlüssel');
  });

  it('lässt öffentliche Adressen und Kontoschlüssel durch', () => {
    for (const address of ['bc1qcr8te4kr609gcawutmrza0j4xv80jy8z306fyu', '0xd8dA6BF26964aF9D7eEd9e03E53415D37aA96045', '9WzDXwBbmkg8ZTbNMqUxvQRAyrZzDsGYdLVL9zYtAWWM', 'zpub' + '6'.repeat(107), '1BvBMSEYstWetqTFn5Au4m4GFg7xJaNVN2', '', 'max@example.org'])
      expect(secretIn(address)).toBeNull();
  });

  it('warnt, ohne die Eingabe zu wiederholen', () => expect(secretWarning('Seed-Phrase')).toContain('nach einer Seed-Phrase'));
});
