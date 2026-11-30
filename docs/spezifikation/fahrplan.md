# SchulPerfekt – Fahrplan

Stand: 22.11.2026 · Entwurf 1 · Ansprechpartner: Klaus

Der Fahrplan ordnet die Arbeit nach dem [Phasenplan](anforderungen/09-phasenplan-und-pilot.md#phasenplan) in Iterationen. Er
zeigt, was umgesetzt ist, was als Nächstes kommt und woran eine Iteration als fertig gilt. Die Iterationen ab I5 sind ein
**Vorschlag** und werden angepasst, sobald Rückmeldungen aus der Erprobung vorliegen.

Pilot ist die fiktive vierzügige **Grundschule am Lindenhof in Lindenbrück (NRW)**. Weil es keine echte Pilotschule gibt, wird jede
Phase mit den Demodaten und einem Abnahme-Drehbuch erprobt (wie `docs/abnahme-a.md` in VhsPerfekt); ⚑-Stellen werden vor einem
echten Einsatz gegen das geltende Landesrecht geprüft.

## Überblick

| Iteration | Inhalt | Phase | Stand |
| --- | --- | --- | --- |
| I0 | Spezifikation: Anforderungen, Fachkonzepte FK-00 bis FK-12, Architektur, Entscheidungen | – | fertig (22.11.2026) |
| I1 | Gerüst: Solution, Fachmodell aller Fachkonzepte, PostgreSQL per Docker, Landesprofile NRW/BW | 0 | fertig (`9a0f00f`) |
| I2 | Fundament: Familienmodell, Rechteprüfung, Konten mit 2FA, Signatur mit Schul-CA, Postausgang, Demodaten, Verwaltungsoberfläche | 0 | fertig (`bd5dfe1`) |
| I3 | Unterrichtsalltag: Stundenplan, Planungsschicht mit CP-SAT, Vertretung, Klassenbuch, Krankmeldung, Nachrichten, Schuljahreswechsel mit Trockenlauf, Aufnahmeverfahren, KI-Assistenz, Zeitplaner, Touren | 1 | fertig (`dc7c936`, `b50a06c`, `36ea02f`) |
| I4 | Eltern- und Lehrkräfte-App (PWA, offline), Geräteverwaltung Android mit eigener Geräte-App, Teamklassenleitung, Designschema und Logo, Pseudonyme (NFA-20) | 1 / 3 | fertig (`2926c22` bis `801f2e4`); Emulator-Ende-zu-Ende-Test mit Android 15 bestanden |
| I5 | Abnahme Phase 0/1 und Härtung | 0 / 1 | begonnen: Funde aus dem Durchklicken behoben (doppelte Krankmeldung, „Warum darf X“, Anzeigetexte statt interner Namen, Wohnen im Wechselmodell, Knopffarben); Bildschirmübertragung beide Richtungen für Android (FA-1526 bis FA-1528, Emulator-Test bestanden) |
| I6 | Betrieb: Testsystem auf einem Server | – | umgesetzt bis auf den Schritt auf dem Server (wartet auf Klaus' Go) |
| I7 | Phase 2: Notfall, Gesundheit, Unfall, Ganztag | 2 | umgesetzt 23.11.2026 |
| I8 | Phase 2: Leistung, Zeugnisse, Förderung | 2 | umgesetzt 23.11.2026 |
| I9 | Phase 2: Termine, Gremien, Statistik, Lern-Apps | 2 | umgesetzt 23.11.2026 |
| I10 ff. | Phase 3 und 4 | 3 / 4 | Ausblick |

Die Geräteverwaltung (Modul 15) ist nach Klaus' Entscheidung vom 22.11.2026 vorgezogen: eigene Lösung statt Fremd-MDM, zuerst Android.

## Umgesetzt (I1 bis I4)

Was gebaut ist und wie, steht in [architektur.md, „Umsetzungsstand“](architektur.md#umsetzungsstand-22112026); die Tabellen in
[datenmodell.md](datenmodell.md). Kurz:

- **Verwaltung** (Blazor Server, Radzen) auf Port 5300 mit Testanmeldung, „Was als Nächstes?“, Personenakte mit Familie und Historie, Rechteprüfung „Warum darf X das?“, Signatur, Protokoll, Stundenplan, Vertretung, Klassenbuch, Krankmeldungen, Beurlaubungen, Nachrichten, Schuljahreswechsel, Aufnahme, Geräte.
- **App** unter `/app` für Eltern (Krankmeldung, Bestätigungen, Entschuldigung, Beurlaubung, Einwilligungen) und Lehrkräfte (Stunden, Anwesenheit offline, eigene Krankmeldung).
- **Geräte-App** (Kotlin, Device Owner) in `android/geraete-app` mit Emulator-Skript `werkzeuge/emulator-test.ps1`.
- **Tests:** 76 (Domain, Fachregeln, Architektur, Planung, Infrastruktur und Anwendung gegen eine Wegwerf-Datenbank, Web) plus 8 Unit-Tests der Geräte-App.

## I5 · Abnahme Phase 0/1 und Härtung (als Nächstes)

Ziel: Die Abnahmekriterien von Phase 0 und 1 sind mit den Demodaten nachweisbar erfüllt, und die bekannten Lücken aus I1 bis I4 sind geschlossen.

| Arbeitspaket | Inhalt | Bezug |
| --- | --- | --- |
| Abnahme-Drehbuch | **erledigt 23.11.2026** – `docs/abnahme-phase-1.md`: eine Schulwoche an der Grundschule am Lindenhof durchspielen (Krankmeldung um 7:10 → Vertretung → Klassenbuch → Nachfrage bei fehlender Entschuldigung → Elternbrief mit Bestätigung), dazu Schuljahreswechsel im Trockenlauf und eine Einschulungsrunde | Abnahme Phase 0 und 1 |
| Geführte Touren prüfen | **erledigt 23.11.2026** – `werkzeuge/browserpruefung.mjs` spielt alle Touren durch und prüft die Hauptseiten auf Barrierefreiheitsfehler (0 Funde) | FK-11 |
| PDF-Signatur | **Schulsiegel erledigt 23.11.2026** (eingebettet, Prüfseite liest es); persönliche Signaturen einbetten offen – PAdES-Einbettung der Browser- und Siegelsignatur in PDF-Dokumente; Prüfseite liest eingebettete Signaturen | FA-2107 ff., offen seit I2 |
| SchILD-NRW-Import | **erledigt 23.11.2026** (Format ⚑ prüfen) – Import aus einer SchILD-NRW-Exportdatei mit Vorschau und Dublettenprüfung (bisher Demodaten) ⚑ Format prüfen | UC-207, FA-208 |
| Untis-Import | **erledigt 23.11.2026** (GPU001, ⚑ prüfen) – Stundenplan aus einem Untis-Export | FA-301 ff. |
| Leistung | **gemessen 23.11.2026** (Dienstebene gegen PostgreSQL, Entwicklungsrechner): Morgenspitze 537 Elternkonten, 64 gleichzeitig, gesamt 2,1 s, p95 0,5 s; Anwesenheit speichern p95 48–116 ms (Ziel 300 ms); Trockenlauf mit 400 Kindern im Test unter 5 min. **Offen:** Messung mit 2.000 Kindern (Demogenerator für mehr als vier Züge) und über HTTP – Trockenlauf und Morgenlast (300 Krankmeldungen und Erfassungen in 15 Minuten) messen | NFA-04, NFA-18 |
| Mandantentrennung | **bewertet 23.11.2026:** Die Trennung liegt im Dienst (Rechteprüfung mit Schulbereich, Tests). Row-Level Security als zweite Linie lohnt sich erst im Mehrschulbetrieb (NFA-03) und braucht die Schule je Verbindung (Interceptor, Pooling) und Richtlinien auf allen schulbezogenen Tabellen → als festes Arbeitspaket in I6 vor dem ersten Mehrschulbetrieb | architektur.md „Datenbank“ |
| Barrierefreiheit | **teilweise erledigt 23.11.2026** – Beschriftungen, Namen, Überschriften, Sprache automatisch geprüft und behoben (Radzen-Eingaben über `verhalten.js`); Tastatur- und Bildschirmleser-Durchgang von Hand offen | NFA Bedienung |

Fertig, wenn: Drehbuch ohne Fehler durchgespielt, alle Touren grün, Build und Tests grün, Spezifikation nachgezogen.

## I6 · Betrieb: Testsystem auf einem Server

| Arbeitspaket | Inhalt |
| --- | --- |
| Bereitstellung | **erledigt 23.11.2026** – `deploy/server/`: `compose.yml`, Runbook `README-server.md`, Schritte 01–05 mit Sicherung vorher und Rückweg, `ausrollen.sh` (Abbild laden, Datenbank sichern, starten, Gesundheitsprüfung, sonst automatisch zurück), `deploy.ps1`. Lokal geprüft: Abbild gebaut, frische Installation im Produktionsmodus startet mit Demodaten (dabei den Fehler „leere Datenbank gilt als veraltet“ gefunden und behoben). Die Browserprüfung gegen den Produktionscontainer fand zwei Fehler, die nur im veröffentlichten Build auftreten, beide behoben: Die App unter `/app` lud im Release-Build keine Daten (der Trimmer entfernte Konstruktoren und Parameternamen der API-Records), und die Seite „Bildschirme“ rief beim Vorrendern ein Skript auf. Danach 50 Prüfungen, 0 Funde. Auf einem Server noch nicht ausgeführt |
| TLS und Geräte | **erledigt 23.11.2026** – nginx mit TLS und WebSockets, Geräte-Endpunkte mit Gerätezertifikat (mTLS), Geräte-App legt ihr Zertifikat vor, Anwendung prüft Token und Zertifikat gemeinsam (`Geraete:ZertifikatPflicht`); langer Abruf statt 60-Sekunden-Takt seit I4. ⚑ mTLS erst auf dem Server durchspielbar |
| Sicherung | **erledigt 23.11.2026** – nächtliches `pg_dump` mit Rücksicherungsprobe (NFA-12), systemd-Timer, Stand unter „Betriebsstand“, Aufgabe für die Systemverwaltung bei Lücken; lokal gegen den Entwicklungscontainer geprüft. Offen: Wiederherstellung einer einzelnen Schule |
| Echte Anbindungen | **erledigt 23.11.2026** – Mail über SMTP (Adresse erst beim Versand, Umleitung für Testsysteme) und Web-Push (Ende-zu-Ende verschlüsselt, Sperrbildschirm ohne Inhalte); SMS, Übersetzung und KI weiter als Mock, bis Anbieter und Datenschutzfreigabe geklärt sind |
| Mandantentrennung | **erledigt 23.11.2026** – Row-Level Security auf allen Tabellen mit Schule, eigene Rolle, Schule je Verbindung; der Test zeigt: fremde Schule unsichtbar, Schreiben für eine fremde Schule abgelehnt. Dabei fand die Sperre einen echten Fall (CA-Anlage für eine andere Schule im Namen der angemeldeten), behoben |
| Migrationen | vor dem ersten Einsatz mit echten Daten EF-Migrationen einführen (NFA-17); bis dahin Neuaufbau aus dem Modell |

Jeder Schritt auf einem Server nur nach Klaus' Go.

## I7 bis I9 · Phase 2: Sicherheit und Leistung (Vorschlag)

Reihenfolge nach Nutzen für eine Grundschule:

| Iteration | Inhalt | Module |
| --- | --- | --- |
| I7 | **umgesetzt 23.11.2026** – Notfall-Lagebild mit Räumungsübung und Bericht, Alarmeingang, Notfallinformationen (verschlüsselt, Sichtbarkeit nach Verantwortung, Erinnerungen), Verbandbuch mit vorausgefüllter Unfallanzeige, Offene Ganztagsschule mit Buchung, Ausnahmen der Eltern in der App, Ankunft und Abholung (FA-510). Neue abgeleitete Rolle „Beschäftigte/r“ für Verwaltung und Hausmeister (keine Gesundheitsdaten). Offen siehe Modul 12 „Umsetzungsstand“ | 12, 5 |
| I8 | **umgesetzt 23.11.2026** – Leistungsnachweise mit Regelprüfung, Notenbuch mit Vorschlag, Kompetenzraster nach Lehrplanbereichen, Zeugnisse von der Vorbereitung bis zur Ausgabe (Berichts-, Noten- und Mischzeugnis, Empfehlung Klasse 4, Textbausteine aus dem Raster, Freigabe mit zweitem Faktor, versiegeltes PDF mit Fehltagen), Förderpläne mit Zielen und Elternbeteiligung, pädagogische Notizen mit Vertraulichkeit. Offen siehe Modul 6 und 7 „Umsetzungsstand“ | 6, 7 |
| I9 | **umgesetzt 23.11.2026** – Ausflüge mit Genehmigung, Elternbrief mit Zusage/Absage und Wirkung auf Vertretung und Klassenbuch; Elternsprechtag mit automatischer Terminverteilung; Wahl der Klassenpflegschaft mit abgeleitetem Gremienamt; Kontrollzahlen zur amtlichen Statistik mit Plausibilität und Ausfallstatistik; Lern-Apps mit Freigabe und pseudonymer Klassenliste. Übersetzung der Elternbriefe gibt es seit I3 (Übersetzungsseite, Mock). Offen siehe die Module 8, 9, 14, 17 und 33 | 9, 8, 33, 17, 14 |

Telefonie mit Sprachagent (Modul 31) folgt nach I9, weil dafür erst Sprach-Stack und Datenschutzfolgenabschätzung geklärt sein müssen.

Abnahme Phase 2: Räumungsübung mit Lagebild und Halbjahreszeugnisse aus dem System, beides mit den Demodaten.

## Phase 3 (umgesetzt 23.11.2026)

| Paket | Stand |
| --- | --- |
| Räume, Buchung, Ausleihe (Modul 10) | **umgesetzt 23.11.2026** – siehe Modul 10 „Umsetzungsstand“ |
| Gebäude: Mängel, Prüffristen, Schlüssel (Modul 11) | **umgesetzt 23.11.2026** – siehe Modul 11 „Umsetzungsstand“ |
| Personal: Deputat, Mehrarbeit, Fortbildung, Nachweise (Modul 13) | **umgesetzt 23.11.2026** – siehe Modul 13 „Umsetzungsstand“ |
| Schulfinanzen: Einsammeln, Kassenbuch, Auslagen (Modul 16) | **umgesetzt 23.11.2026** – siehe Modul 16 „Umsetzungsstand“ |
| Unterrichtsprofile und Prüfungsvorschlag der Geräte (FA-1509 bis FA-1511, FA-603) | **umgesetzt 23.11.2026** – Server und Android, Emulator-Ende-zu-Ende-Test bestanden |
| Stundenplaner mit Optimierer (FA-306, FA-313 bis FA-319) | **umgesetzt 23.11.2026** – siehe Modul 3 „Umsetzungsstand“ |
| offen | iOS/iPadOS und Windows als Geräteplattformen (gleichrangig im Endausbau; ohne Geräte bzw. Apple-Konto nicht prüfbar ⚑) |

## Phase 4 (umgesetzt 23.11.2026)

| Paket | Stand |
| --- | --- |
| Dateien: persönliche, Lerngruppen- und Gruppenordner, Versionen, Papierkorb, Freigabelinks, Kontingent (FA-1401) | **umgesetzt** – siehe Modul 14 „Umsetzungsstand“ |
| Videokonferenz je Lerngruppe über Jitsi mit Token (FA-1404) | **umgesetzt** – Anbindung an einen echten Jitsi-Server ⚑ offen |
| Netz: Internet je Stunde freischalten, Abfrage für Captive Portal bzw. RADIUS (FA-1514) | **umgesetzt** – Anbindung an ein konkretes Netz ⚑ offen |
| E-Mail: Mailkonten der Beschäftigten aus den Schulkonten, Abfrage für den Mailserver (FA-1403) | **umgesetzt** – Postfächer liegen beim Mailserver des Trägers ⚑ |
| Schulträger: Kennzahlen, Mängel aller Schulen, Prognose (Modul 18) | **umgesetzt** – siehe Modul 18 „Umsetzungsstand“ |
| Schulaufsicht: versiegelte Meldungen mit Eingangsbestätigung, Kennzahlen (Modul 19) | **umgesetzt** – siehe Modul 19 „Umsetzungsstand“ |

## Ausblick Phase 3 und 4

Phase 3 (Organisation): KI-Stundenplanung mit dem Optimierer, Räume und Ausleihe mit Wartung, Gebäude, Personal und Mehrarbeit,
Schulfinanzen mit Auslagenabrechnung, Unterrichtsprofile und Prüfungsmodus der Geräte (FA-1509 bis FA-1511), weitere
Geräteplattformen. Phase 4 (Plattform): Dateien, E-Mail, Videokonferenz, Netz, Schulträger und Schulaufsicht. Reihenfolge und
Schnitt werden nach Phase 2 festgelegt.

## Arbeitsweise

- Jede Iteration endet lauffähig, mit grünen Tests, nachgezogener Spezifikation und auf `main` gepusht.
- Fachliche Entscheidungen fließen in [Entscheidungen und offene Fragen](anforderungen/10-entscheidungen-und-offene-fragen.md); ⚑-Stellen werden vor einem echten Einsatz geprüft.
- Schemaänderungen ohne Altlasten; vor Migrationscode für Alt-Datenbanken wird gefragt (CLAUDE.md).
