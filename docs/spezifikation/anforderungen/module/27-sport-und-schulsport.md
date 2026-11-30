# Modul 27 – Sport und Schulsport

Modul 27 der [Anforderungen](../README.md). Anwendungsfälle (UC-27nn) und funktionale Anforderungen (FA-27nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-2701 | Bundesjugendspiele/Sportfest: Riegen bilden, Werte mobil erfassen, Punkte und Urkunden automatisch | Sportlehrkräfte | Urkunden drucken, Ergebnisse melden | 3 |
| UC-2702 | Sportabzeichen und Schwimmabzeichen/Schwimmfähigkeit dokumentieren (relevant für Fahrten und Schwimmunterricht) | Sportlehrkraft | Schwimmerlaubnis in die Notfallmappe | 3 |
| UC-2703 | Schulmannschaften und Turniere (Anmeldung, Fahrten, Ergebnisse) | Sportlehrkraft | Vertretung für Begleitung planen | 4 |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-2701 | Sportfeste/Bundesjugendspiele: Riegen, mobile Werterfassung offline, Punkteberechnung nach aktueller Wertungstabelle (Adapter, ⚑ prüfen), Urkunden | Soll | 3 |
| FA-2702 | Sport- und Schwimmabzeichen, Schwimmfähigkeit als Merkmal mit Datum; wirkt auf Fahrten (Schwimmerlaubnis) und Notfallmappe | Soll | 3 |
| FA-2703 | Schulmannschaften und Turniere mit Anmeldung, Begleitung und Ergebnissen | Kann | 4 |

## Umsetzungsstand (24.11.2026)

Erste Version (Seite „Schulsport“):

- **FA-2702 Schwimm- und Sportnachweise:** Seepferdchen, Schwimmabzeichen Bronze/Silber/Gold, Feststellung „schwimmfähig“ und Sportabzeichen mit Datum
  je Kind (nicht in der Zukunft). „Schwimmfähig“ wird nie gespeichert, sondern aus den Nachweisen abgeleitet (FK-00 R3); die Klassenansicht nennt die
  Kinder ohne Schwimmnachweis (`SportDienst.OhneSchwimmnachweisAsync` für Ausflüge ans Wasser und Schwimmunterricht).
- **FA-2701 Sportfest:** Sportfest anlegen, Werte je Kind und Disziplin (Sprint 50 m, Weitsprung, Wurf 80 g) direkt in der Tabelle erfassen – der letzte
  Wert zählt –, Punkte und Urkunde (Teilnahme-, Sieger-, Ehrenurkunde) sofort. Formel nach dem Aufbau der amtlichen Wertungstabellen, Konstanten und
  Urkundengrenzen sind Annahmen ⚑ prüfen (`Fachregeln.Sportfestwertung`, später Adapter für die gültige Tabelle).
- Offen: Riegen, Offline-Erfassung am Platz, Urkundendruck, Meldung der Ergebnisse, Schulmannschaften und Turniere (FA-2703), Hinweis direkt in der
  Ausflugsplanung.
