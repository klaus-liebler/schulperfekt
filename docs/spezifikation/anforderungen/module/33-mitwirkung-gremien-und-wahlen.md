# Modul 33 – Mitwirkung, Gremien und Wahlen ★

Modul 33 der [Anforderungen](../README.md). Anwendungsfälle (UC-33nn) und funktionale Anforderungen (FA-33nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-3301 | Klassensprecherwahl vorbereiten und durchführen (Kandidaturen, geheime Wahl in der Klasse digital oder mit Stimmzetteln, Auszählung, Stichwahl), Ergebnis und Protokoll speichern | Klassenleitung / Schüler/innen | Gewählte in den Schülerrat übernehmen | 2 |
| UC-3302 | Schülerrat, Schülersprecher/in und SV-Lehrkräfte wählen; SV-Ämter mit Amtszeit führen | SV / Schulleitung | Gremium im Messenger anlegen | 3 |
| UC-3303 | Ersten Klassenpflegschaftsabend einladen (Frist), Vorsitz und Stellvertretung wählen, Protokoll | Klassenleitung / Eltern | Vertreter/innen in die Schulpflegschaft übernehmen | 2 |
| UC-3304 | Schulpflegschaft konstituieren, Vertreter/innen für Schulkonferenz und Fachkonferenzen wählen | Schulpflegschaft / Schulleitung | Gremien und Verteiler aktualisieren | 3 |
| UC-3305 | Elternvertretung schreibt an die Eltern der Klasse über das System, ohne Adressen zu sehen; Antworten gehen an die Vertretung | Elternvertretung | Umfrage oder Termin anhängen | 2 |
| UC-3306 | Schulkonferenz/Gremiensitzung: Einladung mit Frist, Beschlussfähigkeit prüfen, Abstimmungen erfassen, Beschlüsse veröffentlichen | Schulleitung / Gremium | Beschluss als Aufgabe verteilen | 3 |
| UC-3307 | Amtszeiten laufen zum Schuljahresende aus; Neuwahlen werden zum neuen Schuljahr automatisch vorbereitet | System | Wahlen terminieren | 3 |

## Umsetzungsstand (23.11.2026, Fahrplan I9)

| Anforderung | Stand |
| --- | --- |
| FA-3301 (Teil), FA-3302, FA-3303, FA-3305, FA-3306 | Seite „Gremien und Wahlen“: Klassenpflegschaft je Klasse und Schuljahr; Wahlberechtigte und Wählbare aus dem Familienmodell abgeleitet (je Kind eine Stimme ⚑ prüfen). Präsenzwahl mit Erfassung: Plausibilität der Stimmen, einfache Mehrheit, Gleichstand → Stichwahl, Annahme nötig ⚑ Wahlordnung prüfen; Wahlprotokoll als versiegeltes Dokument. Gewählte erhalten für die Amtszeit die abgeleitete Rolle „Gremienamt“ und schreiben über SchulPerfekt an die Eltern der Klasse, ohne Adressen zu sehen |
| FA-3307 | (24.11.2026) Sitzungen und Beschlüsse über die Seite „Konferenzen und Sitzungen“ (Modul 9, FA-902): Sitzungen der Klassenpflegschaft, Schulpflegschaft und Schulkonferenz sind mit dem Gremium verknüpft; Teilnehmende, Einladung, Beschlussfähigkeit, Protokoll und Beschlussverfolgung wie dort |
| FA-3308 | (24.11.2026) Jahresübersicht auf der Seite „Gremien und Wahlen“ (Schulleitung, Sekretariat): je Klasse Vorsitz und Stellvertretung der Klassenpflegschaft im laufenden Schuljahr mit Inhaber oder „offen“; überfällig nach der Wahlfrist (42 Tage nach Schuljahresbeginn ⚑ Landesprofil); ein Klick öffnet die Klasse |
| FA-3310 | (24.11.2026) Auf „Gremien und Wahlen“: „Amt direkt zuweisen (Akklamation)“ mit fehlertoleranter Suche unter den Sorgeberechtigten der Klasse und optionaler Bemerkung; es entsteht eine Wahl mit Kennzeichen „per Akklamation“ und ein kurzes versiegeltes Protokoll, das bisherige Amt endet. Beim Erfassen einer Wahl wählbar „Ergebnis gleich als Amt übernehmen“ (Standard); sonst steht das Ergebnis als „noch nicht übernommen“ da und wird per Klick „Ergebnis übernehmen“ zum Amt. Ämterliste zeigt „per Akklamation“ |
| offen | Zusammensetzung von Schulpflegschaft, Schulkonferenz und Schülerrat (FA-3301), digitale geheime Wahl (FA-3304 ⚑ rechtlich prüfen), Klassensprecherwahlen in der Übersicht, SV-Arbeit (FA-3309) |

## Funktionale Anforderungen



Rechtsgrundlage im Landesprofil (NRW: SchulG §§ 62 ff., Mitwirkung ⚑ prüfen). Ergänzt FA-905 und FA-2302.

| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-3301 | Gremien und Ämter aus dem Landesprofil (Klassensprecher/in und Stellvertretung, Schülerrat, Schülersprecher/in, SV-Lehrkraft, Klassenpflegschaft mit Vorsitz, Schulpflegschaft, Schulkonferenz, Fachkonferenzen mit Eltern-/Schülervertretung, Lehrerkonferenz) als zeitlich gültige Rollen mit Amtszeit | Muss | 2 |
| FA-3302 | Wahlberechtigung und Wählbarkeit werden aus Klassenzugehörigkeit, Rollen und Familienmodell abgeleitet (z. B. Stimmrecht der Eltern je Kind nach Landesregel ⚑ prüfen), nicht manuell gepflegt | Muss | 2 |
| FA-3303 | Wahlverfahren: Kandidaturen, Wahlgang offen oder geheim, digital (anonyme Stimmabgabe, je Berechtigung genau eine Stimme) oder mit Papier und anschließender Erfassung, Mehrheitsregel und Stichwahl, Wahlprotokoll mit Zeitpunkt, Beteiligung und Ergebnis | Muss | 2 |
| FA-3304 | Digitale geheime Wahl technisch getrennt: Stimmberechtigung und Stimme werden getrennt gespeichert, kein Rückschluss auf die Stimme möglich; nur wo rechtlich zulässig, sonst Präsenzwahl mit Erfassung | Soll | 3 |
| FA-3305 | Gewählte erhalten automatisch Gremienrolle, Gremiengruppe im Messenger, Zugriff auf Gremienunterlagen und Verteiler; Ende der Amtszeit entzieht diese Rechte | Muss | 2 |
| FA-3306 | **Kommunikation der Vertreter/innen ohne Adresspreisgabe:** Klassenpflegschaftsvorsitz und Klassensprecher/innen schreiben über das System an ihre Gruppe; Kontaktdaten sehen sie nur mit Einwilligung der jeweiligen Familie | Muss | 2 |
| FA-3307 | Sitzungen nach Gremienregeln: Einladungsfrist, Tagesordnung, Beschlussfähigkeit, Stimmverhältnis, Protokoll, Beschlussverfolgung (nutzt FA-902) | Soll | 3 |
| FA-3308 | Jahresübersicht: welche Wahlen und konstituierenden Sitzungen im neuen Schuljahr fällig sind, mit Fristen, Vorlagen und Erinnerungen; erscheint in „Was als Nächstes?“ der Klassenleitungen | Soll | 2 |
| FA-3309 | SV-Arbeit: Anträge an Schulleitung/Schulkonferenz, SV-Budget mit Kassenbuch (FA-1611), Aktionen als Veranstaltungsprojekt (FA-906) | Soll | 3 |
| FA-3310 | **Wahl im System ist kein Muss (Klaus, 24.11.2026, gilt für alle Softwarepakete):** Ämter können direkt zugewiesen werden (z. B. per Akklamation in der Versammlung), festgehalten mit Datum, Person, Kennzeichen „per Akklamation“ und Protokoll. Wird eine Wahl erfasst, lässt sich ihr Ergebnis per Klick als Amt übernehmen (auch nachträglich) | Muss | 2 |
