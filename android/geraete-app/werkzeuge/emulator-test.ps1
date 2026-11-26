<#
.SYNOPSIS
  Ende-zu-Ende-Test der Geräte-App auf dem Android-Emulator gegen den lokalen SchulPerfekt-Server (FA-1525).

.DESCRIPTION
  Voraussetzungen (einmalig, siehe ../README.md):
    - Android SDK mit cmdline-tools, platform-tools, emulator und einem AOSP-Abbild ohne Google-Dienste
    - Umgebungsvariable ANDROID_HOME (oder ANDROID_SDK_ROOT), JDK 17+ (JAVA_HOME)
    - SchulPerfekt-Server läuft im Entwicklungsmodus (Testanmeldung an) auf http://localhost:5300
    - Hardware-Beschleunigung (Windows: Windows Hypervisor Platform / WHPX)

  Ablauf: frischer Emulator → App installieren → Device Owner → Einrichtungscode über die API → Einrichtung und Abgleich
  (Instrumentierungstest) → Fernsperre → Entsperren → Prüfungsmodus → Fernlöschen (Emulator setzt sich zurück).
#>
param(
    [string]$Server = "http://localhost:5300",
    [string]$Abbild = "system-images;android-35;default;x86_64",
    [string]$Avd = "schulperfekt-test",
    [string]$Konto = "leon.martens",
    [string]$Lehrkraft = "katrin.lorenz",
    [switch]$MitFenster
)

$ErrorActionPreference = "Stop"
# Windows PowerShell 5.1: Fortschrittsanzeige von Invoke-WebRequest stürzt ohne Konsole ab (NullReferenceException),
# und Text an Programme ginge sonst mit BOM hinaus („?no“ bei avdmanager)
$ProgressPreference = "SilentlyContinue"
$OutputEncoding = New-Object System.Text.UTF8Encoding $false
foreach ($v in "ANDROID_HOME", "JAVA_HOME") {
    # in einer Sitzung, die vor dem Setzen der Benutzervariablen gestartet wurde
    if (-not [Environment]::GetEnvironmentVariable($v, "Process")) { [Environment]::SetEnvironmentVariable($v, [Environment]::GetEnvironmentVariable($v, "User"), "Process") }
}
$sdk = if ($env:ANDROID_HOME) { $env:ANDROID_HOME } else { $env:ANDROID_SDK_ROOT }
if (-not $sdk) { throw "ANDROID_HOME ist nicht gesetzt – bitte zuerst das Android SDK installieren (README.md)." }
$adb = Join-Path $sdk "platform-tools\adb.exe"
$emulator = Join-Path $sdk "emulator\emulator.exe"
$avdmanager = Join-Path $sdk "cmdline-tools\latest\bin\avdmanager.bat"
$projekt = Split-Path $PSScriptRoot -Parent
$paket = "de.schulperfekt.geraete"
$serverImEmulator = ($Server -replace "localhost", "10.0.2.2" -replace "127\.0\.0\.1", "10.0.2.2").TrimEnd("/") + "/"

function Schritt([string]$text) { Write-Host "`n== $text" -ForegroundColor Cyan }

function Instrumentieren([hashtable]$argumente, [string]$test) {
    $a = @("shell", "am", "instrument", "-w", "-e", "class", "$paket.GeraeteAppTest#$test")
    foreach ($k in $argumente.Keys) { $a += @("-e", $k, $argumente[$k]) }
    $a += "$paket.test/androidx.test.runner.AndroidJUnitRunner"
    $ausgabe = & $adb @a | Out-String
    Write-Host $ausgabe
    if ($ausgabe -notmatch "OK \(\d+ test") { throw "Instrumentierungstest $test fehlgeschlagen." }
}

# HTTP über curl.exe (Teil von Windows) mit Cookie-Datei – Invoke-WebRequest in Windows PowerShell 5.1 stürzt ohne Konsole ab
$kekse = Join-Path $env:TEMP "schulperfekt-emulator-test.cookies"
function Server([string]$methode, [string]$pfad, [string[]]$formular = @()) {
    $a = @("-s", "-S", "-X", $methode, "-b", $kekse, "-c", $kekse)
    foreach ($f in $formular) { $a += @("--data-urlencode", $f) }
    $antwort = & curl.exe @a "$Server$pfad"
    if ($LASTEXITCODE -ne 0) { throw "Serveraufruf $pfad fehlgeschlagen." }
    if ($antwort) { $antwort | ConvertFrom-Json | ForEach-Object { $_ } } # 5.1 gibt Arrays als ein Objekt aus – hier auflösen
}

