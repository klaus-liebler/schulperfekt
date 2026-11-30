# SchulPerfekt – Anforderungsanalyse und Anwendungsfälle (Endausbau)

Stand: 22.11.2026 · Entwurf 9 (zuletzt: Pilot Grundschule in NRW im fiktiven Ort Lindenbrück, Schulsiegel bestätigt; davor Entscheidungen von Klaus – Technik, eigene Android-Geräteverwaltung statt MDM-Adapter, Lizenz EUPL-1.2) · Ansprechpartner: Klaus

Die Anforderungen sind auf Einzeldateien verteilt (seit 22.11.2026, vorher eine Datei `anforderungen.md`). Inhalt und Nummern (UC-mnn, FA-mnn, NFA-nn) sind unverändert; Nummern werden nie neu vergeben.

## Inhalt

| Datei | Inhalt |
| --- | --- |
| [01-ziel-und-quellen.md](01-ziel-und-quellen.md) | Ziel, Umfang und Quellen |
| [02-akteure-und-rollen.md](02-akteure-und-rollen.md) | Akteure und Rollen |
| [03-bestehende-systeme.md](03-bestehende-systeme.md) | Erkenntnisse aus bestehenden Systemen |
| [04-module-im-ueberblick.md](04-module-im-ueberblick.md) | Module im Überblick |
| [05-wirkungsketten.md](05-wirkungsketten.md) | Wirkungsketten: wo Integration die Arbeit erleichtert |
| [06-querschnittsanforderungen.md](06-querschnittsanforderungen.md) | Querschnittsanforderungen |
| [07-schnittstellen.md](07-schnittstellen.md) | Schnittstellen |
| [08-nichtfunktionale-anforderungen.md](08-nichtfunktionale-anforderungen.md) | Nichtfunktionale Anforderungen |
| [09-phasenplan-und-pilot.md](09-phasenplan-und-pilot.md) | Phasenplan, Pilot und Abgrenzungen |
| [10-entscheidungen-und-offene-fragen.md](10-entscheidungen-und-offene-fragen.md) | Entscheidungen und offene Fragen |
| [11-quellen-und-vhsperfekt.md](11-quellen-und-vhsperfekt.md) | Quellen und übernommene Ideen |

## Module (Anwendungsfälle und funktionale Anforderungen)

| Nr. | Modul |
| --- | --- |
| 1 | [Identität, Konten und Rechte](module/01-identitaet-konten-und-rechte.md) |
| 2 | [Stammdaten und Schullaufbahn](module/02-stammdaten-und-schullaufbahn.md) |
| 3 | [Schuljahr und Unterrichtsorganisation](module/03-schuljahr-und-unterrichtsorganisation.md) |
| 4 | [Vertretungsplanung ★](module/04-vertretungsplanung.md) |
| 5 | [Digitales Klassenbuch und Anwesenheit](module/05-digitales-klassenbuch-und-anwesenheit.md) |
| 6 | [Leistung, Prüfungen und Zeugnisse](module/06-leistung-pruefungen-und-zeugnisse.md) |
| 7 | [Förderung und pädagogische Begleitung](module/07-foerderung-und-paedagogische-begleitung.md) |
| 8 | [Kommunikation und Portale](module/08-kommunikation-und-portale.md) |
| 9 | [Termine, Veranstaltungen und Fahrten](module/09-termine-veranstaltungen-und-fahrten.md) |
| 10 | [Räume, Ressourcen und Ausleihe](module/10-raeume-ressourcen-und-ausleihe.md) |
| 11 | [Gebäude und Technik](module/11-gebaeude-und-technik.md) |
| 12 | [Sicherheit, Gesundheit und Notfall ★](module/12-sicherheit-gesundheit-und-notfall.md) |
| 13 | [Personal, Arbeitszeit und Aufsichten](module/13-personal-arbeitszeit-und-aufsichten.md) |
| 14 | [Lernen, Dateien und Zusammenarbeit](module/14-lernen-dateien-und-zusammenarbeit.md) |
| 15 | [Geräte und Netz](module/15-geraete-und-netz.md) |
| 16 | [Schulfinanzen](module/16-schulfinanzen.md) |
| 17 | [Statistik, Berichte und Dashboards ★](module/17-statistik-berichte-und-dashboards.md) |
| 18 | [Schulträger](module/18-schultraeger.md) |
| 19 | [Schulaufsicht](module/19-schulaufsicht.md) |
| 20 | [Aufgaben, Abläufe und Automatisierung](module/20-aufgaben-ablaeufe-und-automatisierung.md) |
| 21 | [Dokumente, Akte und Archiv](module/21-dokumente-akte-und-archiv.md) |
| 22 | [KI-Assistenz (Querschnitt) ★](module/22-ki-assistenz-querschnitt.md) |
| 23 | [Gemeinschaft, Gremien und Förderverein](module/23-gemeinschaft-gremien-und-foerderverein.md) |
| 24 | [Wohlbefinden, Prävention und Beteiligung ★](module/24-wohlbefinden-praevention-und-beteiligung.md) |
| 25 | [Campus, Zutritt und Versorgung](module/25-campus-zutritt-und-versorgung.md) |
| 26 | [Lernwege, Portfolio und Talente](module/26-lernwege-portfolio-und-talente.md) |
| 27 | [Sport und Schulsport](module/27-sport-und-schulsport.md) |
| 28 | [Personalentwicklung, Arbeitsschutz und Ausbildung](module/28-personalentwicklung-arbeitsschutz-und-ausbildung.md) |
| 29 | [Qualitätsentwicklung und Schulprogramm](module/29-qualitaetsentwicklung-und-schulprogramm.md) |
| 30 | [Öffentlichkeit und Außendarstellung](module/30-oeffentlichkeit-und-aussendarstellung.md) |
| 31 | [Telefonie und Sprachagent ★](module/31-telefonie-und-sprachagent.md) |
| 32 | [Bedienhilfen und integriertes Lernprogramm ★](module/32-bedienhilfen-und-integriertes-lernprogramm.md) |
| 33 | [Mitwirkung, Gremien und Wahlen ★](module/33-mitwirkung-gremien-und-wahlen.md) |
| 34 | [Schulanmeldung und Aufnahmeverfahren ★](module/34-schulanmeldung-und-aufnahmeverfahren.md) |
