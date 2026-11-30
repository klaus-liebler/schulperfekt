# Modul 5 – Digitales Klassenbuch und Anwesenheit

Modul 5 der [Anforderungen](../README.md). Anwendungsfälle (UC-5nn) und funktionale Anforderungen (FA-5nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-501 | Anwesenheit der Stunde erfassen („alle da“ mit Abweichungen, offline möglich) | Lehrkraft | Thema und Hausaufgabe eintragen | 1 |
| UC-502 | Stundeninhalt, Hausaufgabe und Material dokumentieren | Lehrkraft | Hausaufgabe im Schülerportal veröffentlichen | 1 |
| UC-503 | Verspätung, vorzeitiges Gehen, Befreiung (z. B. Sport) erfassen | Lehrkraft | Eltern bei Bedarf informieren | 1 |
| UC-504 | Fehlende Schüler/innen ohne Krankmeldung bis Stunde X automatisch beim Sekretariat bzw. bei Eltern nachfragen | System | Rückmeldung zuordnen | 1 |
| UC-505 | Entschuldigung bearbeiten (Eltern digital, Attest, Fristen), unentschuldigte Fehlzeiten erkennen | Klassenleitung | Gespräch oder Maßnahme anstoßen | 1 |
| UC-506 | Fehlzeitenübersicht je Schüler/in mit Mustern (immer montags, bestimmte Fächer) | Klassenleitung | Schulsozialarbeit einbeziehen | 2 |
| UC-507 | Vermerk, Lob, Tadel, Erziehungs- und Ordnungsmaßnahme dokumentieren (mit Ablauf nach Schulgesetz ⚑ prüfen) | Lehrkraft / Schulleitung | Elternbrief erzeugen | 2 |
| UC-508 | Klassenbuch prüfen und abzeichnen (fehlende Einträge, Schulleitungskontrolle) | Klassenleitung / Schulleitung | Erinnerung an säumige Einträge | 1 |
| UC-509 | Ganztags-/OGS-Anwesenheit inkl. Abholung und Abholberechtigung | pädagogische Fachkraft | Eltern bei Abweichung informieren | 3 |

## Umsetzungsstand Ganztag (23.11.2026, Fahrplan I7)

| Anforderung | Stand |
| --- | --- |
| FA-510, UC-509 | Wochenbuchung je Kind und Wochentag mit Ende und Heimweg, Ausnahmen der Eltern für einen Tag in der App („geht heute allein“, „andere Zeit“, „anderer Abholer“, „fehlt“), Tagesliste „Ganztag“ mit Ankunft und Abgang. Abholen darf, wer laut Familienmodell abholberechtigt ist; ein Abholverbot sperrt immer, jede andere Abweichung nur mit Begründung, und die Eltern werden benachrichtigt (UC-509). Kinder im Ganztag bilden im Lagebild eine eigene Gruppe. |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-501 | Unterrichtsstunde aus Stunden-/Vertretungsplan vorbelegt; Anwesenheit „alle da“ mit Abweichungen in unter 5 Sekunden | Muss | 1 |
| FA-502 | Bekannte Abwesenheiten (Krankmeldung, Beurlaubung, Fahrt, Befreiung) sind vorbelegt | Muss | 1 |
| FA-503 | Offline-Erfassung auf Mobilgeräten mit späterem Abgleich und Konfliktbehandlung | Muss | 1 |
| FA-504 | Thema, Hausaufgabe, Material, Bemerkung je Stunde; Hausaufgaben erscheinen im Schülerportal | Muss | 1 |
| FA-505 | Regel „nicht entschuldigt fehlend bis Stunde X“ → automatische Nachfrage an Eltern bzw. Aufgabe fürs Sekretariat | Muss | 1 |
| FA-506 | Entschuldigungsverfahren mit Fristen und Attestpflicht nach Schulregel; Fehlstunden und Fehltage, entschuldigt/unentschuldigt | Muss | 1 |
| FA-507 | Auswertung von Fehlzeitmustern mit Hinweis an Klassenleitung (keine automatischen Maßnahmen) | Soll | 2 |
| FA-508 | Vermerke, Erziehungs- und Ordnungsmaßnahmen mit Verfahrensschritten und Fristen ⚑ prüfen | Soll | 2 |
| FA-509 | Klassenbuchkontrolle: fehlende Einträge, Abzeichnung durch Klassenleitung, Prüfansicht für Schulleitung | Muss | 1 |
| FA-510 | Ganztags-/OGS-Anwesenheit mit Abholzeiten, Abholberechtigten und Ausnahmen (Kind geht heute allein) | Soll | 2 (vorgezogen für den Grundschulpilot; Rechtsanspruch auf Ganztag in der Grundschule ab 2026/27 ⚑ prüfen) |
| FA-511 | Hausaufgaben mit geschätztem Zeitaufwand und Frist; Schüler/innen haken ab; Lehrkräfte sehen die Belastung der Lerngruppe je Tag, bevor sie eine neue Aufgabe stellen | Soll | 2 |
| FA-512 | **Langzeitaufgaben** über Wochen oder ein Halbjahr (z. B. „bis zu den Ferien 10 Bücher bei Antolin“, Lesetagebuch, Projekt) mit Zwischenständen, Fortschrittsanzeige für Schüler/innen, Eltern und Lehrkraft, Erinnerungen und Übernahme in Notenbuch oder Zeugnisbemerkung | Soll | 2 |
