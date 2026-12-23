# SchulPerfekt – Architektur

Stand: 22.11.2026 · Entwurf 2 (Umsetzungsstand ergänzt: Trockenlauf, PWA, Geräte) · Ansprechpartner: Klaus

Dieses Dokument setzt die [Anforderungen](anforderungen/README.md) und die [Fachkonzepte](fachkonzepte/README.md) technisch um. Grundlage
sind die Entscheidungen von Klaus vom 22.11.2026: VhsPerfekt-Stack übernehmen, PostgreSQL wenn es ohne Aufwand per Docker läuft, eigene
Geräteverwaltung für Android statt MDM-Adapter (Test mit Android-Emulator), Lizenz EUPL-1.2, Pilot vierzügige Grundschule in
NRW im fiktiven Ort Lindenbrück („Grundschule am Lindenhof“).

## Kurzfassung

SchulPerfekt ist ein **modularer Monolith** auf .NET wie VhsPerfekt: eine Server-Anwendung (ASP.NET Core, Blazor), eine
PostgreSQL-Datenbank im offiziellen Docker-Image, Hintergrunddienste im selben Prozess. Dazu kommen zwei Clients mit eigenem Lauf auf
dem Gerät: die **PWA** für Lehrkräfte, Eltern und Schüler/innen (offline-fähig) und die **SchulPerfekt-Geräte-App** für Android, die
als Device Owner die Geräteverwaltung übernimmt. Alles läuft mit `docker compose up` auf einem Server des Trägers.

```mermaid
flowchart LR
    subgraph Clients
        V["Verwaltung<br/>Blazor Server (Browser)"]
        P["PWA Lehrkräfte, Eltern, Schüler/innen<br/>Blazor WebAssembly, offline"]
        M["Monitore, Raumschilder<br/>SSR ohne Anmeldung"]
        G["Geräte-App Android<br/>Device Owner (Kotlin)"]
    end
    subgraph Server["SchulPerfekt-Server (ein Container)"]
        W["Web: Blazor, REST-API, SignalR"]
        A["Anwendung: Dienste je Modul,<br/>Rechteprüfung, Prüfergebnisse"]
        D["Fachmodell: bitemporal,<br/>Ereignisse, Planstände"]
        H["Hintergrund: Ereignis-Ausgang,<br/>Zeitplaner, Löser"]
        O["Postausgang<br/>Echtbetrieb / Trockenlauf / Übung"]
    end
    DB[("PostgreSQL<br/>Docker-Image")]
    X["Adapter: KI, Übersetzung, Mail/Push/SMS,<br/>Landesprogramm (SchILD-NRW), Identität"]
    V & M --> W
    P -->|REST + SignalR| W
    G -->|eigene TLS-Verbindung,<br/>Gerätezertifikat| W
    W --> A --> D
    A --> H
    A --> O --> X
    D --> DB
```

## Sicherheit und Betrieb im Überblick (für Technik)

> Ist-Stand im Code, nicht Zielbild. Wer nur die Fachlichkeit lesen will, überspringt diesen Abschnitt.

| Ebene | Stand in einem Satz |
|---|---|
| Netz | Eigener Server je Träger; ufw mit 80/443, SSH wahlweise nur aus einem Netz; Anwendung und PostgreSQL nur lokal bzw. im Docker-Netz. |
| Webserver (nginx) | TLS 1.2/1.3, HSTS, nosniff, Referrer-Policy, optional mTLS für Geräte; **kein `server_tokens off`, keine CSP, kein `limit_req`**. |
| Anwendung | Rechte im Dienst, Row-Level Security in PostgreSQL als zweite Linie, Antiforgery, EF Core; **keine CSP und kein Rate-Limit in der Anwendung**. |
| Anmeldung | **ASP.NET Core Identity** (seit 28.11.2026, Baustein Zugang wie VhsPerfekt und FraktionPerfekt): Passwort + TOTP (Pflicht für Rollen mit Freigaben, R6), Passkeys, SAML (Sustainsys) und OIDC per Konfiguration; Zugangscode aus dem Brief setzt das erste Passwort. |
| Daten | **AES-256-GCM-Feldverschlüsselung** für Gesundheit/Notfall, Verbandbuch, Förder- und Beratungstexte sowie (bis 11/2026) TOTP-Geheimnisse – seitdem schützt ASP.NET Core Identity die Authenticator-Schlüssel mit Data Protection; Schlüssel außerhalb der Datenbank. Krankmeldungen sind **nicht** verschlüsselt. |
| Betrieb | Docker Compose (App + PostgreSQL 17), nächtliches `pg_dump` mit Rücksicherungsprobe, hash-verkettetes Protokoll; Logs nur lokal. |

Ausführlich: [sicherheit-und-betrieb.md](../sicherheit-und-betrieb.md).

## Technik-Stack

