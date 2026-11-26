<#
.SYNOPSIS
    SchulPerfekt auf einen Server ausrollen (Fahrplan I6): Docker-Abbild lokal bauen, mit dem Kit hochladen und auf dem Server
    mit sudo einspielen. Datenbank-Sicherung vorher, Gesundheitsprüfung danach, bei Fehler automatisch zurück zur vorigen Version.
    Jeder Schritt auf einem Server nur nach Klaus' Go (fahrplan.md).
.EXAMPLE
    .\deploy\server\deploy.ps1 -Ziel admin@schulperfekt.example.org            # bauen, hochladen, einspielen
.EXAMPLE
    .\deploy\server\deploy.ps1 -Ziel admin@schulperfekt.example.org -DbNeu     # Datenbank sichern, leeren und neu aufbauen
.EXAMPLE
    .\deploy\server\deploy.ps1 -Ziel admin@schulperfekt.example.org -NurKit    # nur das Kit nach /tmp/schulperfekt-kit (für die Schritte)
.EXAMPLE
    .\deploy\server\deploy.ps1 -NurBauen                                        # nur das Abbild bauen und testen
#>
param(
    [string] $Ziel,
    [string] $Schluessel,
    [switch] $NurKit,
    [switch] $NurBauen,
    [switch] $DbNeu,
    [switch] $OhneRueckfrage
)

$ErrorActionPreference = "Stop"
$wurzel = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$ausgabe = Join-Path $wurzel "deploy\ausgabe"
New-Item -ItemType Directory -Force $ausgabe | Out-Null
if (-not $NurBauen -and -not $Ziel) { throw "-Ziel fehlt (z. B. admin@schulperfekt.example.org)." }
$sshArgs = @()
if ($Schluessel -and (Test-Path $Schluessel)) { $sshArgs = @("-i", $Schluessel) }

function Kit-Hochladen {
    Write-Host "» Kit nach ${Ziel}:/tmp/schulperfekt-kit" -ForegroundColor Cyan
    $kit = Join-Path $ausgabe "schulperfekt-kit.tar.gz"
    tar -czf $kit -C (Join-Path $wurzel "deploy\server") --exclude=deploy.ps1 .
    scp @sshArgs $kit "${Ziel}:/tmp/schulperfekt-kit.tar.gz"
    if ($LASTEXITCODE -ne 0) { throw "Hochladen des Kits gescheitert." }
    ssh @sshArgs $Ziel "rm -rf /tmp/schulperfekt-kit && mkdir -p /tmp/schulperfekt-kit && tar -xzf /tmp/schulperfekt-kit.tar.gz -C /tmp/schulperfekt-kit && rm /tmp/schulperfekt-kit.tar.gz && chmod +x /tmp/schulperfekt-kit/schritte/*.sh /tmp/schulperfekt-kit/werkzeuge/*.sh"
}

if ($DbNeu -and -not $OhneRueckfrage) {
    Write-Host "! -DbNeu: Die Datenbank auf dem Server wird gesichert, geleert und aus Start- und Demodaten neu aufgebaut." -ForegroundColor Yellow
    if ((Read-Host "  Fortfahren? (j/N)") -notmatch '^(j|ja|y|yes)$') { Write-Host "Abgebrochen – nichts geändert."; return }
}
if ($NurKit) { Kit-Hochladen; return }

$version = "{0}-{1}" -f (Get-Date -Format "yyyyMMdd-HHmm"), (git -C $wurzel rev-parse --short HEAD)
if (git -C $wurzel status --porcelain --untracked-files=no) { $version += "-geaendert" }
Write-Host "» Abbild schulperfekt:$version bauen" -ForegroundColor Cyan
docker build -f (Join-Path $wurzel "deploy\Dockerfile") -t "schulperfekt:$version" $wurzel
if ($LASTEXITCODE -ne 0) { throw "Build fehlgeschlagen." }
$archiv = Join-Path $ausgabe "schulperfekt-$version.tar.gz"
# docker save | gzip über cmd, damit PowerShell den Binärstrom nicht umkodiert
cmd /c "docker save schulperfekt:$version | `"$env:ProgramFiles\Git\usr\bin\gzip.exe`" -6 > `"$archiv`""
if ($LASTEXITCODE -ne 0 -or (Get-Item $archiv).Length -lt 1MB) { throw "Abbild konnte nicht gespeichert werden." }
Write-Host ("✓ gebaut: {0} ({1:N0} MB)" -f $archiv, ((Get-Item $archiv).Length / 1MB)) -ForegroundColor Green
if ($NurBauen) { return }

Kit-Hochladen
Write-Host "» Abbild hochladen" -ForegroundColor Cyan
scp @sshArgs $archiv "${Ziel}:/tmp/schulperfekt-$version.tar.gz"
if ($LASTEXITCODE -ne 0) { throw "Hochladen des Abbilds gescheitert." }
Write-Host "» einspielen (sudo fragt nach dem Passwort)" -ForegroundColor Cyan
$dbNeuArg = if ($DbNeu) { "--db-neu " } else { "" }
ssh @sshArgs -t $Ziel "sudo bash /tmp/schulperfekt-kit/schritte/ausrollen.sh $dbNeuArg/tmp/schulperfekt-$version.tar.gz $version"
if ($LASTEXITCODE -ne 0) { throw "Einspielen fehlgeschlagen – Meldung oben (die vorige Version läuft weiter)." }
Remove-Item $archiv
Write-Host "✓ ausgerollt: schulperfekt:$version" -ForegroundColor Green
