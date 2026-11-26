# SchulPerfekt-Geräte-App (Android)

Eigene Geräteverwaltung ohne Fremd-MDM und ohne Google-Dienste (FA-1501, FA-1521, architektur.md „Geräteverwaltung Android“).
Die App ist **Device Owner** auf Schul- und Leihgeräten bzw. Verwalter des **Arbeitsprofils** auf Privatgeräten. Sie holt
ihre Richtlinie vom SchulPerfekt-Server, setzt sie mit dem `DevicePolicyManager` um und meldet den Ist-Stand zurück.

## Aufbau

| Datei | Inhalt |
| --- | --- |
| `Richtlinie.kt` | Datenformat des Servers (`/geraet/einrichten`, `/geraet/richtlinie`, `/geraet/bericht`), JSON |
| `Massnahmen.kt` | reine Planung Soll → Schritte (ohne Android, Unit-Tests in `src/test`) |
| `Verbindung.kt` | Geräteschlüssel im Android-Keystore (EC P-256), Besitznachweis, HTTP-Verbindung |
| `Umsetzer.kt` | Umsetzung mit `DevicePolicyManager` (Lock-Task, Kamera, Nutzerbeschränkungen, Löschen) und ein Abgleich |
| `Verwaltungsempfaenger.kt` | Device-Admin-Empfänger, QR-Einrichtung (Android 10+), Neustart |
| `Oberflaeche.kt` | Abgleichsdienst (Abruf alle 60 s), Startbildschirm, Sperr-/Prüfungsbildschirm |
| `src/androidTest` | Ende-zu-Ende-Test gegen den Server (vom Emulator-Skript gesteuert) |
| `werkzeuge/emulator-test.ps1` | kompletter Emulator-Durchlauf (FA-1525) |

## Ablauf

1. **Einrichtungscode:** In SchulPerfekt unter *Betrieb → Geräte* Bezeichnung und Eigentumsmodell wählen und den Code erzeugen
   (24 Stunden gültig, einmalig). Die Seite zeigt den QR-Code im Android-Enterprise-Format.
2. **Einrichtung:** Tablet auf Werkseinstellung, im Begrüßungsbildschirm sechsmal tippen, QR-Code scannen. Android lädt die App
   von `<Server>/geraete/schulperfekt-geraete.apk` (Pfad in `Geraete:ApkDatei` der Serverkonfiguration; Prüfsumme des
   Signaturzertifikats in `Geraete:SignaturPruefsumme`) und macht sie zum Device Owner.
3. **Anmeldung beim Server:** Die App erzeugt im Keystore ein Schlüsselpaar, signiert `SchulPerfekt-Geraeteeinrichtung:<code>`
   und erhält ein Gerätezertifikat der Schul-CA sowie ein Geräte-Token (verschlüsselt im Keystore abgelegt).
4. **Betrieb:** Richtlinie im langen Abruf holen (der Server antwortet sofort, wenn ein Befehl vorliegt, sonst nach 25 s), umsetzen, Ist-Stand melden. Fernsperre und Prüfungsmodus laufen im
   Lock-Task-Modus; Fernlöschen quittiert zuerst und löscht dann (bei Privatgeräten nur das Arbeitsprofil). Danach ist das Token
   ungültig, das Gerät muss neu eingerichtet werden.

Debug-Builds lassen `adb` und `adb install` zu (sonst verbietet die Richtlinie auf Schulgeräten Installationen und USB-Debugging).

## Einrichtung des Rechners (Windows, ohne Adminrechte)

So auf dem Entwicklungsrechner eingerichtet und getestet (22.11.2026); Android Studio ist nicht nötig.

1. **JDK 21** (Eclipse Temurin, ZIP von adoptium.net) nach `%LOCALAPPDATA%\Programs\Java` entpacken.
2. **Android-SDK-Kommandozeilenwerkzeuge** (`commandlinetools-win-…_latest.zip` von developer.android.com) so entpacken, dass
   `%LOCALAPPDATA%\Android\Sdk\cmdline-tools\latest\bin` entsteht.
