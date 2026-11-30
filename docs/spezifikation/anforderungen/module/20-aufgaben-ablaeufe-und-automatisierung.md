# Modul 20 – Aufgaben, Abläufe und Automatisierung

Modul 20 der [Anforderungen](../README.md). Anwendungsfälle (UC-20nn) und funktionale Anforderungen (FA-20nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-2001 | Aufgaben aus Regeln entstehen lassen (fehlender Masernnachweis, Frist Unfallanzeige, fehlender Rücklauf) | System | Aufgabe im Korb der Gruppe | 0 |
| UC-2002 | Aufgabe übernehmen, delegieren, erledigen; Eskalation bei Fristüberschreitung | Sekretariat / Schulleitung | nächste Aufgabe | 0 |
| UC-2003 | Abwesenheitsvertretung für Aufgabenkörbe festlegen | alle Beschäftigten | Vertretung informieren | 1 |
| UC-2004 | „Heute automatisch erledigt“ ansehen und einzelne Automatik rückgängig machen | Sekretariat / Schulleitung | Protokolleintrag öffnen | 1 |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-2001 | Aufgabenkörbe je Gruppe und Person, Regeln erzeugen Aufgaben, Fristen, Eskalation, Vertretung | Muss | 0 |
| FA-2002 | Jede Automatik erzeugt einen Protokolleintrag; Startseite zeigt „Heute automatisch erledigt“ gruppiert, mit Rückgängig, wo möglich | Muss | 0 |
| FA-2003 | Zeitplaner für Nachtläufe (Abgleich, Fristen, Löschläufe, Erinnerungen) mit Lauf-Protokoll | Muss | 0 |
| FA-2004 | Konfigurierbare Abläufe ohne Programmierung (Genehmigungsketten: Beurlaubung, Fahrt, Fortbildung, Bestellung) | Soll | 2 |
| FA-2005 | Formular-Baukasten (Anträge, Abfragen) mit Zielgruppe, Bestätigungsregel und Übergabe in Aufgabenkörbe | Soll | 2 |
