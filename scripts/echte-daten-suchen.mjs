// Sucht eigene, echte Beträge, Zeitpunkte und Kennungen in den Dateien des Projekts, damit sie nicht im öffentlichen Repository landen.
// Aufruf aus dem Projektordner, während die Datenbank läuft:  node scripts/echte-daten-suchen.mjs
// Liest die Datenbank nur, schickt nichts hinaus und nennt nur Fundstellen, nie den Wert. Ende mit Fehler 1, wenn etwas gefunden wurde.
// Nicht zu erkennen: runde und kurze Beträge (unter fünf Ziffern), Namen und Orte. Die muss ein Mensch ansehen.
import { execFileSync, spawnSync } from 'node:child_process';
import { readFileSync } from 'node:fs';

const user = process.env.POSTGRES_USER || 'kryptosteuer';
const database = process.env.POSTGRES_DB || 'kryptosteuer';
const numbers = {
  BankMovements: ['Amount'],
  Disposals: ['Amount', 'ProceedsEur', 'CostEur', 'FeeShareEur', 'GainEur'],
  Lots: ['Amount', 'RemainingAmount', 'CostEur'],
  OpeningBalanceDecisions: ['Quantity', 'CostEur'],
  Possessions: ['ValueEur', 'Weight', 'LoanPayment'],
  TransactionLegs: ['Amount'],
  WealthSnapshots: ['ValueEur'],
};
const sql = [
  'begin transaction read only',
  ...Object.entries(numbers).flatMap(([table, columns]) =>
    columns.map((column) => `select distinct 'zahl|' || "${column}" from "${table}" where "${column}" is not null`)),
  `select 'text|' || replace("ResultSnapshotJson"::text, E'\\n', ' ') from "TaxRuns" where "ResultSnapshotJson" is not null`,
  `select distinct 'zeit|' || to_char("TimestampUtc" at time zone 'UTC' + h * interval '1 hour', 'YYYY-MM-DD HH24:MI:SS') from "Transactions", generate_series(0, 2) h`,
  `select distinct 'id|' || "ExternalId" from "Transactions" where length("ExternalId") >= 8`,
  `select distinct 'id|' || "Identifier" from "Accounts" where length("Identifier") >= 8`,
  'commit',
].join(';\n') + ';';

const answer = spawnSync('docker', ['compose', 'exec', '-T', 'postgres', 'psql', '-U', user, '-d', database, '-qAt', '-v', 'ON_ERROR_STOP=1'],
  { input: sql, encoding: 'utf8', maxBuffer: 1 << 30 });
if (answer.status !== 0) {
  console.error('Die Datenbank antwortet nicht. Läuft sie (docker compose up -d postgres)?\n' + (answer.stderr || answer.error));
  process.exit(2);
}

const amounts = new Set();
const times = new Set();
const ids = new Set();

function addAmount(text) {
  const value = Math.abs(Number(text));
  for (const v of [value, Math.round(value * 100) / 100]) {
    const plain = String(v);
    const digits = plain.replace('.', '').replace(/^0+/, '').length;
    // Kurze Zahlen kämen überall vor, „2026.1“ ist die Fassung der Steuerregeln
    if (plain.includes('.') && !plain.includes('e') && digits >= 5 && !/^20\d\d\.\d$/.test(plain)) amounts.add(plain);
  }
}

for (const line of answer.stdout.split(/\r?\n/)) {
  const [kind, value] = [line.slice(0, line.indexOf('|')), line.slice(line.indexOf('|') + 1)];
  if (kind === 'zahl') addAmount(value);
  else if (kind === 'text') for (const m of value.matchAll(/-?\d+\.\d+/g)) addAmount(m[0]);
  // Kurz nach der vollen Stunde liegen Funding und Tageswerte, das trifft jeder
  else if (kind === 'zeit' && !/:00:0\d$/.test(value)) times.add(value);
  else if (kind === 'id') ids.add(value);
}

function found(line) {
  const kinds = new Set();
  for (const m of line.matchAll(/\d[\d._,]*\d/g)) {
    const raw = m[0].replaceAll('_', '');
    for (const text of [raw.replaceAll(',', ''), raw.replaceAll('.', '').replace(',', '.')])
      if (/^\d+\.\d+$/.test(text) && amounts.has(String(Number(text)))) kinds.add('Betrag');
  }
  for (const m of line.matchAll(/(\d{4}-\d\d-\d\d)[T ](\d\d:\d\d:\d\d)/g)) if (times.has(`${m[1]} ${m[2]}`)) kinds.add('Zeitpunkt');
  for (const m of line.matchAll(/[A-Za-z0-9-]{8,}/g)) if (ids.has(m[0])) kinds.add('Kennung');
  return [...kinds];
}

const files = execFileSync('git', ['ls-files', '-z', '--cached', '--others', '--exclude-standard'], { encoding: 'utf8', maxBuffer: 1 << 27 })
  .split('\0').filter((f) => f && !/\.(png|jpe?g|webp|svg|ico|woff2?|pdf|zip|xlsx)$|package-lock\.json$|study[^/]*\.json$/.test(f));
let hits = 0;
for (const file of new Set(files)) {
  let text;
  try { text = readFileSync(file, 'utf8'); } catch { continue; } // im Arbeitsbaum gelöscht
  text.split('\n').forEach((line, i) => {
    const kinds = found(line);
    if (kinds.length) { hits++; console.log(`${file}:${i + 1}  ${kinds.join(', ')}`); }
  });
}
console.log(`${files.length} Dateien mit ${amounts.size} Beträgen, ${times.size} Zeitpunkten und ${ids.size} Kennungen verglichen: ${hits} Fundstellen.`);
process.exit(hits ? 1 : 0);
