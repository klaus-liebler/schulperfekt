<#
.SYNOPSIS
  Schulungsbetrieb (FK-14): bis zu 20 SchulPerfekt-Instanzen mit je eigener Datenbank aufsetzen und ihre Spielzeit gemeinsam steuern.

.DESCRIPTION
  Jede Instanz ist ein eigener Server-Prozess (Port 5301, 5302, …) mit eigener Datenbank schulperfekt_i01, schulperfekt_i02, … im
  PostgreSQL-Container aus deploy/docker-compose.yml. Instanzen entstehen als Kopie einer Vorlage (eine je Sprungmarke der turbulenten
  Woche) und sind damit in Sekunden da. Arbeitsverzeichnis: .instanzen/ im Repository (nicht versioniert; enthält Programm, Schlüssel,
  Protokolle und den Stand).

  Befehle:
    vorlagen                       Programm veröffentlichen und alle Vorlagen bauen (einmal je Softwarestand, dauert einige Minuten)
    starten  [-Anzahl 12] [-Marke mo-0715] [-Rechner localhost]
                                   Instanzen starten (fehlende Datenbanken werden aus der Vorlage der Marke kopiert)
    liste                          Adressen, Spielzeit und Tempo aller Instanzen
    marken                         Sprungmarken mit Zustand
    springen <marke>               alle (oder -Instanzen 1,3) zur Marke springen lassen – Zeit danach angehalten
    weiter | anhalten              Spielzeit laufen lassen bzw. anhalten
    tempo <wert>                   Tempo setzen (0,1 Zeitlupe … 60 Zeitraffer, 0 = anhalten)
    stellen <Zeitpunkt>            Spielzeit vorwärts stellen, z. B. 2026-11-24T10:00:00+01:00
    drehbuch an|aus                Szenen der Woche automatisch weiterlaufen lassen oder nicht
    sperren | freigeben            Teilnehmende dürfen ihre Spielzeit selbst steuern (freigeben) oder nicht (sperren)
    stoppen                        Instanzen beenden (Datenbanken bleiben, Neustart setzt dort fort)
    entfernen                      Instanzen beenden und ihre Datenbanken löschen (Vorlagen bleiben)

.EXAMPLE
  .\werkzeuge\instanzen.ps1 vorlagen
  .\werkzeuge\instanzen.ps1 starten -Anzahl 20 -Marke mo-0715
  .\werkzeuge\instanzen.ps1 springen di-1010
  .\werkzeuge\instanzen.ps1 tempo 0.1
