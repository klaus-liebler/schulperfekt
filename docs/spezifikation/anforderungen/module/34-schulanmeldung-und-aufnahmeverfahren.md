# Modul 34 – Schulanmeldung und Aufnahmeverfahren ★

Modul 34 der [Anforderungen](../README.md). Anwendungsfälle (UC-34nn) und funktionale Anforderungen (FA-34nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-3401 | Aufnahmeverfahren planen: Anmeldezeitraum, Termine, Zügigkeit und Plätze je Klasse/Profil, erwartete Wiederholer, Aufnahmekriterien nach Landesrecht und Schulbeschluss | Schulleitung | Anmeldung öffnen, Infoabend verknüpfen | 1 |
| UC-3402 | Eltern melden ihr Kind an (online vorbereitet, Termin im Sekretariat), mit Profil-/Zweigwunsch, Religion/Ethik, Freundeswünschen, Nachweisen | Eltern / Sekretariat | Eingangsbestätigung | 1 |
| UC-3403 | Anmeldestand verfolgen (Anmeldungen je Profil, Plätze, erwartete Wiederholer, Geschwisterkinder, Prognose Überhang) | Schulleitung | Aufnahmeentscheidung vorbereiten | 1 |
| UC-3404 | Bei Anmeldeüberhang Aufnahmekriterien in festgelegter Reihenfolge anwenden (z. B. Geschwister, Schulweg, ausgewogenes Geschlechterverhältnis, Losverfahren ⚑ prüfen), Ergebnis mit Begründung je Kind | Schulleitung | Losverfahren durchführen | 1 |
| UC-3405 | Losverfahren nachprüfbar durchführen (Zeugen, Zufallswert, Protokoll) | Schulleitung | Bescheide erzeugen | 1 |
| UC-3406 | Aufnahme- und Ablehnungsbescheide mit Rechtsbehelfsbelehrung versenden, Nachrückliste führen, abgelehnte Anmeldungen an Zweitwunschschule weiterleiten (Träger, FA-1805) | Sekretariat | Nachrückangebot bei Absage | 1 |
| UC-3407 | Aufgenommene Kinder in den Schuljahreswechsel-Assistenten übernehmen (Import Schritt 1, Klassenbildung Schritt 4) | Sekretariat | Trockenlauf | 1 |

## Funktionale Anforderungen



Landesrecht im Landesprofil (Pilot NRW Grundschule: Anmeldung nach AO-GS mit Aufnahmekriterien bei Überhang, Schuleingangsuntersuchung und Zurückstellung ⚑ prüfen; weiterführende Schulen mit Anmeldeüberhang nach SchulG und APO-SI ⚑ prüfen; BW: Einschulung im Schulbezirk ⚑ prüfen). Ergänzt UC-201, FA-206 und den Schuljahreswechsel (FA-217 ff.).

| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-3401 | Planung je Aufnahmejahrgang: Anmeldezeitraum, Termine (mit Terminbuchung für Anmeldegespräche), Zügigkeit, Plätze je Klasse und Profil/Zweig, Kapazitätsvorgaben des Trägers | Muss | 1 |
| FA-3402 | Anmeldung mit allen Angaben für Aufnahme und Klassenbildung: Profilwunsch mit Priorität, Religion/Ethik, Freundeswünsche (FA-226), Geschwister an der Schule (aus Familienmodell), Schulweg (Geokodierung), Nachweise; Erst-/Zweitwunsch, wo das Land es vorsieht | Muss | 1 |
| FA-3403 | Freie Plätze = Kapazität minus erwartete Wiederholer und Rückkehrer; erwartete Wiederholer aus Versetzungsgefährdungen (FA-607) und Konferenzbeschlüssen, als Prognose mit Bandbreite | Muss | 1 |
| FA-3404 | Anmeldeüberhang: Aufnahmekriterien als geordnete, konfigurierbare Regelkette des Landesprofils und Schulbeschlusses; je Kind wird nachvollziehbar gezeigt, welches Kriterium entschieden hat | Muss | 1 |
| FA-3405 | Losverfahren nachprüfbar: dokumentierter Zufallswert (z. B. öffentlich gezogener Startwert), Zeugen, Protokoll, reproduzierbares Ergebnis; kein Losen ohne Protokoll | Muss | 1 |
| FA-3406 | Ganzer Ablauf als Trockenlauf möglich (FA-220-Muster): Aufnahmeentscheidung simulieren, Kriterien und Kapazitäten variieren, Ergebnis vergleichen, erst dann verbindlich festlegen | Muss | 1 |
| FA-3407 | Bescheide (Aufnahme, Ablehnung mit Rechtsbehelfsbelehrung) mit Bestätigungsregel (FA-812), Nachrückliste mit Fristen, automatische Nachrückangebote bei Absagen | Muss | 1 |
| FA-3408 | Übergabe abgelehnter Anmeldungen an Zweitwunschschule bzw. Schulträger, Erkennen von Mehrfachanmeldungen über die Installation hinweg (FA-1805) | Soll | 2 |
| FA-3409 | Aufgenommene Kinder gehen ohne Neuerfassung in den Schuljahreswechsel-Assistenten (FA-217/218) und die Klassenbildung (FA-219, FA-226 bis FA-229) | Muss | 1 |
| FA-3410 | Statistik des Aufnahmeverfahrens (Anmeldungen, Aufnahmen, Ablehnungen je Kriterium, Herkunftsschulen) für Schulträger und Schulentwicklungsplanung, nur aggregiert | Soll | 2 |
