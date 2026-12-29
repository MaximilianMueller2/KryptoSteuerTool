<#
Holt Depot, Guthaben und Kurse von Scalable Capital und gibt sie an Benouly weiter.

Gefragt wird nur "scalable-cli.exe", das offizielle Programm von Scalable Capital. Dieses Skript ruft davon ausschließlich lesende Befehle auf
und nur in einer Anmeldung mit Schreibsperre (login --local-read-only). Passwort und Anmeldung sieht weder dieses Skript noch die App.

Einmal abrufen:         powershell -ExecutionPolicy Bypass -File .\scalable-abruf.ps1
Ab jetzt jede Stunde:   powershell -ExecutionPolicy Bypass -File .\scalable-abruf.ps1 -Automatisch
Wieder abschalten:      powershell -ExecutionPolicy Bypass -File .\scalable-abruf.ps1 -Beenden
#>
param(
    [string]$App = 'http://127.0.0.1:4200',  # Adresse, unter der die App läuft
    [string]$Cli,                            # Pfad zu scalable-cli.exe; ohne Angabe im Ordner dieses Skripts und im PATH gesucht
    [string]$Konto,                          # Name des Kontos in der App, falls es mehrere bei Scalable gibt
    [switch]$Automatisch,
    [switch]$Beenden,
    [switch]$Still                           # für die Aufgabenplanung: nie nachfragen, nie anmelden
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$App = $App.TrimEnd('/')
$Aufgabe = 'Benouly Scalable-Abruf'
$Ordner = Join-Path $env:LOCALAPPDATA 'Benouly'

function Stop-Script([string]$Text) { Write-Host $Text -ForegroundColor Yellow; exit 1 }

# Antwort des Programms als Text; Beträge werden hier nie umgewandelt.
function Invoke-Cli([string[]]$Arguments) {
    $old = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { $text = (& $Cli @Arguments 2>$null) -join "`n" } finally { $ErrorActionPreference = $old }
    try { $json = $text | ConvertFrom-Json } catch { $json = $null }
    $code = $null
    if ($null -eq $json) { $code = 'no_answer' } elseif (-not $json.ok) { $code = 'unknown'; if ($json.error.code) { $code = [string]$json.error.code } }
    return [pscustomobject]@{ Text = $text; Json = $json; Code = $code }
}

function Send-ToApp([string]$Body) {
    try {
        return Invoke-RestMethod -Method Post -Uri "$App/api/accounts/$($account.id)/scalable" -ContentType 'application/json; charset=utf-8' -Body ([Text.Encoding]::UTF8.GetBytes($Body)) -UseBasicParsing
    } catch {
        $detail = $_.ErrorDetails.Message
        if (-not $detail -and $_.Exception.Response) { $detail = (New-Object IO.StreamReader($_.Exception.Response.GetResponseStream(), [Text.Encoding]::UTF8)).ReadToEnd() }
        try { $detail = ($detail | ConvertFrom-Json).detail } catch { $detail = $null }
        if (-not $detail) { $detail = "Die App unter $App nimmt die Daten nicht an: $($_.Exception.Message)" }
        Stop-Script $detail
    }
}

if ($Beenden) {
    if (Get-ScheduledTask -TaskName $Aufgabe -ErrorAction SilentlyContinue) { Unregister-ScheduledTask -TaskName $Aufgabe -Confirm:$false; Write-Host 'Der stündliche Abruf ist abgeschaltet.' } else { Write-Host 'Es war kein stündlicher Abruf eingerichtet.' }
    exit 0
}

if (-not $Cli) {
    $near = Join-Path $PSScriptRoot 'scalable-cli.exe'
    $known = Get-Command 'scalable-cli.exe' -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (Test-Path $near) { $Cli = $near } elseif ($known) { $Cli = $known.Source }
}
if (-not $Cli -or -not (Test-Path $Cli)) { Stop-Script 'scalable-cli.exe fehlt. Lege dieses Skript in denselben Ordner wie das Programm oder nenne den Pfad mit -Cli.' }
$Cli = (Resolve-Path $Cli).Path

try { $accounts = Invoke-RestMethod -Uri "$App/api/accounts" -UseBasicParsing } catch { Stop-Script "Die App antwortet nicht unter $App. Starte sie zuerst oder nenne ihre Adresse mit -App." }
$found = @($accounts | Where-Object { $_.platform -replace '[^A-Za-z]' -match '^scalable' -and (-not $Konto -or $_.name -eq $Konto) })
if ($found.Count -eq 0) { Stop-Script 'In der App gibt es dieses Konto bei Scalable noch nicht. Lege es dort unter "Konten" an.' }
if ($found.Count -gt 1) { Stop-Script "Es gibt mehrere Konten bei Scalable. Nenne eins davon mit -Konto: $(($found | ForEach-Object { $_.name }) -join ', ')" }
$account = $found[0]

# Ohne gültige Anmeldung mit Schreibsperre fragt das Skript nichts ab.
function Get-SessionProblem {
    $who = Invoke-Cli @('whoami', '--json')
    if ($who.Code) { return $who.Code }
    if ($who.Json.data.session.local_read_only -ne $true) { return 'not_read_only' }
    return $null
}
$problem = Get-SessionProblem
if ($problem -in 'no_session', 'refresh_relogin_required', 'session_changed', 'not_read_only' -and -not $Still) {
    Write-Host 'Melde dich jetzt bei Scalable an. Die Anmeldung läuft über deinen Browser und gilt nur zum Lesen.'
    & $Cli login --local-read-only
    $problem = Get-SessionProblem
}

$parts = [ordered]@{}
if (-not $problem) {
    foreach ($step in @(@('holdings', 'holdings'), @('cash', 'cash-breakdown'), @('transactions', 'transactions'))) {
        $answer = Invoke-Cli @('broker', $step[1], '--json')
        # Ohne Umsätze fehlt nur der Hinweis auf neue Käufe.
        if (-not $answer.Code) { $parts[$step[0]] = $answer.Text } elseif ($step[0] -ne 'transactions') { $problem = $answer.Code; break }
    }
}
if ($problem) { [void](Send-ToApp (@{ problem = $problem } | ConvertTo-Json -Compress)); exit 1 }

# Kurse auch für Papiere, die bei einem anderen Broker liegen.
$isins = @(Invoke-RestMethod -Uri "$App/api/accounts/$($account.id)/scalable/isins" -UseBasicParsing | ForEach-Object { $_ } | Where-Object { $_ -match '^[A-Z]{2}[A-Z0-9]{9}[0-9]$' } | Select-Object -First 100)
if ($isins.Count -gt 0) {
    $quotes = Invoke-Cli @('quotes', '--isin', ($isins -join ','), '--json')
    if (-not $quotes.Code) { $parts['quotes'] = $quotes.Text }
}

$result = Send-ToApp ('{' + (($parts.GetEnumerator() | ForEach-Object { '"' + $_.Key + '":' + $_.Value }) -join ',') + '}')
Write-Host "Fertig: $($result.papers) Wertpapiere und dein Guthaben stehen jetzt in der App, dazu $($result.quotes) Kurse." -ForegroundColor Green

if ($Automatisch) {
    # Eine eigene Kopie, damit der Abruf weiterläuft, wenn der Download gelöscht wird.
    [void](New-Item -ItemType Directory -Force $Ordner)
    $copy = Join-Path $Ordner 'scalable-abruf.ps1'
    if ($PSCommandPath -ne $copy) { Copy-Item $PSCommandPath $copy -Force }
    $arguments = "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File `"$copy`" -Still -App `"$App`" -Cli `"$Cli`""
    if ($Konto) { $arguments += ' -Konto "' + $Konto.Replace('"', '') + '"' }
    $action = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument $arguments
    $trigger = New-ScheduledTaskTrigger -Once -At (Get-Date).AddHours(1) -RepetitionInterval (New-TimeSpan -Hours 1)
    $settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Minutes 5)
    [void](Register-ScheduledTask -TaskName $Aufgabe -Action $action -Trigger $trigger -Settings $settings -Description 'Liest Depot und Guthaben bei Scalable und gibt sie an Benouly weiter. Nur lesend.' -Force)
    Write-Host 'Ab jetzt läuft der Abruf jede Stunde, solange du an Windows angemeldet bist. Etwa einmal in der Woche verlangt Scalable eine neue Anmeldung; die App sagt es dir.'
}