#>
param(
    [Parameter(Position = 0)][string]$Befehl = "liste",
    [Parameter(Position = 1)][string]$Wert,
    [int]$Anzahl = 12,
    [string]$Marke = "mo-0715",
    [int[]]$Instanzen,
    [string]$Rechner = "localhost",
    [int]$Basisport = 5300,
    [string]$Datenbank = "Host=127.0.0.1;Port=5440;Username=schulperfekt;Password=entwicklung",
    [switch]$OhneVeroeffentlichen
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false
Add-Type -AssemblyName System.Net.Http

$Repo = Split-Path -Parent $PSScriptRoot
$Arbeit = Join-Path $Repo ".instanzen"
$Programm = Join-Path $Arbeit "app"
$ZustandDatei = Join-Path $Arbeit "zustand.json"
$Compose = Join-Path $Repo "deploy/docker-compose.yml"
$Kopf = "X-Schulung-Schluessel"

function Zufall([int]$bytes) {
    $b = New-Object byte[] $bytes
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
    return $b
}

function Zustand {
    New-Item -ItemType Directory -Force $Arbeit | Out-Null
    if (Test-Path $ZustandDatei) {
        return Get-Content $ZustandDatei -Raw -Encoding UTF8 | ConvertFrom-Json
    }
    # Feldschlüssel gemeinsam für Vorlagen und Instanzen (FK-14 R7), Leitstandschlüssel für die Steuerung – beide nur hier, nie im Repository
    $z = [pscustomobject]@{
        feldschluessel = [Convert]::ToBase64String((Zufall 32))
        leitstand      = ([Convert]::ToBase64String((Zufall 24)) -replace '[+/=]', '')
        instanzen      = @()
    }
    Speichern $z
    return $z
}

function Speichern($z) {
    $z | ConvertTo-Json -Depth 5 | Set-Content $ZustandDatei -Encoding UTF8
}

function Name([int]$nr) { "i{0:00}" -f $nr }

function Datenbankname([int]$nr) { "schulperfekt_" + (Name $nr) }

function Adresse([int]$nr) { "http://${Rechner}:$($Basisport + $nr)/" }

# Programme, die Fortschritt auf stderr schreiben (docker, dotnet): in Windows PowerShell 5.1 sonst ein Abbruch durch $ErrorActionPreference
function Nativ([scriptblock]$befehl) {
    $alt = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    try { & $befehl 2>&1 | ForEach-Object { "$_" } } finally { $ErrorActionPreference = $alt }
}

function DatenbankStarten {
    Write-Host "PostgreSQL-Container starten …"
    Nativ { docker compose -f $Compose up -d --wait db } | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Docker-Container der Datenbank startet nicht (läuft Docker Desktop?)." }
}

function Veroeffentlichen {
    if ($OhneVeroeffentlichen -and (Test-Path (Join-Path $Programm "SchulPerfekt.Web.dll"))) { return }
    Write-Host "Programm veröffentlichen nach $Programm …"
    Nativ { dotnet publish (Join-Path $Repo "src/SchulPerfekt.Web/SchulPerfekt.Web.csproj") -c Release -o $Programm --nologo -v q } | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish fehlgeschlagen." }
}

function Umgebung($z, [string]$db, [string]$daten) {
    # Geheimnisse über Umgebungsvariablen (nicht in der Prozessliste); der Kindprozess erbt sie
    $env:ASPNETCORE_ENVIRONMENT = "Production"
    $env:Sicherheit__Feldschluessel = $z.feldschluessel
    $env:Schulung__Schluessel = $z.leitstand
    $env:ConnectionStrings__SchulPerfekt = "$Datenbank;Database=$db;Maximum Pool Size=15"
    $env:Speicher__Daten = $daten
    $env:Anmeldung__Testanmeldung = "true"
    $env:Schulung__Aktiv = "true"
}

function Instanzliste($z) {
    $alle = @($z.instanzen)
    if ($Instanzen) { $alle = $alle | Where-Object { $Instanzen -contains $_.nr } }
    return $alle
}

function Laeuft($i) {
    if (-not $i.pid) { return $false }
    $p = Get-Process -Id $i.pid -ErrorAction SilentlyContinue
    return $null -ne $p -and $p.ProcessName -eq "dotnet"
}

# Mehrere Instanzen gleichzeitig ansprechen (Windows PowerShell 5.1 hat kein ForEach-Object -Parallel)
function Alle($z, [string]$pfad, [string]$methode = "POST") {
    $http = New-Object System.Net.Http.HttpClient
    $http.Timeout = [TimeSpan]::FromMinutes(3)
    $http.DefaultRequestHeaders.Add($Kopf, $z.leitstand)
    $auftraege = @()
    foreach ($i in (Instanzliste $z)) {
        $url = "http://localhost:$($Basisport + $i.nr)/schulung/$pfad"
        $t = if ($methode -eq "POST") { $http.PostAsync($url, (New-Object System.Net.Http.StringContent "")) } else { $http.GetAsync($url) }
        $auftraege += [pscustomobject]@{ nr = $i.nr; t = $t }
    }
    $ergebnisse = @()
    foreach ($a in $auftraege) {
        try {
            $antwort = $a.t.GetAwaiter().GetResult()
            $text = $antwort.Content.ReadAsStringAsync().GetAwaiter().GetResult()
            if ($antwort.IsSuccessStatusCode) {
                $ergebnisse += [pscustomobject]@{ nr = $a.nr; ok = $true; stand = ($text | ConvertFrom-Json) }
            } else {
                $meldung = try { ($text | ConvertFrom-Json).detail } catch { $text }
                $ergebnisse += [pscustomobject]@{ nr = $a.nr; ok = $false; fehler = "$([int]$antwort.StatusCode): $meldung" }
            }
        } catch {
            $ergebnisse += [pscustomobject]@{ nr = $a.nr; ok = $false; fehler = $_.Exception.GetBaseException().Message }
        }
    }
    $http.Dispose()
    return $ergebnisse
}

function Tempotext($s) {
    if ($s.wartung) { return "Zeitsprung läuft" }
    if ($s.tempo -eq 0) { return "angehalten" }
    return "läuft ×$($s.tempo)"
}

function Zeigen($ergebnisse) {
    foreach ($e in $ergebnisse | Sort-Object nr) {
        if ($e.ok) {
            $s = $e.stand
            $zeit = ([DateTimeOffset]::Parse($s.spielzeit)).ToOffset([TimeSpan]::FromHours(1)).ToString("ddd dd.MM. HH:mm:ss", [Globalization.CultureInfo]::GetCultureInfo("de-DE"))
            "{0}  {1,-26}  {2}  {3,-16}  Marke {4}{5}{6}" -f (Name $e.nr), (Adresse $e.nr), $zeit, (Tempotext $s), $s.marke,
                $(if (-not $s.drehbuch) { "  Drehbuch aus" } else { "" }), $(if (-not $s.teilnehmerSteuern) { "  gesperrt" } else { "" })
        } else {
            Write-Host ("{0}  {1}" -f (Name $e.nr), $e.fehler) -ForegroundColor Red
        }
    }
}

function WartenBisBereit($z, $liste) {
    $bis = (Get-Date).AddMinutes(3)
    foreach ($i in $liste) {
        while ($true) {
            try {
                Invoke-WebRequest -UseBasicParsing "http://localhost:$($Basisport + $i.nr)/schulung/stand" -TimeoutSec 5 | Out-Null
                break
            } catch {
                if (-not (Laeuft $i)) { throw "Instanz $(Name $i.nr) hat sich beendet – siehe $Arbeit\$(Name $i.nr)\server.log" }
                if ((Get-Date) -gt $bis) { throw "Instanz $(Name $i.nr) antwortet nicht – siehe $Arbeit\$(Name $i.nr)\server.log" }
                Start-Sleep -Milliseconds 500
            }
        }
    }
}

$z = Zustand
switch ($Befehl) {
    "vorlagen" {
        DatenbankStarten
        Veroeffentlichen
        $daten = Join-Path $Arbeit "bau"
        New-Item -ItemType Directory -Force $daten | Out-Null
        Umgebung $z "schulperfekt_vorlage_bau" $daten
        $env:Schulung__VorlagenBauen = "true"
        $env:Hintergrund__Aus = "true"
        Write-Host "Vorlagen bauen (Protokoll: $daten\bau.log) …"
        $p = Start-Process dotnet -ArgumentList "SchulPerfekt.Web.dll" -WorkingDirectory $Programm -NoNewWindow -PassThru `
            -RedirectStandardOutput (Join-Path $daten "bau.log") -RedirectStandardError (Join-Path $daten "bau-fehler.log")
        $null = $p.Handle # sonst kennt Windows PowerShell den Rückgabewert nicht
        $p.WaitForExit()
        Remove-Item Env:Schulung__VorlagenBauen, Env:Hintergrund__Aus
        Get-Content (Join-Path $daten "bau.log") -Encoding UTF8 | Select-String "Vorlage |Vorlagenbau fertig|✗|fail|crit" | ForEach-Object { $_.Line }
        if ($p.ExitCode -ne 0) { Write-Host "Vorlagenbau mit Fehlern beendet (Code $($p.ExitCode)), siehe $daten\bau.log" -ForegroundColor Yellow; exit $p.ExitCode }
        Write-Host "Vorlagen fertig. Weiter mit: .\werkzeuge\instanzen.ps1 starten -Anzahl 12" -ForegroundColor Green
    }
    "starten" {
        if ($Anzahl -lt 1 -or $Anzahl -gt 20) { throw "Anzahl 1 bis 20." }
        DatenbankStarten
        Veroeffentlichen
        $liste = @()
        foreach ($nr in 1..$Anzahl) {
            $alt = @($z.instanzen) | Where-Object { $_.nr -eq $nr } | Select-Object -First 1
            if ($alt -and (Laeuft $alt)) { $liste += $alt; continue }
            $daten = Join-Path $Arbeit (Name $nr)
            New-Item -ItemType Directory -Force $daten | Out-Null
            Umgebung $z (Datenbankname $nr) $daten
            $env:Schulung__Instanz = Name $nr
            $env:Schulung__Startmarke = $Marke
            $env:OeffentlicheAdresse = Adresse $nr
            $p = Start-Process dotnet -ArgumentList "SchulPerfekt.Web.dll", "--urls", "http://0.0.0.0:$($Basisport + $nr)" -WorkingDirectory $Programm `
                -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $daten "server.log") -RedirectStandardError (Join-Path $daten "server-fehler.log")
            $liste += [pscustomobject]@{ nr = $nr; pid = $p.Id }
            Write-Host "$(Name $nr) gestartet (Prozess $($p.Id))"
        }
        $z.instanzen = @(@($z.instanzen) | Where-Object { $_.nr -gt $Anzahl }) + $liste
        Speichern $z
        WartenBisBereit $z $liste
        Zeigen (Alle $z "stand" "GET")
    }
    "liste" { Zeigen (Alle $z "stand" "GET") }
    "marken" {
        $erste = @($z.instanzen) | Select-Object -First 1
        if (-not $erste) { throw "Keine Instanz läuft; Marken stehen auch in docs/spezifikation/fachkonzepte/14-schulungsbetrieb-instanzen-und-spielzeit.md" }
        (Invoke-RestMethod "http://localhost:$($Basisport + $erste.nr)/schulung/marken") | ForEach-Object { "{0,-13} {1}`n              {2}" -f $_.id, $_.titel, $_.zustand }
    }
    "springen" {
        if (-not $Wert) { throw "Welche Marke? .\werkzeuge\instanzen.ps1 marken" }
        Zeigen (Alle $z "springen/$Wert")
    }
    "weiter" { Zeigen (Alle $z "weiter") }
    "anhalten" { Zeigen (Alle $z "anhalten") }
    "tempo" { Zeigen (Alle $z ("tempo?wert=" + ([double]::Parse($Wert.Replace(',', '.'), [Globalization.CultureInfo]::InvariantCulture)).ToString([Globalization.CultureInfo]::InvariantCulture))) }
    "stellen" { Zeigen (Alle $z ("stellen?zeit=" + [Uri]::EscapeDataString($Wert))) }
    "drehbuch" { Zeigen (Alle $z ("drehbuch?an=" + ($Wert -ne "aus").ToString().ToLowerInvariant())) }
    "sperren" { Zeigen (Alle $z "teilnehmer?erlaubt=false") }
    "freigeben" { Zeigen (Alle $z "teilnehmer?erlaubt=true") }
    { $_ -in "stoppen", "entfernen" } {
        foreach ($i in (Instanzliste $z)) {
            if (Laeuft $i) { Stop-Process -Id $i.pid -Force; Write-Host "$(Name $i.nr) beendet" }
        }
        if ($Befehl -eq "entfernen") {
            # nur gekennzeichnete Instanzdatenbanken (FK-14 R2)
            $namen = (Instanzliste $z) | ForEach-Object { "'" + (Datenbankname $_.nr) + "'" }
            if ($namen) {
                $sql = "SELECT datname FROM pg_database WHERE datname IN ($($namen -join ',')) AND shobj_description(oid, 'pg_database') LIKE 'SchulPerfekt-Schulungsinstanz%'"
                $loeschen = Nativ { docker compose -f $Compose exec -T db psql -U schulperfekt -d postgres -tA -c $sql }
                foreach ($n in ($loeschen | Where-Object { $_ -match '^schulperfekt_i\d\d$' })) {
                    Nativ { docker compose -f $Compose exec -T db psql -U schulperfekt -d postgres -c "DROP DATABASE `"$n`" WITH (FORCE)" } | Out-Null
                    Write-Host "Datenbank $n gelöscht"
                }
            }
            $bleiben = @($z.instanzen) | Where-Object { $Instanzen -and $Instanzen -notcontains $_.nr }
            $z.instanzen = @($bleiben)
        }
        Speichern $z
    }
    default { Get-Help $PSCommandPath -Detailed }
}