function Befehl([string]$art, [string]$parameter = "") {
    $pfad = "/api/geraete/$script:geraetId/befehl?art=$art"
    if ($parameter) { $pfad += "&parameter=" + [uri]::EscapeDataString($parameter) }
    Write-Host (Server "POST" $pfad).meldung
}

Schritt "Emulator-Abbild und AVD"
# neue Android-CLI (cmdline-tools ab 23): Paketnamen mit „/“ statt „;“ – das alte sdkmanager.bat zerlegt Namen am Semikolon
& (Join-Path $sdk "cmdline-tools\latest\bin\android.exe") sdk install --sdk=$sdk ($Abbild -replace ";", "/") "platform-tools" "emulator" | Out-Null
# adb-Dienst eigenständig starten, sonst erbt er die umgeleitete Ausgabe des Skripts und hält die Protokolldatei offen
Start-Process -FilePath $adb -ArgumentList "start-server" -WindowStyle Hidden # ohne -Wait: das wartet in 5.1 auch auf den Dienst selbst
Start-Sleep -Seconds 3
cmd /c "echo no|`"$avdmanager`" create avd -n $Avd -k `"$Abbild`" --force" | Out-Null

Schritt "Emulator starten (frisch, ohne Google-Dienste)"
$fenster = if ($MitFenster) { @() } else { @("-no-window") }
$prozess = Start-Process -FilePath $emulator -ArgumentList (@("-avd", $Avd, "-wipe-data", "-no-audio", "-no-boot-anim", "-no-snapshot") + $fenster) -PassThru
& $adb wait-for-device
do { Start-Sleep -Seconds 3 } until ((& $adb shell getprop sys.boot_completed).Trim() -eq "1")
# das Netz des Emulators steht oft erst einige Sekunden nach dem Hochfahren; warten, bis der Rechner (10.0.2.2) erreichbar ist
$versuche = 0
do { Start-Sleep -Seconds 2; $versuche++; $netz = (& $adb shell "ping -c 1 -W 1 10.0.2.2 >/dev/null 2>&1 && echo ja") } until ("$netz".Trim() -eq "ja" -or $versuche -ge 60)
if ("$netz".Trim() -ne "ja") { throw "Der Emulator erreicht den Rechner (10.0.2.2) nicht." }

