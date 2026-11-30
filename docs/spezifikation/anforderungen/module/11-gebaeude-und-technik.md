# Modul 11 – Gebäude und Technik

Modul 11 der [Anforderungen](../README.md). Anwendungsfälle (UC-11nn) und funktionale Anforderungen (FA-11nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-1101 | Mangel melden per Foto und Raum-QR-Code (Lampe defekt, Beamer, Heizung) | alle Beschäftigten, ggf. Schüler/innen | Status verfolgen | 3 |
| UC-1102 | Auftrag bearbeiten, an Schulträger oder Fachfirma weitergeben, abschließen | Hausmeister | Melder/in informieren | 3 |
| UC-1103 | Prüffristen überwachen (Elektroprüfung, Feuerlöscher, Spielgeräte, Sportgeräte, Lüftung) ⚑ prüfen | Hausmeister / Träger | Prüfprotokoll ablegen | 3 |
| UC-1104 | Rüstauftrag aus Veranstaltung erzeugen (Bestuhlung, Technik, Aufschluss) | System | Hausmeister bestätigt | 3 |
| UC-1105 | Schlüssel und Transponder ausgeben, Rückgabe bei Abgang, Verlust melden | Hausmeister / Sekretariat | Schließplan aktualisieren | 3 |
| UC-1106 | Ungenutzte Räume an die Gebäudeleittechnik melden (Heizung/Lüftung absenken) | System | Einsparung auswerten | 4 |
| UC-1107 | Gebäudepläne mit Räumen, Fluchtwegen und Sammelplätzen pflegen | Hausmeister / Träger | im Notfallmodul verwenden | 2 |

## Umsetzungsstand (23.11.2026, Phase 3)

| Anforderung | Stand |
| --- | --- |
| FA-1101, UC-1101, UC-1102 | Seite „Mängel und Prüffristen“: Mangel mit Raum bzw. Anlage, Dringlichkeit und Foto melden (alle Beschäftigten); Aufgabe für die neue abgeleitete Rolle „Haustechnik“ (Hausmeister), bei „sofort“ mit Eskalation nach 2 Stunden; Status in Arbeit, weitergegeben (nur mit Angabe an wen), erledigt, abgelehnt (mit Grund); Erledigung schließt die Aufgabe |
| FA-1102, UC-1103 | Anlagen mit Prüfpflichten und Intervall (versioniert), Prüfungen mit Nachweis; fällig = letzte bestandene Prüfung + Intervall, nie geprüft = sofort; wöchentlicher Lauf legt Aufgaben 30 Tage vorher an; nicht bestanden sperrt bis zur bestandenen Nachprüfung |
| FA-1104, UC-1105 | Schlüssel und Transponder mit Ausgabe, Rückgabe und Verlust; beim Abgang einer Person mit Schlüssel entsteht automatisch die Aufgabe „zurücknehmen“ |
| offen | Rüstaufträge aus Veranstaltungen (FA-1103), Gebäudepläne mit Fluchtwegen (FA-1105), Gebäudeleittechnik und Raumklima (FA-1106, FA-1107, Zusatzhardware), Hitze- und Unwetterregeln (FA-1108) |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-1101 | Mängel- und Auftragsverwaltung mit Foto, Raumbezug, Dringlichkeit, Status, Weitergabe an Träger/Firma und Rückmeldung | Muss | 3 |
| FA-1102 | Prüf- und Wartungsfristen je Anlage/Gerät mit Erinnerung und Protokollablage | Soll | 3 |
| FA-1103 | Rüstaufträge automatisch aus Veranstaltungen und Raumbuchungen | Soll | 3 |
| FA-1104 | Schlüssel-/Transponderverwaltung mit Ausgabe, Rückgabe bei Abgang (Teil der Abgangscheckliste) | Soll | 3 |
| FA-1105 | Gebäudepläne (Etagen, Räume, Fluchtwege, Sammelplätze) als Grundlage für Notfall und Raumsuche | Muss | 2 |
| FA-1106 | Schnittstelle zur Gebäudeleittechnik (Belegung → Heizung/Lüftung), z. B. per MQTT/BACnet-Gateway | Kann | 4 |
| FA-1107 | Raumklima: CO2-, Temperatur- und Lärmsensoren je Raum einbinden (z. B. MQTT), Lüftungshinweis an die Lehrkraft, Auswertung für Gebäudemanagement | Kann | 4 |
| FA-1108 | Hitze- und Unwetterregeln (z. B. Hitzefrei nach Landesregel ⚑ prüfen, Sturmwarnung) als vorbereitete Lage mit Elterninfo und Plananpassung | Soll | 3 |
