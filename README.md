<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="src/SchulPerfekt.Web/wwwroot/design/logo-hell.svg">
    <img src="src/SchulPerfekt.Web/wwwroot/design/logo.svg" alt="SchulPerfekt" height="80">
  </picture>
</p>

<h3 align="center">Nicht nur der Schulmorgen, sondern der Schulalltag – digital und in einer Hand.</h3>

<p align="center">
  Egal, was los ist: SchulPerfekt hilft, den Fokus auf das Wesentliche zu legen. <b>Auf die Kinder.</b>
</p>

<p align="center">
  <a href="LICENSE"><img alt="Lizenz EUPL-1.2" src="https://img.shields.io/badge/Lizenz-EUPL--1.2-1f5f45"></a>
  <img alt=".NET 11" src="https://img.shields.io/badge/.NET-11-512bd4?logo=dotnet&logoColor=white">
  <img alt="Blazor und Radzen" src="https://img.shields.io/badge/Blazor-Radzen-5c2d91?logo=blazor&logoColor=white">
  <img alt="PostgreSQL 17" src="https://img.shields.io/badge/PostgreSQL-17-336791?logo=postgresql&logoColor=white">
  <img alt="OR-Tools CP-SAT" src="https://img.shields.io/badge/Optimierer-OR--Tools%20CP--SAT-4285f4?logo=google&logoColor=white">
  <img alt="Android" src="https://img.shields.io/badge/Ger%C3%A4te--App-Android-3ddc84?logo=android&logoColor=white">
  <img alt="Landesprofil NRW" src="https://img.shields.io/badge/Landesprofil-NRW%20%C2%B7%20BW-f2b33d">
  <img alt="Module" src="https://img.shields.io/badge/Module-34-1f5f45">
  <img alt="Status Pilot" src="https://img.shields.io/badge/Status-Pilot-f2b33d">
  <img alt="Sprache Deutsch" src="https://img.shields.io/badge/Sprache-Deutsch-56665d">
</p>

<p align="center">
  <img src="docs/praesentation/schulwoche/bilder/m-start.jpg" alt="Startseite „Guten Morgen“ der Schulleitung (echtes Bildschirmfoto mit erfundenen Daten)" width="860">
</p>

---

## Was ist SchulPerfekt?

SchulPerfekt deckt den Funktionsumfang gängiger Schulplattformen ab und geht dort weiter, wo Schulen heute zwischen vielen Programmen hin und her
kopieren: Verwaltung, Stundenplan und Vertretung, Klassenbuch, Leistung und Zeugnisse, Förderung, Kommunikation mit Eltern und Kindern,
Sicherheit und Notfall, Gebäude, Geräte, Schulträger und Schulaufsicht.

## Sicherheit und Betrieb (für Technik)