try {
    Schritt "App bauen und installieren"
    Push-Location $projekt
    & .\gradlew.bat assembleDebug assembleDebugAndroidTest
    if ($LASTEXITCODE -ne 0) { throw "Gradle-Build fehlgeschlagen." }
    Pop-Location
    & $adb install -r -t (Join-Path $projekt "app\build\outputs\apk\debug\app-debug.apk")
    & $adb install -r -t (Join-Path $projekt "app\build\outputs\apk\androidTest\debug\app-debug-androidTest.apk")

    Schritt "Device Owner setzen"
    & $adb shell dpm set-device-owner "$paket/.Verwaltungsempfaenger"
    Instrumentieren @{} "ist_Device_Owner"

    Schritt "Einrichtungscode über die API (Testanmeldung $Konto)"
    Remove-Item $kekse -ErrorAction SilentlyContinue
    Server "POST" "/anmelden/test" @("benutzername=$Konto", "ReturnUrl=/") | Out-Null
    # eindeutiger Name je Lauf: ein früherer, abgebrochener Lauf hinterlässt ein eingerichtetes Gerät gleichen Namens
    $name = "Emulator " + (Get-Date -Format "yyyyMMdd-HHmmss")
    $auftrag = Server "POST" ("/api/geraete/einrichtungscode?bezeichnung=" + [uri]::EscapeDataString($name))
    if (-not $auftrag.code) { throw "Kein Einrichtungscode – läuft der Server mit Testanmeldung?" }
    Write-Host "Code $($auftrag.code)"

    Schritt "Einrichten und erster Abgleich"
    Instrumentieren @{ server = $serverImEmulator; code = $auftrag.code } "einrichten_und_abgleichen"
    $script:geraetId = (Server "GET" "/api/geraete" | Where-Object { $_.bezeichnung -eq $name -and $_.eingerichtet } | Select-Object -First 1).geraetId

    Schritt "Fernsperre"
    Befehl "Sperren" "Test: Bitte im Sekretariat melden."
    Instrumentieren @{ erwartung = "gesperrt" } "abgleich_setzt_erwarteten_Zustand_um"

    Schritt "Entsperren"
    Befehl "Entsperren"
    Instrumentieren @{ erwartung = "frei" } "abgleich_setzt_erwarteten_Zustand_um"

    Schritt "Abgleichsdienst mit langem Abruf starten"
    & $adb shell am start -n "$paket/.HauptAktivitaet" | Out-Null
    Start-Sleep -Seconds 5

    Schritt "Bildschirmübertragung (FA-1526)"
    # Zustimmung zur Aufnahme im Test vorab erteilen; im Betrieb fragt Android das Kind jedes Mal (FA-1527)
    & $adb shell appops set $paket PROJECT_MEDIA allow
    Server "POST" "/anmelden/test" @("benutzername=julia.berger", "ReturnUrl=/") | Out-Null
    $mia = (Server "GET" "/api/portal/kinder" | Select-Object -First 1).kindId
    Server "POST" "/anmelden/test" @("benutzername=$Konto", "ReturnUrl=/") | Out-Null
    Server "POST" "/api/geraete/$script:geraetId/zuordnen?personId=$mia" | Out-Null
    Server "POST" "/anmelden/test" @("benutzername=$Lehrkraft", "ReturnUrl=/") | Out-Null
    $stunde = Server "GET" "/api/bildschirm/stunden" | Where-Object { $_.lerngruppe -eq "2b" } | Select-Object -First 1
    if (-not $stunde) {
        Write-Host "Übersprungen: Gerade keine Stunde von $Lehrkraft in der 2b. Server für den Test zur Unterrichtszeit starten:" -ForegroundColor Yellow
        Write-Host "  dotnet run --project src/SchulPerfekt.Web -- --Entwicklung:Zeitpunkt=2026-11-23T08:05:00+01:00" -ForegroundColor Yellow
    }
    else {
        $lg = $stunde.lerngruppeId
        # (b) Schüler → Lehrkraft: Gerät bekommt den Befehl über den langen Abruf und sendet seinen Bildschirm
        $ansehen = (Server "POST" "/api/bildschirm/ansehen?lerngruppeId=$lg&geraetId=$script:geraetId").id
        $versuche = 0
        do { Start-Sleep -Seconds 2; $versuche++; $t = (Server "GET" "/api/bildschirm/$ansehen/stand").geraete | Where-Object { $_.geraetId -eq $script:geraetId } }
        until ($t.letztesBild -or $versuche -ge 20)
        if (-not $t.letztesBild) { throw "Kein Bild vom Gerät angekommen." }
        $bild = Join-Path $env:TEMP "schulperfekt-bildschirm.jpg"
        & curl.exe -s -b $kekse -o $bild "$Server/api/bildschirm/$ansehen/bild/$script:geraetId"
        $kopf = [System.IO.File]::ReadAllBytes($bild)
        if ($kopf.Length -lt 1000 -or $kopf[0] -ne 0xFF -or $kopf[1] -ne 0xD8) { throw "Das Bild vom Gerät ist kein JPEG." }
        Write-Host "Schülerbildschirm empfangen: $($kopf.Length) Bytes ($bild), nach $($versuche * 2) s" -ForegroundColor Green

        # (a) Lehrkraft → Klasse: Bild der Lehrkraft im Vollbild auf dem Gerät, Lock-Task aktiv
        $zeigen = (Server "POST" "/api/bildschirm/zeigen?lerngruppeId=$lg").id
        & curl.exe -s -b $kekse -X POST -H "Content-Type: image/jpeg" --data-binary "@$bild" "$Server/api/bildschirm/$zeigen/bild" | Out-Null
        $versuche = 0
        do { Start-Sleep -Seconds 2; $versuche++; $t = (Server "GET" "/api/bildschirm/$zeigen/stand").geraete | Where-Object { $_.geraetId -eq $script:geraetId } }
        until ($t.abgeholt -or $versuche -ge 20)
        if (-not $t.abgeholt) { throw "Das Gerät holt das Bild der Lehrkraft nicht ab." }
        $sperre = & $adb shell dumpsys activity activities | Select-String "mLockTaskModeState"
        Write-Host "Gerät zeigt das Bild der Lehrkraft ($sperre)" -ForegroundColor Green
        if ("$sperre" -notmatch "LOCKED") { throw "Während der Übertragung an die Klasse ist der Lock-Task-Modus nicht aktiv." }

        Server "POST" "/api/bildschirm/$zeigen/ende" | Out-Null
        Server "POST" "/api/bildschirm/$ansehen/ende" | Out-Null
        Start-Sleep -Seconds 5
        $sperre = & $adb shell dumpsys activity activities | Select-String "mLockTaskModeState"
        if ("$sperre" -match "LOCKED") { throw "Nach dem Ende ist das Gerät noch im Lock-Task-Modus." }
        Write-Host "Übertragungen beendet, Gerät wieder frei." -ForegroundColor Green

        Schritt "Unterrichtsprofil mit Fokus-App (FA-1510)"
        $pakete = & $adb shell cmd package query-activities --brief -a android.intent.action.MAIN -c android.intent.category.LAUNCHER |
            ForEach-Object { if ($_ -match '^\s*([A-Za-z][\w.]+)/') { $Matches[1] } } | Where-Object { $_ -ne $paket } | Select-Object -Unique
        $erlaubt = if ($pakete -contains "com.android.settings") { "com.android.settings" } else { $pakete | Select-Object -First 1 }
        $anderes = $pakete | Where-Object { $_ -ne $erlaubt } | Select-Object -First 1
        Write-Host "erlaubt: $erlaubt, auszusetzen z. B.: $anderes"
        Server "POST" "/anmelden/test" @("benutzername=$Konto", "ReturnUrl=/") | Out-Null
        $app = (Server "POST" ("/api/unterricht/lernapp?name=Emulator-App&paket=$erlaubt&adresse=" + [uri]::EscapeDataString("https://test.example/"))).id
        Server "POST" "/anmelden/test" @("benutzername=$Lehrkraft", "ReturnUrl=/") | Out-Null
        $profil = (Server "POST" "/api/unterricht/profil?bezeichnung=Emulator-Profil&lernappId=$app&fokus=$app").id
        Write-Host (Server "POST" "/api/unterricht/aktivieren?lerngruppeId=$lg&profilId=$profil").meldung
        $versuche = 0
        do {
            Start-Sleep -Seconds 2; $versuche++
            $ausgesetzt = & $adb shell dumpsys package $anderes | Select-String "suspended=true"
            $sperre = & $adb shell dumpsys activity activities | Select-String "mLockTaskModeState"
        } until (($ausgesetzt -and "$sperre" -match "LOCKED") -or $versuche -ge 20)
        if (-not $ausgesetzt) { throw "Die nicht freigegebene App $anderes ist nicht ausgesetzt." }
        if ("$sperre" -notmatch "LOCKED") { throw "Die Fokus-App läuft nicht im Lock-Task-Modus." }
        Write-Host "Profil umgesetzt: $anderes ausgesetzt, Fokus-App im Lock-Task-Modus ($sperre)" -ForegroundColor Green

        $aktivierung = (Server "GET" "/api/unterricht/laufend" | Select-Object -First 1).id
        Server "POST" "/api/unterricht/$aktivierung/ende" | Out-Null
        $versuche = 0
        do {
            Start-Sleep -Seconds 2; $versuche++
            $ausgesetzt = & $adb shell dumpsys package $anderes | Select-String "suspended=true"
            $sperre = & $adb shell dumpsys activity activities | Select-String "mLockTaskModeState"
        } until ((-not $ausgesetzt -and "$sperre" -notmatch "LOCKED") -or $versuche -ge 20)
        if ($ausgesetzt -or "$sperre" -match "LOCKED") { throw "Nach dem Ende des Profils ist das Gerät nicht wieder frei." }
        Write-Host "Profil beendet, Apps wieder frei." -ForegroundColor Green
    }
    Server "POST" "/anmelden/test" @("benutzername=$Konto", "ReturnUrl=/") | Out-Null

    Schritt "Fernlöschen (Rückgabe ohne Zuordnung)"
    Befehl "Zuruecksetzen" "Emulator-Test"
    Start-Sleep -Seconds 20 # der lange Abruf holt den Befehl in Sekunden
    $zeile = Server "GET" "/api/geraete" | Where-Object { $_.geraetId -eq $script:geraetId }
    if ($zeile.eingerichtet) { throw "Server meldet das Gerät nach dem Zurücksetzen noch als eingerichtet." }
    Write-Host "Gerät zurückgesetzt und auf dem Server abgemeldet." -ForegroundColor Green
}
finally {
    Schritt "Emulator beenden"
    & $adb emu kill 2>$null | Out-Null
    if (-not $prozess.HasExited) { Stop-Process -Id $prozess.Id -Force -ErrorAction SilentlyContinue }
}
