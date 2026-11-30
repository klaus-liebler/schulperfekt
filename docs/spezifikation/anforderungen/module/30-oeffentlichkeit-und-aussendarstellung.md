# Modul 30 – Öffentlichkeit und Außendarstellung

Modul 30 der [Anforderungen](../README.md). Anwendungsfälle (UC-30nn) und funktionale Anforderungen (FA-30nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-3001 | Öffentliche Termine, Neuigkeiten und Vertretungsinfos (ohne Personendaten) an die Schulwebsite liefern | System | Feed prüfen | 3 |
| UC-3002 | Infoabend/Tag der offenen Tür für künftige Familien: Anmeldung, Erinnerung, Übergang in die Schulanmeldung (UC-201) | Sekretariat | Anmeldung freischalten | 3 |
| UC-3003 | Aufführung/Konzert mit Platzkarten und Kasse (Einnahmen ins Veranstaltungskassenbuch) | Orga-Team | Kassenabschluss | 4 |
| UC-3004 | Pressemitteilung mit Fotos nur bei vorliegender Einwilligung | Schulleitung | Veröffentlichung dokumentieren | 4 |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-3001 | Öffentliche Feeds (Termine, Neuigkeiten, Speiseplan, anonymisierter Vertretungsplan) für Website/CMS per iCal, RSS und API | Soll | 3 |
| FA-3002 | Anmeldung zu Informationsveranstaltungen für künftige Familien mit Übergang in die Online-Voranmeldung (FA-206) | Soll | 3 |
| FA-3003 | Ticketing für Schulveranstaltungen (Kontingente, Platzkarten, Einlass per QR) mit Kasse (FA-908) | Kann | 4 |
| FA-3004 | Veröffentlichungen mit Fotos nur nach automatischer Einwilligungsprüfung (FA-2303) | Muss | 3 |

## Umsetzungsstand (24.11.2026)

Erste Version (Seite „Öffentlichkeitsarbeit“ unter Kommunikation, öffentliche Seite `/info/{Adresse}`):

- **FA-3001 Feeds:** geheime, widerrufbare Feedadresse je Schule (gespeichert wird nur der Prüfwert, die Adresse ist einmalig sichtbar); Neuigkeiten als
  RSS 2.0 und JSON, öffentliche Termine als iCal (Veranstaltungen, die für das Foyer freigegeben und genehmigt sind, und Infoabende). Neuigkeiten lassen sich
  zurückziehen. Keine Personendaten in Feeds.
- **FA-3002 Infoabende:** Termin mit Ort und Plätzen; Familien melden sich ohne Konto über die öffentliche Seite an (Name, E-Mail, Personen); gleiche
  E-Mail-Adresse wird zusammengeführt, die Platzgrenze gilt. Das Sekretariat sieht die Anmeldeliste.
- Offen: anonymisierter Vertretungsplan und Speiseplan als Feed, Übergang in die Online-Voranmeldung (FA-206), Erinnerung an Angemeldete, Ticketing
  (FA-3003), Fotos mit Einwilligungsprüfung (FA-3004, braucht FA-2303), Löschfrist der Anmeldedaten ⚑.