> Für IT-Betrieb, Datenschutz und technisch Interessierte – ehrlicher Stand mit ✅/⚠️/❌. Wer nur die Funktionen sehen will,
> springt weiter zu [Grundsätze](#grundsätze).

| Ebene | Stand in einem Satz |
|---|---|
| Netz | Anwendung und PostgreSQL 17 nur lokal bzw. im Container-Netz; Gerätezertifikate (mTLS) vorbereitet. |
| Webschutz | Antiforgery, EF Core, Anmeldebremse; **CSP, Rate-Limit und `server_tokens off` fehlen noch**. |
| Anmeldung | ASP.NET Core Identity: SAML, OIDC, Passwort + TOTP, Passkeys je Instanz schaltbar; zweiter Faktor Pflicht für Rollen mit Freigaben. |
| Daten | Row-Level Security je Schule; AES-256-GCM-Feldverschlüsselung für die meisten besonders schutzbedürftigen Felder (Krankmeldungen noch nicht). |
| Betrieb | Deploy-Kit mit Prüfphase und Rückweg, nächtliches `pg_dump` mit Rücksicherungsprobe und `age`; noch keine Metriken. |

Zielbild, Anforderungen und Präsentation gelten gemeinsam für alle Anwendungen auf Basis von coreperfect
([Präsentation (PDF)](https://github.com/klaus-liebler/coreperfect/blob/main/docs/praesentation/sicherheit-datenschutz-betrieb/sicherheit-datenschutz-betrieb.pdf)).
Systemprofil und Stand je Anforderung mit Fundstellen im Code: [sicherheit-und-betrieb.md](docs/sicherheit-und-betrieb.md).

## Grundsätze

| | |
| --- | --- |
| 🔒 | **Datenschutz ist Grundregel** – jede Rolle sieht nur, was sie braucht; sensible Lesezugriffe werden protokolliert; Schulen sind in der Datenbank getrennt. |
| 🧭 | **KI schlägt nur vor** – Zulässigkeit prüft deterministischer Code, entschieden wird von Menschen. **Daten gehen nie durch ein KI-Modell.** |
| 💬 | **Gesperrte Aktionen erklären sich** – mit Grund, Quelle und dem, der es darf; nach jeder Aktion wird der nächste Schritt angeboten. |
| 🛟 | **Robust gegen fehlerhafte Daten** – Beobachtung vor Ort geht vor Datenstand; im Notfall gilt immer der sichere Weg. |
| 🔗 | **Alles verbunden, Routinen laufen von selbst** – Daten entstehen einmal; Automatik mit Protokoll, umkehrbar, wo es geht. |
| 📱 | **Eigene Geräteverwaltung** – Android, iOS/iPadOS und Windows gleichrangig im Endausbau, umgesetzt zuerst Android. |
| 🏛️ | **Landesrecht als Profil** – austauschbare Landesprofile (Pilot NRW, BW konfigurierbar), Unverifiziertes mit ⚑ markiert. |
| 🏠 | **Offen und selbst betrieben** – EUPL-1.2, Standardtechnik, im kommunalen Rechenzentrum oder beim Dienstleister. |

## Schnellstart

Voraussetzungen: .NET SDK 11 und Docker (unter Windows Docker Desktop).
Nach dem Klonen einmal `git submodule update --init` (gemeinsame Bausteine in `extern/coreperfect`, MIT: Befehlssuche und Tastenkürzel –
jede Ansicht mit fester Nummer: Alt halten, Nummer tippen, Alt loslassen, Strg+K oder / für die Alles-Suche, ? für alle Kürzel; Registrierung in
`src/SchulPerfekt.Web/SchulPerfektBefehle.cs`).

```bash
docker compose -f deploy/docker-compose.yml up -d db     # PostgreSQL 17 auf Port 5440
dotnet run --project src/SchulPerfekt.Web                 # http://localhost:5300
dotnet test SchulPerfekt.slnx                             # Tests (Wegwerf-Datenbanken im selben Container)
docker compose -f deploy/docker-compose.yml stop db      # Datenbank anhalten (Daten bleiben)
docker compose -f deploy/docker-compose.yml down -v      # Container und Volume entfernen – löscht alle Daten
```

- Eigene Ports (5440 Datenbank, 5300 Anwendung), damit andere Projekte nicht gestört werden. Datenbank und Schema legt die Anwendung beim
  Start selbst an ([Architektur „Datenbank“](docs/spezifikation/architektur.md)).
- Anmelden über die **Testanmeldung** mit den Demokonten der erfundenen *Grundschule am Lindenhof* und des *Gymnasiums Lindenbrück*.
  Die Demoschule erzeugt an jedem Unterrichtstag ihren Alltag über die echten Dienste (`Startdaten:Alltag`).
- App für Eltern, Lehrkräfte und Kinder (PWA) unter `/app`, Touren unter „Hilfe und Touren“, Übungsschule über „Üben“.
- Android-Geräte-App: [`android/geraete-app`](android/geraete-app/README.md) mit Emulator-Testskript.

### Schulungsbetrieb: bis zu 20 Instanzen mit eigener Spielzeit

Für Fortbildungen bekommt jede Person eine eigene Instanz mit eigener Datenbank; die Kursleitung springt alle gemeinsam zu Zeitpunkten der
„turbulenten Schulwoche“, hält die Zeit an oder lässt sie in Zeitlupe laufen ([FK-14](docs/spezifikation/fachkonzepte/14-schulungsbetrieb-instanzen-und-spielzeit.md)).

```powershell
.\werkzeuge\instanzen.ps1 vorlagen                          # einmal je Softwarestand: 13 Vorlagen in gut 3 Minuten
.\werkzeuge\instanzen.ps1 starten -Anzahl 20 -Marke mo-0715  # http://localhost:5301 … 5320, Zeit angehalten
.\werkzeuge\instanzen.ps1 springen di-1010                   # alle: Dienstag 10:10, Räumungsübung läuft
.\werkzeuge\instanzen.ps1 tempo 0.1                          # Zeitlupe (weiter, anhalten, stellen, drehbuch aus, sperren …)
.\werkzeuge\instanzen.ps1 entfernen                          # Instanzen beenden und ihre Datenbanken löschen
```

## Die 34 Module auf einen Blick

✓ umgesetzt (erste Version) · ◐ teilweise · ○ geplant – Details je Modul im Abschnitt „Umsetzungsstand“ der Moduldatei.

| | Nr. | Modul | Kurz | Stand |
| :---: | --- | --- | --- | --- |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m01.svg" width="24" height="24" alt=""> | 01 | [Identität, Konten und Rechte](docs/spezifikation/anforderungen/module/01-identitaet-konten-und-rechte.md) | Konten, Rollen, „Warum darf ich das?“ | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m02.svg" width="24" height="24" alt=""> | 02 | [Stammdaten und Schullaufbahn](docs/spezifikation/anforderungen/module/02-stammdaten-und-schullaufbahn.md) | Personen, Familienmodell, Schullaufbahn, SchILD-Import | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m03.svg" width="24" height="24" alt=""> | 03 | [Schuljahr und Unterrichtsorganisation](docs/spezifikation/anforderungen/module/03-schuljahr-und-unterrichtsorganisation.md) | Stundenplan, Stundenplaner (CP-SAT), Oberstufe | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m04.svg" width="24" height="24" alt=""> | 04 | [Vertretungsplanung](docs/spezifikation/anforderungen/module/04-vertretungsplanung.md) | Vertretungsvorschläge mit Begründung, Monitore | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m05.svg" width="24" height="24" alt=""> | 05 | [Digitales Klassenbuch und Anwesenheit](docs/spezifikation/anforderungen/module/05-digitales-klassenbuch-und-anwesenheit.md) | Anwesenheit, Krankmeldung, Entschuldigung | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m06.svg" width="24" height="24" alt=""> | 06 | [Leistung, Prüfungen und Zeugnisse](docs/spezifikation/anforderungen/module/06-leistung-pruefungen-und-zeugnisse.md) | Notenbuch, Kompetenzraster, Zeugnisse, Klausurplan | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m07.svg" width="24" height="24" alt=""> | 07 | [Förderung und pädagogische Begleitung](docs/spezifikation/anforderungen/module/07-foerderung-und-paedagogische-begleitung.md) | Förderpläne, Nachteilsausgleich | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m08.svg" width="24" height="24" alt=""> | 08 | [Kommunikation und Portale](docs/spezifikation/anforderungen/module/08-kommunikation-und-portale.md) | Elternbriefe mit Rücklauf, App für Eltern und Lehrkräfte | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m09.svg" width="24" height="24" alt=""> | 09 | [Termine, Veranstaltungen und Fahrten](docs/spezifikation/anforderungen/module/09-termine-veranstaltungen-und-fahrten.md) | Ausflüge, Elternsprechtag | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m10.svg" width="24" height="24" alt=""> | 10 | [Räume, Ressourcen und Ausleihe](docs/spezifikation/anforderungen/module/10-raeume-ressourcen-und-ausleihe.md) | Raumbuchung, Hallenzeiten, Ausleihe | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m11.svg" width="24" height="24" alt=""> | 11 | [Gebäude und Technik](docs/spezifikation/anforderungen/module/11-gebaeude-und-technik.md) | Mängel, Prüffristen, Schlüssel | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m12.svg" width="24" height="24" alt=""> | 12 | [Sicherheit, Gesundheit und Notfall](docs/spezifikation/anforderungen/module/12-sicherheit-gesundheit-und-notfall.md) | Lagebild, Räumung, Notfallinformationen | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m13.svg" width="24" height="24" alt=""> | 13 | [Personal, Arbeitszeit und Aufsichten](docs/spezifikation/anforderungen/module/13-personal-arbeitszeit-und-aufsichten.md) | Deputat, Mehrarbeit, Fortbildung | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m14.svg" width="24" height="24" alt=""> | 14 | [Lernen, Dateien und Zusammenarbeit](docs/spezifikation/anforderungen/module/14-lernen-dateien-und-zusammenarbeit.md) | Dateien, Unterrichts-Apps (eingebaut: Quiz, GeoGebra, H5P; angebunden: Lern-Apps), Video | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m15.svg" width="24" height="24" alt=""> | 15 | [Geräte und Netz](docs/spezifikation/anforderungen/module/15-geraete-und-netz.md) | Eigene Geräteverwaltung (Android), Bildschirme | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m16.svg" width="24" height="24" alt=""> | 16 | [Schulfinanzen](docs/spezifikation/anforderungen/module/16-schulfinanzen.md) | Einsammlungen, Kassenbuch, Auslagen | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m17.svg" width="24" height="24" alt=""> | 17 | [Statistik, Berichte und Dashboards](docs/spezifikation/anforderungen/module/17-statistik-berichte-und-dashboards.md) | Startseite „Guten Morgen“, Statistik, SmartStatistics | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m18.svg" width="24" height="24" alt=""> | 18 | [Schulträger](docs/spezifikation/anforderungen/module/18-schultraeger.md) | Trägerportal ohne Personendaten | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m19.svg" width="24" height="24" alt=""> | 19 | [Schulaufsicht](docs/spezifikation/anforderungen/module/19-schulaufsicht.md) | Meldungen an die Schulaufsicht | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m20.svg" width="24" height="24" alt=""> | 20 | [Aufgaben, Abläufe und Automatisierung](docs/spezifikation/anforderungen/module/20-aufgaben-ablaeufe-und-automatisierung.md) | Aufgabenkörbe, Automatik mit Protokoll | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m21.svg" width="24" height="24" alt=""> | 21 | [Dokumente, Akte und Archiv](docs/spezifikation/anforderungen/module/21-dokumente-akte-und-archiv.md) | Dokumente, Akte, Archiv | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m22.svg" width="24" height="24" alt=""> | 22 | [KI-Assistenz (Querschnitt)](docs/spezifikation/anforderungen/module/22-ki-assistenz-querschnitt.md) | KI schlägt vor, Code prüft | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m23.svg" width="24" height="24" alt=""> | 23 | [Gemeinschaft, Gremien und Förderverein](docs/spezifikation/anforderungen/module/23-gemeinschaft-gremien-und-foerderverein.md) | Fundbüro, Förderverein, Gremien (über Modul 33) | ◐ teilweise |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m24.svg" width="24" height="24" alt=""> | 24 | [Wohlbefinden, Prävention und Beteiligung](docs/spezifikation/anforderungen/module/24-wohlbefinden-praevention-und-beteiligung.md) | Stimmungsabfrage, Kummerkasten | ◐ teilweise |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m25.svg" width="24" height="24" alt=""> | 25 | [Campus, Zutritt und Versorgung](docs/spezifikation/anforderungen/module/25-campus-zutritt-und-versorgung.md) | Ausweis, Besucher, Schließfächer, Mensa | ◐ teilweise |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m26.svg" width="24" height="24" alt=""> | 26 | [Lernwege, Portfolio und Talente](docs/spezifikation/anforderungen/module/26-lernwege-portfolio-und-talente.md) | ePortfolio, Wettbewerbe | ◐ teilweise |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m27.svg" width="24" height="24" alt=""> | 27 | [Sport und Schulsport](docs/spezifikation/anforderungen/module/27-sport-und-schulsport.md) | Schwimmnachweise, Sportfest | ◐ teilweise |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m28.svg" width="24" height="24" alt=""> | 28 | [Personalentwicklung, Arbeitsschutz und Ausbildung](docs/spezifikation/anforderungen/module/28-personalentwicklung-arbeitsschutz-und-ausbildung.md) | Arbeitsschutz, Unterweisungen, Ausbildung | ◐ teilweise |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m29.svg" width="24" height="24" alt=""> | 29 | [Qualitätsentwicklung und Schulprogramm](docs/spezifikation/anforderungen/module/29-qualitaetsentwicklung-und-schulprogramm.md) | Schulprogramm, Konzepte, Fortbildungsplan | ◐ teilweise |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m30.svg" width="24" height="24" alt=""> | 30 | [Öffentlichkeit und Außendarstellung](docs/spezifikation/anforderungen/module/30-oeffentlichkeit-und-aussendarstellung.md) | Neuigkeiten, Feeds, Infoabende | ◐ teilweise |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m31.svg" width="24" height="24" alt=""> | 31 | [Telefonie und Sprachagent](docs/spezifikation/anforderungen/module/31-telefonie-und-sprachagent.md) | Sprachagent, Telefonnotizen | ◐ teilweise |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m32.svg" width="24" height="24" alt=""> | 32 | [Bedienhilfen und integriertes Lernprogramm](docs/spezifikation/anforderungen/module/32-bedienhilfen-und-integriertes-lernprogramm.md) | Touren, Übungsschule | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m33.svg" width="24" height="24" alt=""> | 33 | [Mitwirkung, Gremien und Wahlen](docs/spezifikation/anforderungen/module/33-mitwirkung-gremien-und-wahlen.md) | Wahlen, Ämter | ✓ umgesetzt |
| <img src="src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m34.svg" width="24" height="24" alt=""> | 34 | [Schulanmeldung und Aufnahmeverfahren](docs/spezifikation/anforderungen/module/34-schulanmeldung-und-aufnahmeverfahren.md) | Anmeldung, Losverfahren, Bescheide | ✓ umgesetzt |

## Spezifikation

Die Spezifikation in [`docs/spezifikation/`](docs/spezifikation/) ist führend; fachliche Änderungen ziehen sie im selben Commit nach.

| Bereich | Inhalt |
| --- | --- |
| [Anforderungen](docs/spezifikation/anforderungen/README.md) | [Ziel und Quellen](docs/spezifikation/anforderungen/01-ziel-und-quellen.md) · [Akteure und Rollen](docs/spezifikation/anforderungen/02-akteure-und-rollen.md) · [Bestehende Systeme](docs/spezifikation/anforderungen/03-bestehende-systeme.md) · [Module im Überblick](docs/spezifikation/anforderungen/04-module-im-ueberblick.md) · [Wirkungsketten](docs/spezifikation/anforderungen/05-wirkungsketten.md) · [Querschnitt](docs/spezifikation/anforderungen/06-querschnittsanforderungen.md) · [Schnittstellen](docs/spezifikation/anforderungen/07-schnittstellen.md) · [Nichtfunktionale Anforderungen](docs/spezifikation/anforderungen/08-nichtfunktionale-anforderungen.md) · [Phasenplan und Pilot](docs/spezifikation/anforderungen/09-phasenplan-und-pilot.md) · [Entscheidungen](docs/spezifikation/anforderungen/10-entscheidungen-und-offene-fragen.md) · [Quellen und VhsPerfekt](docs/spezifikation/anforderungen/11-quellen-und-vhsperfekt.md) |
| [Fachkonzepte](docs/spezifikation/fachkonzepte/README.md) | [FK-00](docs/spezifikation/fachkonzepte/00-grundlagen.md) Grundlagen: Mandanten, Zeit, Ereignisse, Protokoll, Trockenlauf · [FK-01](docs/spezifikation/fachkonzepte/01-identitaet-und-rechte.md) Identität, Konten und Rechte · [FK-02](docs/spezifikation/fachkonzepte/02-personen-und-familie.md) Personen, Familienmodell und Schullaufbahn · [FK-03](docs/spezifikation/fachkonzepte/03-schuljahreswechsel.md) Schuljahreswechsel mit Trockenlauf · [FK-04](docs/spezifikation/fachkonzepte/04-schuljahr-und-stundenplan.md) Schuljahr, Lerngruppen und Stundenplan · [FK-05](docs/spezifikation/fachkonzepte/05-planungsmodell-und-optimierer.md) Planungsmodell und Optimierer · [FK-06](docs/spezifikation/fachkonzepte/06-vertretungsplanung.md) Vertretungsplanung · [FK-07](docs/spezifikation/fachkonzepte/07-klassenbuch-und-anwesenheit.md) Klassenbuch und Anwesenheit · [FK-08](docs/spezifikation/fachkonzepte/08-krankmeldung-und-elternkommunikation.md) Krankmeldung, Beurlaubung und Elternkommunikation · [FK-09](docs/spezifikation/fachkonzepte/09-aufgaben-und-dokumente.md) Aufgaben, Automatik und Dokumente · [FK-10](docs/spezifikation/fachkonzepte/10-ki-assistenz.md) KI-Assistenz · [FK-11](docs/spezifikation/fachkonzepte/11-bedienhilfen.md) Bedienhilfen und Lernprogramm · [FK-12](docs/spezifikation/fachkonzepte/12-schulanmeldung-und-aufnahme.md) Schulanmeldung und Aufnahmeverfahren · [FK-13](docs/spezifikation/fachkonzepte/13-smartstatistics.md) SmartStatistics – Statistiken mit KI, ohne dass Daten durch die KI gehen · [FK-14](docs/spezifikation/fachkonzepte/14-schulungsbetrieb-instanzen-und-spielzeit.md) Schulungsbetrieb: Mehrfach-Instanzen und Spielzeit · [FK-15](docs/spezifikation/fachkonzepte/15-unterrichts-apps.md) Unterrichts-Apps: eingebaut oder angebunden · [FK-16](docs/spezifikation/fachkonzepte/16-schnellauswahl-und-hilferuf.md) Schnellauswahl und Hilferuf |
| Technik | [Architektur](docs/spezifikation/architektur.md) · [Datenmodell](docs/spezifikation/datenmodell.md) · [Fahrplan](docs/spezifikation/fahrplan.md) · [Abnahme Phase 1](docs/abnahme-phase-1.md) |
| Gestaltung | [Designschema](docs/spezifikation/designschema.md) (Logo, Farben, Schrift) · [Klickbarer Mock des Endausbaus](docs/spezifikation/prototyp/README.md) |

## Präsentationen

Mit echten Bildschirmfotos der laufenden Anwendung (erfundene Daten), gebaut aus `folien.json` mit `werkzeuge/praesentation.py`:

| Präsentation | Für | Dateien |
| --- | --- | --- |
| Eine turbulente Schulwoche | alle – die Geschichte einer Woche an der Lindenhofschule | [PPTX](docs/praesentation/schulwoche/schulwoche.pptx) · [PDF](docs/praesentation/schulwoche/schulwoche.pdf) · [Drehbuch](docs/praesentation/schulwoche/drehbuch.md) |
| Für die Schulleitung | Schulleitungen | [PPTX](docs/praesentation/schulleitung/schulleitung.pptx) · [PDF](docs/praesentation/schulleitung/schulleitung.pdf) |
| Für den Schulträger | Stadtverwaltung als Schulträger | [PPTX](docs/praesentation/schultraeger/schultraeger.pptx) · [PDF](docs/praesentation/schultraeger/schultraeger.pdf) |
| Sicherheit, Datenschutz und Betrieb | IT-Leitung und Datenschutzbeauftragte des Schulträgers (gemeinsam für alle Anwendungen auf Basis von coreperfect) | [PDF](https://github.com/klaus-liebler/coreperfect/blob/main/docs/praesentation/sicherheit-datenschutz-betrieb/sicherheit-datenschutz-betrieb.pdf) · [was in SchulPerfekt gilt](docs/sicherheit-und-betrieb.md) |

## Technik

| Schicht | Umsetzung |
| --- | --- |
| Oberfläche | Blazor Server mit Radzen (Verwaltung), Blazor WebAssembly als PWA (Eltern, Lehrkräfte, Kinder) |
| Fachlogik | .NET 11, Fachregeln rein und testbar, Landesrecht als Landesprofil (JSON) |
| Daten | PostgreSQL 17, bitemporale Stammdaten, Mandantentrennung per Row Level Security, Protokoll verkettet |
| Planung | OR-Tools CP-SAT für Stundenplan, Vertretung, Kurse und Klausuren – mit unabhängigem Prüfer |
| KI | Adapter (Cloud mit Pseudonymen oder lokal); MCP-Server für SmartStatistics, OAuth 2.1 mit PKCE |
| Geräte | eigene Geräteverwaltung mit Android-Geräte-App (Device Owner), QR-Einrichtung, Gerätezertifikate |

## Lizenz und Kontakt

Lizenz: [EUPL-1.2](LICENSE). Kontakt: Klaus Liebler über [GitHub](https://github.com/klaus-liebler) bzw. Issues in diesem Repository. Pilot: vierzügige Grundschule im fiktiven Ort Lindenbrück (NRW) – alle Namen, Kinder und Zahlen in
Demodaten und Präsentationen sind erfunden. Ideengeber für Bedienkonzepte und Datenregeln ist [VhsPerfekt](https://github.com/klaus-liebler/vhsperfekt).
