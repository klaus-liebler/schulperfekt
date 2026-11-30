# Modul 24 – Wohlbefinden, Prävention und Beteiligung ★

Modul 24 der [Anforderungen](../README.md). Anwendungsfälle (UC-24nn) und funktionale Anforderungen (FA-24nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-2401 | Anonym melden (Mobbing, Cybermobbing, Gewalt, Sorge um eine Mitschülerin) mit optionalem Rückkanal ohne Identität | Schüler/innen / Eltern | Beratungsteam übernimmt den Fall | 3 |
| UC-2402 | Fall im Beratungsteam bearbeiten (Einschätzung, Maßnahmen, Gespräche, Abschluss) mit strenger Vertraulichkeit | Beratungslehrkraft / Schulsozialarbeit | Wiedervorlage | 3 |
| UC-2403 | Stimmungsabfrage in der Klasse (anonym, kurz, regelmäßig) und Trend sehen | Klassenleitung | Klassenrat ansetzen | 3 |
| UC-2404 | Feedback von Schüler/innen an die eigene Lehrkraft (anonym, nur für die Lehrkraft sichtbar) | Lehrkraft | Ergebnis mit der Klasse besprechen | 3 |
| UC-2405 | Streitschlichtung: Termine, Schlichter/innen, Vereinbarung, Nachgespräch | Streitschlichter-Team | Nachgespräch planen | 3 |
| UC-2406 | Beschwerde von Eltern annehmen, zuständig zuordnen, Frist und Antwort verfolgen | Sekretariat / Schulleitung | Antwort senden | 3 |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-2401 | Anonyme Meldestelle: Meldung ohne Identität (keine Konto- oder Geräte-ID gespeichert), Rückkanal über Fallcode, Kategorien, Dringlichkeit, Hinweis auf externe Hilfsangebote | Soll | 3 |
| FA-2402 | Fallbearbeitung im Beratungsteam mit eigener Vertraulichkeitsstufe, Protokoll und Übergang in Kinderschutzvorgang (FA-704), wenn nötig | Soll | 3 |
| FA-2403 | Kurze anonyme Stimmungsabfragen je Klasse mit Mindestgruppengröße (keine Auswertung unter n = 5) | Kann | 3 |
| FA-2404 | Feedback an Lehrkräfte: Ergebnisse nur für die Lehrkraft, nicht für Schulleitung, außer die Lehrkraft gibt frei | Kann | 3 |
| FA-2405 | Beschwerdemanagement mit Zuständigkeit, Frist, Eskalation und Antwortvorlage | Soll | 3 |

## Umsetzungsstand (24.11.2026)

Erste Version (Seite „Wohlbefinden“, Karte in der Schüler-App, Kachel auf der Startseite der Schulleitung):

- **FA-2403 Stimmungsabfrage:** Klassenleitung oder Schulleitung startet eine kurze Abfrage in einer Klasse ab Jahrgang 3 (⚑ Schulregel), höchstens 14 Tage offen.
  Kinder antworten in der App mit „gut“, „es geht“ oder „nicht gut“. Gespeichert werden Antwort und Tag ohne Person; die Teilnahme steht getrennt
  (nur gegen Doppelabstimmung), Kennungen sind zufällig, das Absenden erzeugt keinen Vorgang mit Personenbezug. Anteile gibt es erst ab k Antworten
  je Klasse (Schulregel `Statistik.Mindestzellgroesse`, NRW 5). Die Startseite zeigt den Anteil „gut“ über alle auswertbaren Klassen der letzten
  sechs Wochen.
- **FA-2401 Kummerkasten (Teil):** anonyme Meldung mit Art und Text (verschlüsselt), ohne Konto- oder Geräte-ID; das Kind erhält einen Fallcode und liest
  damit die Antwort. Lesen und antworten darf nur die Rolle **Beratungsteam** (Schulsozialarbeit, Vertrauenslehrkraft), nicht die Schulleitung; jeder
  Lesezugriff wird protokolliert. Die Startseite zeigt nur die Zahl ungelesener Meldungen. Hinweis auf die Nummer gegen Kummer in der App.
- **FA-2401 Meldungen von Eltern (24.11.2026):** Eltern schreiben über dieselbe Karte in der App anonym an das Beratungsteam (Hinweis auf das
  Elterntelefon der Nummer gegen Kummer); die Meldung trägt nur das Kennzeichen „von Eltern“, keine Person.
- **FA-2402 Fallbearbeitung (24.11.2026, Seite „Beratung und Kinderschutz“):** Das Beratungsteam übernimmt eine Meldung als Fall (bleibt anonym) oder legt
  einen Fall direkt an, optional mit Kind. Fall mit Dringlichkeit, Wiedervorlage (hoch: 2 Tage, sonst 14 Tage ⚑ Schulregel) und Protokoll aus Gespräch,
  Einschätzung, Maßnahme, Notiz und Abschluss; Texte verschlüsselt, Einträge nicht änderbar. Eigene Datenkategorie „Beratungsfälle“ mit Schutzstufe
  „besonders“: nur das Beratungsteam, ausdrücklich nicht die Schulleitung. Übergang in einen Kinderschutzvorgang (FA-704), sobald das Kind bekannt ist.
  Fällige Wiedervorlagen erscheinen auf der Startseite des Beratungsteams.
- **FA-2404 Feedback an Lehrkräfte (24.11.2026, Seite „Feedback“, Karte in der Schüler-App):** Lehrkraft startet eine Runde in einer Klasse ab Jahrgang 3,
  in der sie unterrichtet (höchstens 14 Tage). Vier feste Aussagen (1 bis 4) und ein freiwilliger Wunsch; anonym wie die Stimmungsabfrage, Werte und
  Wünsche erst ab k Antworten. Ergebnisse sieht nur die Lehrkraft; die Schulleitung nur nach Freigabe durch die Lehrkraft (jederzeit zurücknehmbar).
- **FA-2405 Beschwerdemanagement (24.11.2026, Seite „Beschwerden“):** Sekretariat oder Schulleitung nehmen eine Beschwerde auf (Kanal, Absender, optional
  verknüpfte Eltern, Betreff, Inhalt), ordnen sie einer zuständigen Person zu (fehlertolerante Suche) und setzen eine Frist (Standard 14 Tage ⚑ Schulregel).
  Die zuständige Person bekommt eine Aufgabe und antwortet mit einer Vorlage (Eingangsbestätigung, Zwischenbescheid, Gesprächsangebot, Abschluss);
  Umverteilen ist möglich. „Überfällig“ wird zur Laufzeit abgeleitet und erscheint auf der Startseite der Schulleitung (Eskalation). Zuständige sehen
  nur ihre eigenen Beschwerden.
- Noch offen: Streitschlichtung (UC-2405), Versand der Beschwerdeantwort direkt aus der Seite (heute über Nachrichten oder Brief), Beschwerden von Eltern
  direkt in der App, Trend der Stimmung über mehrere Abfragen.