| Bereich | Wahl | Begründung |
| --- | --- | --- |
| Laufzeit, Sprache | .NET 11, C# | wie VhsPerfekt; deutsche Fachbegriffe im Code (NFA-16) |
| Verwaltungsoberfläche | ASP.NET Core Blazor (SSR + InteractiveServer), Radzen | wie VhsPerfekt; große Bildschirme, Echtzeit über die Server-Verbindung |
| Portale und Lehrkräfte-App | **Blazor WebAssembly als PWA** (installierbar, Service Worker, IndexedDB), Radzen | Offline-Klassenbuch (FA-503) und Notfallmappe brauchen Logik auf dem Gerät; Fachregeln (Validierung, Bewertung von Fehlzeiten) als gemeinsame C#-Bibliothek im Server und im Client |
| Echtzeit | SignalR | Vertretungsplan, Lagebild, Monitore (Querschnitt „Offline und Robustheit“) |
| Datenbank | **PostgreSQL 17**, offizielles Image `postgres:17` | siehe [Datenbank](#datenbank) |
| Datenzugriff | EF Core mit Npgsql | wie VhsPerfekt; Bereichstypen und Ausschlussbedingungen von PostgreSQL für die Bitemporalität |
| Hintergrund | Quartz.NET, Ereignis-Ausgang in derselben Datenbank | Nachtläufe (FA-2003), Fristen, Ereignisverarbeitung (FK-00 R8) |
| Optimierer | Google OR-Tools (CP-SAT, Apache-2.0, NuGet `Google.OrTools`) plus eigene Heuristik | Vertretung exakt in Phase 1, Stundenplan ab Phase 3 (FK-05); Lizenz mit EUPL-1.2 vereinbar ⚑ prüfen |
| PDF | PDFsharp/MigraDoc, QRCoder | wie VhsPerfekt (Briefe mit QR-Code „Translate this letter“) |
| Excel/CSV | ClosedXML | Importe (Schulanmeldungen, Landesprogramm) |
| Logging | Serilog, Personen nur pseudonym | wie VhsPerfekt |
| Geräte-App | Kotlin, Android Device Policy Controller (Android Enterprise), minSdk Android 10 ⚑ prüfen | DevicePolicyManager-Schnittstellen sind nativ; kleinste, robusteste App |
| Tests | xUnit v3, Shouldly, Bogus, Verify; Playwright (Browser); Android-Emulator mit Instrumentierungstests | NFA-15, FA-1525, Tourprüfung (FK-11 R10) |
| Lizenz | EUPL-1.2 (Datei `LICENSE`) | Entscheidung 22.11.2026 |

Nicht verwendet (wie VhsPerfekt): QuestPDF, MediatR, AutoMapper, FluentAssertions. Neue Pakete nur nach Rückfrage.

## Struktur

```
src/SchulPerfekt.Domain          Fachmodell: bitemporale Versionen, Ereignisse, Planstände, Prüfergebnis; keine Abhängigkeiten außer reinen Regelbausteinen aus coreperfect
src/SchulPerfekt.Fachregeln      reine Regeln, die Server und PWA teilen (Fehlzeitbewertung, Bestätigungsstand, Validierung)
src/SchulPerfekt.Application     Dienste je Modul, Ports (I…Speicher, IPostausgang, IKiAnbieter …), Rechteprüfung, Protokoll
src/SchulPerfekt.Planung         Planungsschicht: Bausteinkatalog, Prüfer, Löser (OR-Tools), Begründungen (FK-05)
src/SchulPerfekt.Infrastructure  EF Core/Npgsql, Ereignis-Ausgang, Quartz-Jobs, PDF, Landesprofile, Startdaten
src/SchulPerfekt.Adapters.Mocks  Mocks für KI, Übersetzung, Mail/Push/SMS, Landesprogramm, Identität, Geokodierung
src/SchulPerfekt.Web             Server: Verwaltung (Blazor), REST-API, SignalR-Hubs, Geräte-Endpunkt, Monitore
src/SchulPerfekt.Portal          PWA (Blazor WebAssembly) für Lehrkräfte, Eltern, Schüler/innen
android/geraete-app             Geräte-App (Kotlin, Gradle), Instrumentierungstests
landesprofile/bw, landesprofile/nrw   Schlüsseltabellen, Stundentafeln, Regeln, Bundesland (versioniert, als Daten; ohne Ferien und Feiertage)
tests/…                         je Projekt; tests/Touren (Tourprüfung), tests/Geraete (Ende-zu-Ende mit Emulator)
deploy/                         docker-compose.yml, Server-Runbook
```

Abhängigkeitsrichtung wie VhsPerfekt: Web → Application → Domain; Infrastructure und Adapter implementieren Ports der Application.
Architekturtests sichern die Richtung, die Postausgangsregel (FK-00 R10) und die Datenregeln (siehe unten).

## Datenbank

**Entscheidung PostgreSQL.** Klaus' Bedingung war: nur, wenn es sich jetzt leicht, z. B. als Docker-Image, und ohne großen
Konfigurationsaufwand nutzen lässt, sonst SQLite. Das ist erfüllt:

- Entwicklung: `docker compose up -d db` startet `postgres:17` mit Volume; einzige Einstellung ist das Passwort als Umgebungsvariable. Die Anwendung legt Datenbank und Schema beim Start selbst an.
- Tests: eine Wegwerf-Datenbank je Testlauf im selben Container (eigener Datenbankname je Lauf), kein weiteres Werkzeug nötig.
- Betrieb: derselbe Container neben der Anwendung im `docker-compose.yml`; Sicherung mit `pg_dump` als Nachtlauf (NFA-12).

Voraussetzung ist Docker (Docker Desktop unter Windows, Docker Engine auf dem Server). Ist Docker auf einem Rechner nicht verfügbar,
ist der Rückfallweg eine lokale PostgreSQL-Installation, nicht SQLite: Die Bitemporalität nutzt PostgreSQL-Funktionen (siehe unten),
die SQLite nicht hat.

**Was PostgreSQL fachlich bringt:**

| Fachregel | Umsetzung in PostgreSQL |
| --- | --- |
| Gültigkeiten je Gegenstand überlappen nicht (bitemporal, FK-00) | Bereichstyp `daterange`/`tstzrange` und Ausschlussbedingung (`EXCLUDE USING gist`, Erweiterung `btree_gist`) auf die nicht ersetzten Versionen |
| Sortierung von Namen nach DIN 5007-2 | ICU-Collation `de-DE-u-co-phonebk` |
| Mehrschulbetrieb und Mandantentrennung (F1) | Spalte Schule in allen schulbezogenen Tabellen, Filter und Rechteprüfung im Dienst, zusätzlich Row-Level Security als zweite Linie (seit 23.11.2026): Richtlinie `schule_trennen` auf jeder Tabelle mit `SchuleId`, Rolle `schulperfekt_anwendung`, Schule je Verbindung über `schulperfekt.schule` (`Mandantenbindung`). Ohne Schule (Systemläufe, Anmeldung, Startdaten) keine Einschränkung; Personen-Stammdaten haben keine Schule |
| Feldverschlüsselung besonderer Kategorien (NFA-07) | Verschlüsselung in der Anwendung (Schlüssel außerhalb der Datenbank), Spalten als `bytea` |
| Protokoll unveränderlich (NFA-14) | nur Einfügen erlaubt (Rechte des Datenbankbenutzers), Prüfsummenkette |
| Gleichzeitigkeit morgens (NFA-04) | MVCC, keine Dateisperre wie bei SQLite |

**Schema-Regeln (Vorgabe Klaus, CLAUDE.md):** von Anfang an normalisiert; keine Kopien, keine JSON-Spalten für Listen, abgeleitete Werte
zur Laufzeit (FK-00 R3); Ids als UUIDv7 (Kurzkennungen nie als Präfix der Id, sondern über `Pseudonym.Kurz`, NFA-20); Zeitpunkte als `timestamptz` (UTC), Tage als `date`. In der Entwicklungsphase mit Testdaten
wird das Schema aus dem Modell erzeugt und gegen eine Schemaversion geprüft (Vorgehen wie VhsPerfekt); bei Änderungen werden keine
Altlasten mitgeschleppt, und vor Migrationscode für Alt-Datenbanken wird gefragt. Ab dem ersten Produktivbetrieb EF-Migrationen (NFA-17).
Die Tabellen stehen in [datenmodell.md](datenmodell.md) (aus dem Code erzeugt), die Reihenfolge der Arbeit in [fahrplan.md](fahrplan.md).

## Querschnittliche Bausteine

| Baustein (Fachkonzept) | Umsetzung |
| --- | --- |
| Bitemporale Versionen (FK-00) | generische Basis `BitemporaleVersion<T>` mit Gültigkeitsbereich und Verweisen auf erfassenden/ersetzenden Vorgang; Abfrage-Helfer `AlsStichtag(gueltigAm, bekanntAm)` |
| Vorgang und Protokoll (FK-00) | Tabelle Vorgänge (Art, Zeit, Handelnde, Kanal, Grund, Kontext, Umkehrbarkeit); Protokoll nur anhängend mit Prüfsummenkette |
| Ereignisse (FK-00 R8) | Ereignis-Ausgang in derselben Transaktion; Hintergrunddienst verteilt an Empfänger im Prozess; Idempotenz über Ereignis-Id |
| Postausgang und Ausführungskontext (F5) | ein Dienst `IPostausgang`; im Kontext Trockenlauf/Übung schreibt er in eine Prüfliste statt in Adapter |
| Trockenlauf (FK-03, NFA-18) | Probekopie als **eigene, temporäre Datenbank** im selben PostgreSQL, befüllt mit den Daten der einen Schule; Fachlogik läuft unverändert mit Kontext Trockenlauf; ⚑ Prototyp misst NFA-18 (unter 5 Minuten für 2.000 Schüler/innen) |
| Übungsumgebung (FK-11) | eigene Schule „Übungsschule“ in der Echtdatenbank mit Kontext Übung, nächtlich zurückgesetzt |
| Prüfergebnis und Folgeschritte (FK-00 R12, R13) | Typen `Freigabe` und `NaechsteSchritte` wie VhsPerfekt; Oberflächenbausteine `BegruendeterButton`, `NaechsteSchritte` |
| Anlegen und Rückfragen (FA-3229, FA-3230) | Baustein `Anlegen` („+ ‹Objekt› hinzufügen“, modaler Dialog, Felder bleiben Teil der Seite, OK nur bei Erfolg geschlossen), `Hinzufuegen`, `Dialogknoepfe`; `Rueckfragen.BestaetigenAsync/LoeschenAsync` (Radzen-Dialog) vor allem Unumkehrbaren |
| Fehlertolerante Suche (FA-3227) | `Fachregeln.Unscharf` (Normalisierung von Umlauten, ß, Akzenten; Präfix; Damerau-Levenshtein ≤ 1 bzw. 2); `Personenverzeichnis.SuchenAsync` bewertet die Namen der Schule im Arbeitsspeicher; Baustein `Personenauswahl` und Dialog `PersonZuordnenDialog` |
| Schnellauswahl und Hilferuf (FK-16) | Baustein `Schnellauswahl` (<kbd>F8</kbd> über `verhalten.js`, Ziffern im Dialog), `Notfallbestaetigung` (rotes Vollbild), `Hilferufleiste` (Abfrage alle 5 s); Dienste `Schnellmeldung` (Krankmeldung Kind oder Beschäftigte) und `HilferufDienst` (Tabelle `Hilferuf`, Push über den Postausgang, Empfänger über vergebene Rollen inkl. „Ersthelfer“) |
| Alles-Suche (FA-3231) | Dienst `Allessuche` mit `Rechtepruefer.LeserechtAsync` (Rollen einmal laden, je Treffer dieselben Schritte wie die Einzelprüfung; nur Kategorien ohne Protokollpflicht); Baustein `AllesSuchfeld` in der Kopfzeile mit der Gruppe „Befehle“ aus `BefehlsSuche` (coreperfect, Submodul `extern/coreperfect`, Registrierung `SchulPerfektBefehle`, FA-3237); <kbd>Strg</kbd>+<kbd>K</kbd>, <kbd>/</kbd>, <kbd>Alt</kbd>+Ziffer und <kbd>?</kbd> über `coreperfect.js` |
| Rechte (FK-01) | Rechteprüfung im Dienst; abgeleitete Rollen werden berechnet, ein Zwischenspeicher je Anfrage bzw. aus Ereignissen neu aufgebaut |
| Planungsschicht (FK-05) | Bausteine als C#-Typen mit Prüflogik; CP-SAT-Modell wird aus aktiven Regeln erzeugt; unabhängiger Prüfer prüft jedes Ergebnis |
| KI (FK-10) | Port `IKiAnbieter` mit Funktionen und JSON-Schema; Pseudonymisierer davor; Mock und Cloud-Adapter (z. B. Claude), lokal später |
| Landesprofile | Daten im Repository (`landesprofile/bw`, `landesprofile/nrw`), beim Start versioniert eingelesen; Pilot NRW |
| Ferien und Feiertage (FA-328) | Baustein `CorePerfect.Kalender` (coreperfect, Submodul `extern/coreperfect`): `Ferienkalender.Lesen` liest die hochgeladene .ics-Datei, `Feiertage.Fuer` berechnet je Bundesland; kein Netzabruf. Reine Regeln in `Schulkalender`, Import in `StundenplanDienst`; auch die Demoschule wird so vorbelegt |
| Offline (FA-503) | PWA hält Tagesplan, Lerngruppen und Erklärungen des Tages in IndexedDB; Erfassungen als Ereignisse mit Gerätezeit, Abgleich nach FK-07 R4 |

## Geräteverwaltung Android

**Entscheidung:** kein Fremd-MDM, kein Adapter; SchulPerfekt bringt eine eigene Lösung mit. Im Endausbau sind Android, iOS/iPadOS und Windows gleichrangig; umgesetzt wird zuerst Android (FA-1501, FA-1521).

| Teil | Umsetzung |
| --- | --- |
| Geräte-App | Kotlin-App als **Device Owner** (vollständig verwaltete Schulgeräte) bzw. als Verwalter eines **Arbeitsprofils** (BYOD); nutzt `DevicePolicyManager` für Sperren, Kiosk/Lock-Task (Fokus-App, Prüfungsmodus), App-Ausblenden und -Sperren, Nutzerbeschränkungen, Fernsperre und Löschen |
| Einrichtung | Werkseinstellung → QR-Code-Einrichtung von Android Enterprise mit Download-Adresse und Prüfsumme der Geräte-App und einem einmaligen Einrichtungscode aus SchulPerfekt; die App erzeugt ein Schlüsselpaar und erhält ein Gerätezertifikat |
| Verbindung | eigene TLS-Verbindung mit Gerätezertifikat zum SchulPerfekt-Server: dauerhafte Verbindung (WebSocket) solange möglich, sonst Abruf in Abständen; **kein Google-Dienst nötig** (kein Firebase, keine Android Management API). Umgesetzt ist zunächst der Abruf (60 s) mit Geräte-Token; siehe „Umsetzungsstand“ |
| Richtlinien | der Server berechnet je Gerät die gültige Richtlinie aus Eigentumsmodell, Person, Klasse, Stunde (Unterrichtsprofil) und Prüfung; die App setzt sie um und meldet den Ist-Stand zurück (Abweichungen erscheinen im Geräte-Dashboard) |
| Apps | Verteilung als APK aus einem SchulPerfekt-eigenen App-Bestand (signiert, mit Prüfsumme); Apps aus Google Play nur, wenn das Gerät einen Play-Zugang hat ⚑ prüfen (verwaltetes Google Play setzt eine Registrierung als EMM bei Google voraus und ist deshalb zunächst nicht vorgesehen) |
| iOS und Windows | im Endausbau gleichrangig mit Android (Klaus, 22.11.2026, FA-1521): iOS/iPadOS über einen eigenen Server für das Apple-MDM-Protokoll (Registrierung über Apple School Manager, Push über den Apple-Benachrichtigungsdienst ⚑ prüfen), Windows über das Windows-MDM-Protokoll (OMA-DM/CSP, Autopilot); beide in derselben Plattformschicht, dieselbe Richtlinienberechnung, dieselbe Oberfläche (Phase 4) |

**Test mit dem Android-Emulator (FA-1525):** Die Testpipeline startet ein frisches Emulator-Abbild (AOSP, x86_64, ohne Google-Dienste)
ohne Fenster, installiert die Geräte-App, macht sie mit `adb shell dpm set-device-owner` zum Device Owner und spielt Ende-zu-Ende-Fälle
gegen den SchulPerfekt-Server im Docker-Container durch: Einrichtung, Unterrichtsprofil an und aus, Prüfungsmodus, Fernsperre,
Rückgabe mit Zurücksetzen. Der Emulator braucht Hardware-Beschleunigung (KVM unter Linux, unter Windows Hyper-V bzw. WHPX).
Stichproben auf einem echten Tablet ergänzen das vor jeder Pilot-Auslieferung.

## Signatur und Zertifikate

Vorgabe Klaus (22.11.2026): Alles, was nach außen geht, ist kryptografisch signiert; die Anwendung bietet die Oberfläche zur Erzeugung
der Zertifikate; signiert wird mit Nutzerzertifikaten im Browser; ein privater Schlüssel verlässt den Rechner des Nutzers nicht
(FA-2107 bis FA-2114, NFA-19, [FK-09](fachkonzepte/09-aufgaben-und-dokumente.md#signatur)).

| Teil | Umsetzung |
| --- | --- |
| Zertifizierungsstelle | schuleigene CA je Schule (bzw. je Träger mit Unter-CA je Schule): Stammschlüssel offline gesichert, Ausstellerschlüssel auf dem Server verschlüsselt, Ausstellung mit .NET-Bordmitteln (`CertificateRequest`, X.509) |
| Nutzerschlüssel | WebCrypto im Browser: `generateKey` (ECDSA P-256) mit `extractable: false`, Ablage des `CryptoKey` in IndexedDB des Browserprofils; der Browser schickt den öffentlichen Schlüssel (SPKI) mit einem Besitznachweis (Signatur über eine Server-Herausforderung) statt eines PKCS#10-Antrags – gleiche Sicherheit, ohne ASN.1-Kodierung im Browser (Umsetzung 22.11.2026) |
| Signieren | Server erzeugt das eingefrorene Dokument und schickt dessen Prüfwert (SHA-256); der Browser signiert ihn mit dem nicht exportierbaren Schlüssel (ECDSA, IEEE P1363); der Server prüft die Signatur gegen das Zertifikat und speichert sie zum Dokument (FK-09 R5). Umsetzungsstand: Signatur als eigener Datensatz mit Prüfseite und QR-Code; die Einbettung als PAdES in das PDF folgt ⚑ |
| Stapel | Serienbriefe: ein Bestätigungsklick signiert die Liste der Prüfwerte nacheinander im Browser |
| Schulsiegel | Server-Schlüssel der Schule für automatische Ausgänge (FA-2111); verlässt den Server nicht |
| Prüfung | QR-Code mit Prüfadresse; öffentliche Prüfseite ohne Anmeldung; Sperrliste und OCSP-ähnliche Statusabfrage; Zeitstempel durch den Server (PAdES-B-T ⚑ prüfen) |
| Postausgang | lehnt unsignierte Ausgänge ab (Architekturtest); im Trockenlauf und in der Übung wird mit einem Übungszertifikat signiert, das deutlich als solches gekennzeichnet ist |

Bewusste Grenze: Browser geben JavaScript keinen Zugriff auf Schlüssel im Zertifikatsspeicher des Betriebssystems oder auf Smartcards;
deshalb erzeugt SchulPerfekt die Schlüssel selbst im Browser. Für Smartcards oder Träger-PKI wäre ein kleines Hilfsprogramm auf dem
Rechner nötig (FA-2114, Kann). Geht ein Gerät verloren oder wird das Browserprofil gelöscht, ist der Schlüssel weg: Das Zertifikat wird
gesperrt und ein neues erzeugt; bereits signierte Dokumente bleiben gültig.

## Betrieb

- Auslieferung mit dem gemeinsamen Deploy-Kit (`deploy/server`, seit 28.11.2026): nativ (vorhandene ASP.NET-Core-Runtime 11), self-contained oder als Container, PostgreSQL 17 als eigener Container `schulperfekt-db`; Konfiguration nur über Umgebungsvariablen in `/opt/schulperfekt/.env` (NFA-02); Geheimnisse nie im Repository. Runbook mit Schritt-Skripten (Sicherung vorher, Prüfung danach, Rückweg) in `deploy/server/README-server.md`; `deploy.ps1` baut das Abbild, lädt es hoch und spielt es mit Gesundheitsprüfung und automatischem Rückweg ein.
- Reverse Proxy (nginx) mit Zertifikat des Trägers vor der Anwendung; Geräte-Endpunkte mit Gerätezertifikat (mTLS, `ssl_verify_client optional`). Weitergereichte Köpfe (`X-Forwarded-*`, `X-Client-Zertifikat`) gelten nur aus den Netzen in `Proxy:Netze`.
- Sicherung: nächtlich `pg_dump` mit Rücksicherungsprobe (Deploy-Kit, `schulperfekt-sicherung.timer`), Stand unter „Betriebsstand“ (NFA-12); Wiederherstellung einer einzelnen Schule über Export/Import der Schuldaten ist offen.
- Gesundheitsendpunkt `/gesund`, Testsystem-Banner, Protokoll der Nachtläufe (FA-2003).
- Pilot: ein Server für die (fiktive) Grundschule am Lindenhof in Lindenbrück; das Datenmodell bleibt mandantenfähig (bis 100 Schulen, NFA-03).

## Schulungsbetrieb (FK-14)

- **Instanzen:** je Teilnehmer/in ein eigener Server-Prozess (`dotnet SchulPerfekt.Web.dll`, Port 5301 ff.) mit eigener Datenbank `schulperfekt_iNN` im Entwicklungscontainer
  (`max_connections=400`, Pool je Instanz 15). Werkzeug `werkzeuge/instanzen.ps1` veröffentlicht das Programm nach `.instanzen/app`, verwaltet Prozesse,
  Feldschlüssel (gemeinsam, R7) und Leitstandschlüssel in `.instanzen/zustand.json` (nicht versioniert). Gemessen: 20 Instanzen ≈ 5,3 GB Arbeitsspeicher
  (≈ 270 MB je Instanz), Start von 17 Instanzen 46 s, Sprung aller 20 Instanzen gleichzeitig unter 10 s.
- **Vorlagen:** `Schulung:VorlagenBauen` startet ohne Webserver und Hintergrunddienste auf `schulperfekt_vorlage_bau`, legt die Startdaten an, spielt das
  `Drehbuch` (`src/SchulPerfekt.Web/Schulung/Drehbuch.cs`, Szenen aus `Startdaten/Schulwoche.cs` plus Alltag) und kopiert bei jeder Sprungmarke mit
  `CREATE DATABASE … TEMPLATE …` (`Schulungsdatenbanken`). 13 Vorlagen à 35–45 MB in gut 3 Minuten. Kennzeichnung über `COMMENT ON DATABASE`
  (`SchulPerfekt-Vorlage …`, `SchulPerfekt-Schulungsinstanz …`); die Instanz merkt sich dort ihre letzte Marke.
- **Spielzeit:** `Spielzeit : TimeProvider` (Application/Kern) ersetzt im Schulungsbetrieb und bei `Entwicklung:Zeitpunkt` die Systemuhr; nur `GetUtcNow`
  folgt der Spielzeit, `GetTimestamp` und Zeitgeber bleiben echt (SignalR, Wartezeiten). Realzeit-Ausnahmen nutzen `Realzeit.Jetzt` (Jitsi, LTI, VAPID),
  die Anmeldung `TimeProvider.System`, Podium ohnehin die echte Uhr. Die Oberfläche liest „heute“ über `Spieluhr`, die App gleicht über `/api/uhr` ab.
- **Zeitplaner:** im Spielzeitmodus ersetzt `Spielzeitplaner` den Quartz-Dienst und prüft jede Sekunde die Cron-Ausdrücke aus `Planlauf.Plan` gegen die
  Spielzeit; `Drehbuchtakt` startet Szenen und Alltag. Beide setzen nach einem Sprung (neuer Weltstand) neu auf.
- **Sprung:** Wartung (503 mit Neuladen), Podium-Räume verwerfen, Datenbank mit `DROP DATABASE … WITH (FORCE)` löschen und aus der Vorlage kopieren,
  Uhr auf die Marke (angehalten), Weltstand + 1; die Spielzeitleiste lädt offene Seiten neu. Schnittstelle der Kursleitung unter `/schulung/*`
  (Stand ohne Anmeldung, Steuerung nur mit Kopf `X-Schulung-Schluessel`).

## Sicherheit

OWASP ASVS Stufe 2 (NFA-07); Anmeldung per OIDC und lokal mit zweitem Faktor (TOTP) für Beschäftigte; CSP ohne Inline-Skripte
(Verhalten in einer Skriptdatei über data-Attribute, wie VhsPerfekt); Rechte immer im Dienst; Feldverschlüsselung der Kategorie „besonders“;
Geräte nur mit Gerätezertifikat; Protokoll aller Zugriffe auf sensible Daten (FK-00 R6).


> **Ist-Stand 28.11.2026:** Umgesetzt sind die Anmeldung mit ASP.NET Core Identity (Passwort + TOTP, Passkeys, SAML/OIDC per Konfiguration), Rechte im Dienst, Row-Level Security und die Feldverschlüsselung.
> OIDC, CSP und Rate-Limits fehlen noch; Details in [sicherheit-und-betrieb.md](../sicherheit-und-betrieb.md).

## Tests

| Ebene | Inhalt |
| --- | --- |
| Fachregeln, Domäne | Grenzfälle aus den Fachkonzepten (Abschnitte „Grenzfälle und Beispiele“) als Testfälle |
| Anwendung | Rechte je Rolle (Erlaubt und Verboten), Prüfergebnisse mit Grundcode, Ereignisse |
| Infrastruktur | gegen echte PostgreSQL-Wegwerfdatenbank: Ausschlussbedingungen, Collation, Stichtagsabfragen |
| Planung | Prüfer gegen Löser; reproduzierbare Läufe mit Startwert; Zeitgrenze Vertretung unter 60 s (NFA-05) |
| Oberfläche | Playwright gegen eigene Testinstanz; Touren automatisch durchgespielt (FK-11 R10); mobile Seiten bei 390 px |
| Geräte | Android-Emulator Ende-zu-Ende (siehe oben) |
| Architektur | Schichten, Postausgang, Zeitlichkeit je Tabelle, keine Personendaten im Log |

## Umsetzungsstand (22.11.2026)

| Thema | Umsetzung |
| --- | --- |
| Ports | Lokale Entwicklung: PostgreSQL auf 5440, Anwendung auf 5300 (eigene Ports neben anderen Projekten). PostgreSQL läuft mit `max_locks_per_transaction=256`, weil Schemaanlage und Row-Level Security viele Tabellen in einer Transaktion sperren |
| Datenzugriff | `Datenbank` (abstrakter EF-Kontext) in `SchulPerfekt.Application`, Modell per Konvention aus allen Klassen mit `[Zeitlichkeit]`; `PostgresDatenbank` in `SchulPerfekt.Infrastructure/Persistenz` ergänzt Ausschlussbedingungen, ICU-Collation (DIN 5007-2, deterministisch, damit Suche mit LIKE funktioniert) und Protokollkette |
| Fremdschlüssel | aus Spaltennamen abgeleitet (`KindId` → Person); bewusst polymorphe Spalten (`BezugId`, `GegenstandId` …) sind aufgezählt; ein Architekturtest prüft, dass jede andere Id-Spalte aufgelöst wird |
| Oberfläche | Blazor-Server-Seiten führen jede Aktion in einem eigenen Dienstbereich aus (`Arbeitsbereich`), mit der Anmeldung als Ausführungskontext; fachliche Ablehnungen erscheinen als erklärte Meldung |
| Anmeldung | ASP.NET Core Identity (Passwort + TOTP, Passkeys, SAML/OIDC); Klick-Anmeldung („Übungszugang“) nur im Testsystem (`Anmeldung:Testanmeldung`), im Schulungsbetrieb und in einer Lerninstanz |
| Gestaltung | Designschema (`designschema.md`); alle Gestaltungswerte als CSS-Variablen in `wwwroot/design/schulperfekt.css`, von Verwaltung und PWA eingebunden; Logo-Dateien im selben Ordner |
| Demodaten | erfundene „Grundschule am Lindenhof“ (Lindenbrück, NRW) und „Übungsschule am Lindenhof“ (Kontext Übung), beim ersten Start angelegt |
| Trockenlauf | Schuljahreswechsel und Aufnahme rechnen im Trockenlauf mit derselben Übernahmelogik in einem eigenen Dienstbereich innerhalb einer Datenbanktransaktion (Kontext Trockenlauf), die am Ende zurückgerollt wird; Ausgänge werden nur gesammelt. Die temporäre Datenbank aus den offenen Punkten ist damit vorerst nicht nötig |
| Rücknahme | Vorgänge werden über alle bitemporalen Tabellen in einer Transaktion zurückgenommen (`IVorgangsruecknahme`) |
| Ausgänge | Postausgang nimmt nur signierte Ausgänge an; Versand durch einen Hintergrunddienst, im Trockenlauf und in der Übung nur gesammelt; Ereignisse über einen Ausgang mit idempotenter Zustellung je Empfänger |
| Mock-Anbindungen | Zustellkanäle (Mail, Push, SMS, Druck), Übersetzung, Geokodierung und KI als Mocks in `SchulPerfekt.Adapters.Mocks`; Postfach der Mock-Kanäle unter „Entwicklung“ |
| Organisation | `SchulPerfekt.Application/Organisation` (RaumDienst, GebaeudeDienst, AusleiheDienst) und `Personal/PersonalDienst` (Mehrarbeit zur Laufzeit aus dem Tagesplan); Belegung und Fristen werden zur Laufzeit berechnet, gespeichert werden Buchungen, Prüfungen, Mangelstatus und Ausgaben. Abgeleitete Rolle „Haustechnik“ aus der Beschäftigung „Hausmeister“ |
| Plattform (Phase 4) | `Dateien/DateiDienst` (Ablage, Inhalte dedupliziert in der Datenbank), `Video/VideoDienst` (Jitsi-Token), `Netz/NetzDienst` (Freischaltung je Stunde, Abfragen für Netz und Mailserver mit Schlüssel), `Traeger/TraegerDienst` und `Aufsicht/AufsichtDienst` (über Schulgrenzen mit `Schulbezug`: je Schule deren Mandantenbindung und Rechteprüfung) |
| Stundenplaner | `SchulPerfekt.Planung/Stundenplanung.cs` (`Stundenplanloeser`, `Stundenplanpruefer`, Kennzahlen) und `SchulPerfekt.Application/Stundenplan/Stundenplaner.cs` (Modell aus Unterrichtsverteilung, Lauf, Entwurf); Varianten sind Planstände mit Herkunft „Planer“, Freigabe über `StundenplanDienst` |
| Unterrichtssteuerung | `SchulPerfekt.Application/Geraete/Unterricht.cs`: `Profilermittlung` (wirksames Profil je Gerät zur Laufzeit, auch beim Abruf ohne Anmeldung) und `UnterrichtDienst`; die Richtlinie der Geräte-App trägt `unterrichtsprofil`, `erlaubteApps`, `fokusApp` |
| Finanzen | `SchulPerfekt.Application/Finanzen/FinanzDienst`: Beträge je Kind versioniert, Zahlungen, Kassenbuchungen und Auslagenstatus als Ereignisse; Status, Bestand und Summen zur Laufzeit; Vier-Augen-Grenze als Konstante ⚑ |
| Termine und Mitwirkung | `SchulPerfekt.Application/Termine` (VeranstaltungDienst, SprechtagDienst), `Mitwirkung`, `Statistik`, `Lernen`; die Terminverteilung des Sprechtags ist reine Fachregel in `SchulPerfekt.Fachregeln/Sprechtag.cs`. Rolle „Gremienamt“ wird aus gültigen Amtsinhaben abgeleitet |
| Leistung und Förderung | `SchulPerfekt.Application/Leistung` (LeistungDienst, ZeugnisDienst) und `Foerderung/FoerderDienst`; Schnitt, Vorschlag und Textbausteine werden zur Laufzeit berechnet, gespeichert werden nur Bewertungen, Einschätzungen, Zeugnisabschnitte und Statuswechsel. Zeugnisregeln und Kompetenzbereiche im Landesprofil. Seiten „Noten und Kompetenzen“, „Zeugnisse“, Karte „Förderung“ in der Personenakte; in der App Zeugnisse und Förderpläne für Eltern |
| Notfall und Ganztag | `SchulPerfekt.Application/Notfall` (GesundheitDienst, NotfallDienst, UnfallDienst) und `Ganztag/GanztagDienst`; Gesundheitsangaben und Verbandbuch auf Feldebene verschlüsselt (`ISchluesseldienst`). Das Lagebild wird zur Laufzeit aus Plan, Anwesenheit und Ganztag abgeleitet, gespeichert werden nur Lage, Rückmeldungen und namentlich Fehlende. Seiten „Notfall und Lagebild“, „Verbandbuch“, „Ganztag“; Alarmeingang `POST /api/notfall/alarm` |
| Echte Zustellung | `SchulPerfekt.Infrastructure/Zustellung`: Mail über SMTP (MailKit) und Web-Push (eigene Umsetzung von RFC 8291/8292), jeweils nur wenn konfiguriert; sie ersetzen dann den Mock desselben Kanals. Die Seite „Betriebsstand“ zeigt, welcher Kanal echt ist |
| PWA | Blazor WebAssembly unter `/app` für Eltern und Lehrkräfte (Krankmeldung, Nachrichten mit Bestätigung, Entschuldigung, Beurlaubung, Einwilligungen, Stunden mit Anwesenheit); REST-API `/api/portal` mit Cookie-Anmeldung, gemeinsame DTOs in `SchulPerfekt.Fachregeln.Portal`. Anwesenheit offline in IndexedDB mit Gerätezeit, Übertragung sobald Netz da ist |
| Geräte | Gerätedienst und Seite „Geräte“: Einrichtungscode mit QR-Code (Android-Enterprise-Format), Gerätezertifikat aus der Schul-CA für den Keystore-Schlüssel der App (Besitznachweis über eine Herausforderung, DER-Signatur), Geräte-Token im Kopf `Authorization: Geraet …` für `/geraet/richtlinie` und `/geraet/bericht`. Die Richtlinie wird zur Laufzeit aus Eigentumsmodell und Befehlsfolge abgeleitet; Ist-Meldungen werden nur bei Änderung gespeichert. Verbindung über langen Abruf (Weckruf je Gerät, siehe Bildschirmübertragung); die App legt ihr Gerätezertifikat bei TLS-Verbindungen vor (mTLS), die Anwendung prüft die Zuordnung zum Token. Android-App in `android/geraete-app` mit Emulator-Skript (FA-1525) |
| Bildschirmübertragung | FA-1526 bis FA-1528: Dienst `BildschirmDienst`, Bilder nur im Arbeitsspeicher (`Bildschirmpuffer`), gespeichert werden Übertragung und beteiligte Geräte; Befehle erreichen die Geräte über einen langen Abruf (`/geraet/richtlinie?warten=25`, Weckruf je Gerät) in Sekunden statt im 60-Sekunden-Takt. In der Entwicklung lässt sich die Serveruhr mit `--Entwicklung:Zeitpunkt=…` verschieben (Vorführung und Emulator-Test zur Unterrichtszeit) |

## Offene Punkte

- ⚑ Prototyp: Trockenlauf (zurückgerollte Transaktion) gegen NFA-18 mit 2.000 Kindern messen.
- Geräte: Unterrichtsprofile aus dem Stundenplan (FA-1509/FA-1510), Vorschlag des Prüfungsmodus aus dem Klausurplan (FA-1511), mTLS auf einem Server mit TLS durchspielen. Der Emulator-Durchlauf (FA-1525) läuft seit 22.11.2026 auf dem Entwicklungsrechner durch (Einrichtung, Abgleich, Fernsperre, Entsperren, Fernlöschen).
- ⚑ prüfen: OR-Tools-Lizenz mit EUPL-1.2; Mindest-Android-Version der Pilot-Tablets; App-Verteilung ohne verwaltetes Google Play für die in der Grundschule genutzten Lern-Apps.
- Pilotschule ist fiktiv: Annahmen für Tablets (Android 13+), Stundenplanprogramm (Untis-Export), SchILD-NRW-Export und OGS stehen in den Demodaten.
