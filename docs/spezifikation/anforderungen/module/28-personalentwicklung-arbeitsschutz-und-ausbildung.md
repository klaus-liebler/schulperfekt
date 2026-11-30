# Modul 28 – Personalentwicklung, Arbeitsschutz und Ausbildung

Modul 28 der [Anforderungen](../README.md). Anwendungsfälle (UC-28nn) und funktionale Anforderungen (FA-28nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-2801 | Arbeitszeit erfassen (Unterricht automatisch aus Plan und Vertretung, übrige Tätigkeiten mit einem Tipp), Monatsübersicht für die Lehrkraft | Lehrkraft | Übersicht exportieren | 3 |
| UC-2802 | Schwangerschaft einer Beschäftigten: anlassbezogene Gefährdungsbeurteilung nach Landesvorlage, Maßnahmen (z. B. keine Aufsicht/kein Sport), Meldung an die Bezirksregierung | Schulleitung | Maßnahmen in Stunden-, Vertretungs- und Aufsichtsplan sperren | 3 |
| UC-2803 | Gefährdungsbeurteilungen für Räume und Tätigkeiten (Fachräume, Sport, Werken) mit Fristen | Schulleitung / Sicherheitsbeauftragte | Maßnahme als Aufgabe | 3 |
| UC-2804 | Ausbildung: Lehramtsanwärter/innen, Praxissemester, Praktikant/innen mit Ausbildungslehrkräften, Unterrichtsbesuchen, Ausbildungsunterricht | Ausbildungsbeauftragte/r | Termine an Seminar melden | 3 |
| UC-2805 | Hospitation und kollegiale Unterrichtsbesuche planen | Lehrkraft | Raum und Vertretung | 4 |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-2801 | Arbeitszeiterfassung für Beschäftigte: Unterricht, Vertretung, Aufsichten, Konferenzen und Fahrten automatisch aus dem System, sonstige Tätigkeiten per Schnellerfassung; Daten gehören der Person, Auswertung für Schule/Land nur aggregiert und nach Landesregelung ⚑ prüfen | Soll | 3 |
| FA-2802 | Mutterschutz: Ablauf nach Landesvorgabe (Mitteilung, Gefährdungsbeurteilung, Maßnahmen, Meldung) ⚑ prüfen; Maßnahmen werden als harte Regeln in Stunden-, Vertretungs- und Aufsichtsplanung wirksam, ohne den Grund preiszugeben | Soll | 3 |
| FA-2803 | Gefährdungsbeurteilungen und Unterweisungen für Räume/Tätigkeiten mit Fristen, Maßnahmen und Nachweis | Soll | 3 |
| FA-2804 | Ausbildung (Vorbereitungsdienst, Praxissemester, Praktika): Zuordnung zu Ausbildungslehrkräften, Ausbildungsunterricht im Plan, Unterrichtsbesuche mit Seminar, Bescheinigungen | Soll | 3 |
| FA-2805 | Hospitationen und kollegiale Unterrichtsbesuche mit Raum- und Vertretungsplanung | Kann | 4 |

## Umsetzungsstand (24.11.2026)

Erste Version (Seite „Arbeitsschutz und Ausbildung“):

- **FA-2803 Gefährdungsbeurteilungen und Unterweisungen:** Beurteilung je Raum oder Tätigkeit mit Ergebnis und Wiederholungsfrist (je Gegenstand gilt
  die jüngste, fällig 30 Tage vorher markiert); Maßnahmen mit Frist werden Aufgaben der Haustechnik und schließen sich beim Erledigen. Unterweisungen
  mit Teilnehmenden (fehlertolerante Auswahl) und Wiederholung; die Liste nennt, wer noch fehlt. Rollen „Sicherheitsbeauftragte/r“ und „Haustechnik“ erfassen.
- **FA-2804 Ausbildung:** Vorbereitungsdienst, Praxissemester, Praktikum mit Ausbildungslehrkraft, Seminar und Zeitraum; Unterrichtsbesuche nur im
  Zeitraum. Ausbildungsbeauftragte und Schulleitung sehen alle, Auszubildende und ihre Ausbildungslehrkräfte die eigene Ausbildung.
- Offen: Arbeitszeiterfassung (FA-2801), Mutterschutz-Ablauf mit harten Planungsregeln (FA-2802 ⚑), Ausbildungsunterricht im Stundenplan,
  Meldung von Besuchsterminen an das Seminar, Hospitationen (FA-2805).