3. Benutzervariablen setzen (neue PowerShell öffnen, damit sie wirken):

   ```powershell
   [Environment]::SetEnvironmentVariable("ANDROID_HOME", "$env:LOCALAPPDATA\Android\Sdk", "User")
   [Environment]::SetEnvironmentVariable("JAVA_HOME", "$env:LOCALAPPDATA\Programs\Java\jdk-21…", "User")
   ```

4. **Pakete installieren.** Ab cmdline-tools 23 heißt das Werkzeug `android sdk` und Paketnamen werden mit `/` geschrieben;
   das alte `sdkmanager.bat` zerlegt Namen mit `;` und findet dann nichts. Die Installation setzt die Zustimmung zum
   Android SDK License Agreement voraus.

   ```powershell
   & "$env:ANDROID_HOME\cmdline-tools\latest\bin\android.exe" sdk install --sdk=$env:ANDROID_HOME platform-tools emulator platforms/android-36 build-tools/36.0.0 system-images/android-35/default/x86_64
   ```

5. **Hardware-Beschleunigung prüfen:** `& "$env:ANDROID_HOME\emulator\emulator.exe" -accel-check` muss „WHPX … is installed and usable“
   melden. Sonst in einer Admin-PowerShell `Enable-WindowsOptionalFeature -Online -FeatureName HypervisorPlatform -All` und neu
   starten (läuft neben Docker/WSL).

## Bauen

```powershell
cd android\geraete-app
.\gradlew.bat test assembleDebug assembleDebugAndroidTest
```

Der Gradle-Wrapper (8.14.3) liegt im Repo. Beim ersten Build lädt Gradle die Plugins und ggf. Build-Tools 35 nach.
Die Unit-Tests (`src/test`, 8 Fälle) prüfen die Planung Soll → Schritte ohne Android.

## Emulator-Test (FA-1525)

SchulPerfekt-Server im Entwicklungsmodus starten (`dotnet run --project src/SchulPerfekt.Web`, Port 5300, Testanmeldung an), dann:

```powershell
.\werkzeuge\emulator-test.ps1
```

Das Skript (läuft in Windows PowerShell 5.1 und PowerShell 7):

1. legt das AVD `schulperfekt-test` an (Android 15, AOSP ohne Google-Dienste) und startet es frisch ohne Fenster (`-MitFenster` zeigt es),
2. wartet, bis das Emulator-Netz den Rechner unter `10.0.2.2` erreicht,
3. baut und installiert App und Testpaket und setzt `dpm set-device-owner de.schulperfekt.geraete/.Verwaltungsempfaenger`,
4. meldet sich mit dem Testkonto der Systemverwaltung an und holt über `/api/geraete/einrichtungscode` einen Code,
5. richtet die App damit ein (Schlüssel im Keystore, Gerätezertifikat, Token) und gleicht die Richtlinie ab,
6. prüft Fernsperre (Lock-Task-Modus aktiv) und Entsperren,
7. startet den Abgleichsdienst und prüft die Bildschirmübertragung (FA-1526) als Lehrkraft der 2b: Schülerbildschirm an die Lehrkraft
   (JPEG kommt an) und Bildschirm der Lehrkraft an die Klasse (Vollbild, Lock-Task aktiv, danach wieder frei). Weil das nur in einer
   eigenen Stunde geht (FA-1528), den Server dafür zur Unterrichtszeit starten:
   `dotnet run --project src/SchulPerfekt.Web -- --Entwicklung:Zeitpunkt=2026-11-23T08:05:00+01:00`; sonst wird der Schritt übersprungen,
8. prüft Fernlöschen; nach dem Löschen muss der Server das Gerät als nicht mehr eingerichtet führen.

Ergebnis am 22.11.2026: alle Schritte bestanden. Im Emulator erreicht die App den Rechner unter `http://10.0.2.2:5300/`
(Klartext nur dafür erlaubt).

Von Hand: App installieren, Device Owner setzen, App öffnen, Server und Code eingeben, „Einrichten“.

## Offen

- Bildschirmübertragung über WebRTC statt Einzelbilder; Mitteilungen während der Übertragung ausblenden
- Unterrichtsprofile aus dem Stundenplan (FA-1509, FA-1510) und Prüfungsmodus aus dem Klausurplan (FA-1511)
- App-Verteilung aus dem eigenen App-Bestand, Prüfsumme der Release-Signatur in der Serverkonfiguration
