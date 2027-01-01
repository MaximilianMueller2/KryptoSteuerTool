/** Name der Datei in den Downloads; er steht so auch in der Anleitung. */
export const SCRIPT_FILE = 'Benouly-Scalable.cmd';
/** Ohne diese Adressen müsste Windows erst nachschlagen, wer „localhost“ ist. */
const LOCAL = ['http://localhost:4200', 'http://127.0.0.1:4200'];

/**
 * Inhalt der Datei zum Doppelklicken. Sie holt das Skript frisch aus der App auf demselben Rechner und startet es; so gilt immer die Fassung
 * dieser Version, und niemand muss ein Fenster mit Befehlen öffnen. Zeilenenden wie unter Windows, sonst liest sie dort keiner richtig.
 */
export function scriptFor(origin: string, accountId: string): string {
  const app = LOCAL.includes(origin) ? 'http://127.0.0.1:4200' : origin;
  return [
    '@echo off',
    'chcp 65001 >nul',
    'title Benouly: Scalable verbinden',
    `set "APP=${app}"`,
    'set "ORDNER=%LOCALAPPDATA%\\Benouly"',
    'if not exist "%ORDNER%" mkdir "%ORDNER%"',
    'echo Einen Moment, das Abruf-Skript wird aus deiner App geholt.',
    `powershell -NoProfile -ExecutionPolicy Bypass -Command "$ProgressPreference='SilentlyContinue'; try { Invoke-WebRequest -UseBasicParsing '%APP%/scalable-abruf.ps1' -OutFile ($env:ORDNER + '\\scalable-abruf.ps1') } catch { exit 1 }"`,
    'if errorlevel 1 (',
    '  echo Deine App antwortet nicht unter %APP%. Starte sie und klicke diese Datei dann noch einmal an.',
    '  pause',
    '  exit /b 1',
    ')',
    `powershell -NoProfile -ExecutionPolicy Bypass -File "%ORDNER%\\scalable-abruf.ps1" -Automatisch -App "%APP%" -KontoId ${accountId}`,
    'echo.',
    'pause',
    '',
  ].join('\r\n');
}
