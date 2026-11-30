# Modul 9 – Termine, Veranstaltungen und Fahrten

Modul 9 der [Anforderungen](../README.md). Anwendungsfälle (UC-9nn) und funktionale Anforderungen (FA-9nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-901 | Schulterminplan pflegen (Konferenzen, Elternabende, Projektwochen, Feste) mit Konfliktprüfung | Schulleitung | Räume buchen, Einladungen versenden | 2 |
| UC-902 | Konferenz einladen, Tagesordnung, Anwesenheit, Protokoll, Beschlüsse | Schulleitung / Gremium | Beschlüsse als Aufgaben verteilen | 3 |
| UC-903 | Ausflug/Wandertag anlegen: Teilnehmende, Begleitung, Einwilligungen, Kosten, Vertretung | Lehrkraft | Notfallmappe für die Fahrt erzeugen | 2 |
| UC-904 | Klassenfahrt planen und genehmigen lassen (Fahrtenprogramm, Kostenobergrenze, Reisekosten der Lehrkräfte ⚑ prüfen) | Lehrkraft / Schulleitung | Elternbrief mit Zahlungsaufforderung | 3 |
| UC-905 | Gremienwahlen (Klassenpflegschaft, SV) durchführen, auch digital (ausgeführt in Modul 33) | Klassenleitung / SV | Ergebnis veröffentlichen | 3 |
| UC-906 | Tag der offenen Tür, Anmeldetage organisieren (Termine, Helfer, Räume) | Schulleitung | Rüstaufträge an Hausmeister | 3 |
| UC-907 | Veranstaltung als Projekt planen (Schulfest, Theateraufführung, Abschlussfeier): Aufgaben, Zuständige, Fristen, Budget | Lehrkraft / Orga-Team | Helferliste veröffentlichen | 3 |
| UC-908 | Helferliste und Schichtplan: Eltern und Schüler/innen tragen sich ein (Kuchen, Aufbau, Kasse) | Eltern / Schüler/innen | Erinnerung am Vortag | 3 |
| UC-909 | Veranstaltungskasse führen (Eintritt, Verkauf, Ausgaben, Belegfotos) und abrechnen | Kassenverantwortliche | Abschluss an Schulleitung/Förderverein | 3 |
| UC-910 | Aus Vorlage wiederholen (Schulfest vom Vorjahr mit Aufgaben und Checklisten kopieren) | Orga-Team | Termine verschieben | 3 |

## Umsetzungsstand (23.11.2026, Fahrplan I9)

| Anforderung | Stand |
| --- | --- |
| FA-903, FA-910 (Teile) | Seite „Ausflüge und Veranstaltungen“: Klassenleitung plant mit Lerngruppe, Art, Ort, Kosten je Kind, Begleitung und Elternbrief; Konflikte (Klassenarbeit, unterrichtsfreie Tage, zweite Veranstaltung) werden genannt. Die Schulleitung genehmigt mit zweitem Faktor: Elternbrief mit Zusage/Absage geht mit dem Schulsiegel raus, die Begleitung wird als Abwesenheit „Fahrt“ an die Vertretungsplanung gemeldet. Teilnehmende sind im Klassenbuch „schulisch veranlasst“ erklärt; eine Absage beendet die Teilnahme, das Kind wird im Unterricht erwartet |
| FA-901 | (24.11.2026) Seite „Termine“: Schultermine mit Zielgruppe (ganze Schule, Kollegium, Eltern, Schülerinnen und Schüler, eine Klasse), Tag oder Zeitraum, Uhrzeit, Ort, „öffentlich“. Beim Anlegen nennt SchulPerfekt Konflikte (unterrichtsfreie Tage, Klassenarbeiten, Veranstaltungen, andere Termine derselben Zielgruppe), ohne zu verbieten. Der Kalender je Person zeigt Termine ihrer Zielgruppen, genehmigte Veranstaltungen ihrer Klassen bzw. Kinder und Sitzungen, zu denen sie eingeladen ist; das persönliche Kalenderabo enthält sie für 120 Tage. Löschen nach Rückfrage |
| FA-902 | (24.11.2026) Seite „Konferenzen und Sitzungen“: Art (Lehrerkonferenz, Dienstbesprechung, Schulkonferenz, Schulpflegschaft, Klassenpflegschaft, Fachkonferenz), Tagesordnung, Teilnehmende aus der Art (Lehrkräfte; alle Beschäftigten; Eltern der Klasse mit beratender Klassenleitung; Vorsitzende der Klassenpflegschaften) und ergänzbar. Einladung als Nachricht an Kollegium bzw. Klasse mit Hinweis bei unterschrittener Frist (7 Tage ⚑), Anwesenheit, Beschlussfähigkeit (mehr als die Hälfte der Stimmberechtigten anwesend ⚑), Beschlüsse mit Abstimmungsergebnis (nicht mehr Stimmen als Anwesende) und Umsetzung als Aufgabe mit Frist; „umgesetzt“ schließt die Aufgabe. Protokoll, Abschluss nur mit Protokoll |
| FA-903 (Mensa) | (24.11.2026) Die Genehmigung eines Ausflugs oder einer Klassenfahrt bestellt die Mensaessen der Teilnehmenden für diese Tage ab und schreibt sie gut (solange der Tag noch änderbar ist ⚑) |
| offen | Fahrtenkonzept und Reisekosten (FA-904), Veranstaltungsprojekte, Helferlisten, Budget, Vorlagen (FA-906 bis FA-909), Wirkung auf die Raumbuchung, Einladung von Gremien mit Eltern außerhalb der Klassenpflegschaft |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-901 | Schulterminkalender mit Zielgruppen, Konfliktprüfung (Klausuren, Fahrten, Ferien) und Abo | Muss | 2 |
| FA-902 | Konferenzen und Gremien: Einladung mit Frist, Tagesordnung, Anwesenheit, Protokoll, Beschlüsse, Beschlussverfolgung | Soll | 3 |
| FA-903 | Außerunterrichtliche Veranstaltungen mit Teilnehmenden, Begleitung, Einwilligungen, Kosten, Genehmigung und automatischer Wirkung auf Vertretung, Klassenbuch, Mensa, Raum | Muss | 2 |
| FA-904 | Klassenfahrten mit Fahrtenkonzept, Kostenobergrenze, Genehmigung und Reisekostenantrag der Lehrkräfte (Landesprofil ⚑ prüfen) | Soll | 3 |
| FA-905 | Digitale Wahlen für Gremien mit geheimer Stimmabgabe, wo rechtlich zulässig ⚑ prüfen | Kann | 3 |
| FA-906 | Veranstaltungsprojekt: Aufgaben mit Zuständigen (auch Eltern, Schüler/innen, Förderverein), Fristen, Abhängigkeiten, Checklisten und Status; Aufgaben erscheinen in den normalen Aufgabenkörben (Modul 20) | Soll | 3 |
| FA-907 | Helferlisten und Schichtpläne mit Selbsteintrag, Mindestbesetzung, Erinnerung und Gastzugang (FA-111) | Soll | 3 |
| FA-908 | Budget und Kassenbuch je Veranstaltung (Plan/Ist, Einnahmen, Ausgaben, Belegfoto), Übergabe des Ergebnisses an Förderverein oder Schulkonto | Soll | 3 |
| FA-909 | Vorlagen für wiederkehrende Veranstaltungen mit Aufgaben, Checklisten und relativen Fristen („Plakate 3 Wochen vorher“) | Soll | 3 |
| FA-910 | Veranstaltung wirkt auf Raumbuchung, Rüstauftrag, Vertretung, Klassenbuch und Elternbrief (Wirkungskette W6) | Muss | 3 |
| FA-911 | Veranstaltung als „öffentlich“ markieren: Sie erscheint nach der Genehmigung auf öffentlichen Monitoren unter „Demnächst“ (Lehrerzimmer zeigt alle genehmigten) | Soll | 3 |
