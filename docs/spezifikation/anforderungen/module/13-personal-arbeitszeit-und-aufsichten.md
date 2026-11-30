# Modul 13 – Personal, Arbeitszeit und Aufsichten

Modul 13 der [Anforderungen](../README.md). Anwendungsfälle (UC-13nn) und funktionale Anforderungen (FA-13nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-1301 | Deputat, Ermäßigungen (Alter, Schwerbehinderung, Funktion) und Anrechnungsstunden je Lehrkraft pflegen ⚑ prüfen | Schulleitung | Unterrichtsverteilung abgleichen | 3 |
| UC-1302 | Mehrarbeit und Vertretungsstunden automatisch erfassen, Monatsmeldung erzeugen ⚑ prüfen | System / Sekretariat | an die Bezirksregierung bzw. Bezügestelle übermitteln | 3 |
| UC-1303 | Fortbildung beantragen, genehmigen, Teilnahme nachweisen | Lehrkraft / Schulleitung | Vertretung vorplanen | 3 |
| UC-1304 | Fristen und Belehrungen überwachen (Infektionsschutzbelehrung, erweitertes Führungszeugnis, Erste-Hilfe-Kurs, Datenschutzschulung) | System | Erinnerung an Person und Schulleitung | 3 |
| UC-1305 | Lehrkraft-Dokumente einsehen (eigene Stundenübersicht, Mehrarbeitskonto, Bescheinigungen) | Lehrkraft | Abweichung melden | 3 |
| UC-1306 | Neue Lehrkraft einarbeiten (Checkliste: Konto, Schlüssel, Belehrungen, Mentor) | Schulleitung | Aufgaben verteilen | 3 |

## Umsetzungsstand (23.11.2026, Phase 3)

| Anforderung | Stand |
| --- | --- |
| FA-1301, UC-1301 | Seite „Personal“: Deputat aus der Beschäftigung, Anrechnungen je Schuljahr mit Grund (versioniert, ⚑ Landesrecht), Soll gegen Ist aus der Unterrichtsverteilung mit Differenz |
| FA-1302, UC-1302 | Mehrarbeitskonto je Monat aus dem Tagesplan: gehaltene Vertretungen minus Minderstunden (eigene Stunden entfallen ohne eigene Abwesenheit ⚑ Verrechnung prüfen), meldepflichtig über 3 Stunden ⚑; Monatsmeldung als CSV ⚑ Landesformat |
| FA-1303, UC-1303 | Fortbildungsantrag der Lehrkraft mit Aufgabe für die Schulleitung; Genehmigung (zweiter Faktor) meldet die Abwesenheit „Fortbildung“ an die Vertretungsplanung, Ablehnung nur mit Grund |
| FA-1304, UC-1304 | Belehrungen und Nachweise (Infektionsschutz 24 Monate, erweitertes Führungszeugnis 60 Monate, Datenschutz 12 Monate, Erste Hilfe 24 Monate für Ersthelfer ⚑ prüfen) – nur Art und Datum; monatlicher Lauf erinnert die Person selbst (Aufgabe im eigenen Korb) |
| FA-1305 | eingehalten: keine Personalakteninhalte, keine Inhalte von Führungszeugnissen |
| offen | Einarbeitungs-Checkliste (UC-1306), eigene Stundenübersicht als Bescheinigung (UC-1305), Übermittlung an Bezirksregierung bzw. Bezügestelle |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-1301 | Deputat (Pflichtstunden, Teilzeit), Ermäßigungen und Anrechnungen je Schuljahr, versioniert (Landesprofil ⚑ prüfen) | Soll | 3 |
| FA-1302 | Mehrarbeits- und Vertretungskonto automatisch aus freigegebenen Vertretungen und Veranstaltungen; Monatsmeldung im Landesformat | Soll | 3 |
| FA-1303 | Fortbildungsanträge mit Genehmigung und Vertretungsvorplanung | Soll | 3 |
| FA-1304 | Fristen für Belehrungen und Nachweise je Person und Tätigkeit mit Erinnerungen | Soll | 3 |
| FA-1305 | Personalakteninhalte gehören nicht in SchulPerfekt; nur schulorganisatorisch notwendige Angaben (Datensparsamkeit) | Muss | 0 |
