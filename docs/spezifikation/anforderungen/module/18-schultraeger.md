# Modul 18 – Schulträger

Modul 18 der [Anforderungen](../README.md). Anwendungsfälle (UC-18nn) und funktionale Anforderungen (FA-18nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-1801 | Mehrere Schulen in einer Installation betreiben (Mandanten), zentrale Systemverwaltung | Träger-IT | Schule anlegen, Vorlage übernehmen | 4 |
| UC-1802 | Schülerzahlen und Prognosen für die Schulentwicklungsplanung (aggregiert) | Schulträger | Bericht exportieren | 4 |
| UC-1803 | Gebäudemängel aller Schulen bündeln, Aufträge vergeben, Kosten verfolgen | Gebäudemanagement | Schule informieren | 4 |
| UC-1804 | Schülerbeförderung / Schülerfahrkarten: Anspruch prüfen, Ticket beantragen ⚑ prüfen | Sekretariat / Schulträger | Ticketliste an Verkehrsbetrieb | 4 |
| UC-1805 | Anmeldeverfahren für weiterführende Schulen bzw. Grundschulen koordinieren (Mehrfachanmeldungen erkennen) | Schulträger | Zu- und Absagen versenden | 4 |
| UC-1806 | OGS-Plätze und Betreuungsverträge verwalten, Elternbeiträge abrechnen | Schulträger / OGS-Träger | Beitragsbescheid erzeugen | 4 |

## Umsetzungsstand (23.11.2026, Phase 4)

| Anforderung | Stand |
| --- | --- |
| FA-1801 | Mandantentrennung mit Row-Level Security (Fahrplan I6); Rolle „Schulträger“ je Schule vergeben, das Portal arbeitet je Schule mit deren Mandantenbindung |
| FA-1802, UC-1802 | Seite „Schulträger“: je Schule Schülerzahlen je Jahrgang (Geschlecht, Ganztag), Klassen, offene und dringende Mängel, überfällige Prüfungen – nur Zahlen bzw. Gebäudedaten, Namen von Kindern nie (Rechte: Statistik lesen, Gebäude pflegen) |
| UC-1803 | Mängel aller betreuten Schulen gebündelt ohne meldende Person; der Träger setzt „Auftrag vergeben“ bzw. „erledigt“, die Schule sieht es sofort |
| FA-1803 (Teil) | Prognose für bis zu acht Schuljahre: Aufrücken, Einschulung aus den Anmeldungen des letzten Verfahrens bzw. dem Mittel, Züge über den Richtwert 25 ⚑; Übergangsquoten und Einwohnerdaten offen |
| offen | Schülerbeförderung (FA-1804), koordiniertes Anmeldeverfahren (FA-1805), OGS-Beiträge (FA-1806), Kostenverfolgung je Auftrag, Schule anlegen aus Vorlage (UC-1801) |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-1801 | Mandantenfähigkeit: viele Schulen in einer Installation, strikte Datentrennung, gemeinsame Konfigurationsvorlagen | Muss | 4 (Datenmodell ab 0) |
| FA-1802 | Trägerportal nur mit aggregierten oder ausdrücklich für den Träger bestimmten Daten (Schülerzahlen, Gebäude, Beförderung, OGS) | Muss | 4 |
| FA-1803 | Schülerzahlprognose aus Jahrgangsstärken, Übergangsquoten und Einwohnerdaten (Import) | Kann | 4 |
| FA-1804 | Schülerbeförderung: Anspruchsprüfung nach Satzung (Entfernung über Geokodierung), Ticketbestellung | Kann | 4 |
| FA-1805 | Koordiniertes Anmeldeverfahren über Schulen hinweg (Erst-/Zweitwunsch, Kapazitäten, Mehrfachanmeldungen) | Kann | 4 |
| FA-1806 | OGS-/Betreuungsverträge und einkommensabhängige Beiträge (Satzung) | Kann | 4 |
