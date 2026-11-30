# Modul 14 – Lernen, Dateien und Zusammenarbeit

Modul 14 der [Anforderungen](../README.md). Anwendungsfälle (UC-14nn) und funktionale Anforderungen (FA-14nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-1401 | Dateien in persönlichen, Gruppen- und Klassenordnern ablegen und teilen | alle | Freigabe-Link mit Ablauf | 4 |
| UC-1402 | Aufgabe mit Abgabe stellen, Abgaben einsammeln, Rückmeldung geben | Lehrkraft | Bewertung in Noten übernehmen | 3 |
| UC-1403 | Schul-E-Mail-Adresse und Postfach (eigen oder angebunden) | Lehrkräfte / Schüler/innen | Weiterleitungsregeln | 4 |
| UC-1404 | Videokonferenz aus Kurs oder Gespräch starten (BigBlueButton/Jitsi angebunden) | Lehrkraft | Aufzeichnung datensparsam verwerfen | 4 |
| UC-1405 | Klausurmodus für Geräte (eingeschränkter Zugriff während einer Prüfung) | Lehrkraft | Modus automatisch zum Ende beenden | 4 |
| UC-1406 | Lernplattform (Moodle u. a.) mit Kursen und Mitgliedern automatisch versorgen | System | Mitglieder bei Kurswechsel aktualisieren | 3 |
| UC-1407 | Audience-Response-Runde starten: Lehrkraft zeigt QR-Code, Schüler/innen treten ohne Anmeldung anonym bei und antworten | Lehrkraft | Ergebnis speichern oder verwerfen | 2 |
| UC-1408 | Gemeinsam an einem Text schreiben (Gruppenarbeit, Protokoll) in Echtzeit mit Versionen | Schüler/innen / Lehrkraft | Ergebnis als Abgabe einreichen | 3 |
| UC-1409 | Kollaboratives Whiteboard im Unterricht oder für Gruppen, auf dem Smartboard präsentieren | Lehrkraft / Schüler/innen | als PDF ins Kursmaterial | 3 |
| UC-1410 | Externe Lern-App aus dem Katalog für einen Kurs freischalten (ein Login, Kursmitglieder übernommen) | Lehrkraft | App auf Kursgeräte verteilen | 3 |
| UC-1411 | Jahresplanung/Curriculum je Fach und Jahrgang pflegen und mit Klassenbuch abgleichen | Fachschaft / Lehrkraft | Abweichungen sehen | 3 |
| UC-1412 | Lern-App wie Anton oder Antolin für eine Klasse einrichten: Schülerkonten und Klassen werden automatisch angelegt bzw. abgeglichen, Zugänge verteilt (QR-Code, SSO) | Lehrkraft | Aufgabe in der App stellen | 2 |
| UC-1413 | Im Unterricht oder als Hausaufgabe eine Übung/ein Buch in der Lern-App zuweisen; die Aufgabe erscheint im Klassenbuch und Schülerportal | Lehrkraft | Fortschritt verfolgen | 2 |
| UC-1414 | Fortschritt aus der Lern-App (bearbeitet, Punkte, gelesene Bücher) in SchulPerfekt sehen, ohne jede App einzeln zu öffnen | Lehrkraft / Eltern | Langzeitaufgabe abschließen | 3 |

## Umsetzungsstand (23.11.2026, Fahrplan I9 und Phase 4)

| Anforderung | Stand |
| --- | --- |
| FA-1401, UC-1401 | Seite „Dateien“: persönlicher Ordner (nur die Person), Ordner je Lerngruppe (entsteht, wenn eine Lehrkraft der Gruppe die Ablage öffnet; Lehrkräfte schreiben, Mitglieder lesen), Gruppenordner (Mitglieder); Unterordner, Versionen (gleicher Name = neue Version), Papierkorb (30 Tage ⚑), Freigabelinks mit Ablauf bis 30 Tage (nur Prüfwert gespeichert, Widerruf, Löschen widerruft), Kontingent persönlicher Dateien 2 GB Beschäftigte bzw. 500 MB sonst ⚑. Inhalte je Schule dedupliziert in der Datenbank (damit in jeder Sicherung). Nextcloud-Anbindung, endgültiges Löschen nach Frist und Ordner in der App offen |
| FA-1403 | Mailkonten der Beschäftigten werden aus den Schulkonten abgeleitet (Benutzername@Maildomäne, nichts kopiert); der Mailserver gleicht über `/api/mail/konten` mit Schlüssel ab, CSV-Export auf der Seite „Betrieb“. Postfächer für Schülerinnen und Schüler und Weiterleitungsregeln offen |
| FA-1404, UC-1404 | Seite „Videoräume“: fester, zufälliger Jitsi-Raum je Lerngruppe; Lehrkräfte der Gruppe moderieren, Mitglieder und ihre Eltern treten bei; mit App-Kennung und Geheimnis Zugang per Token (JWT, HS256, 4 Stunden, ohne E-Mail-Adresse); gespeichert wird nur, wer eröffnet hat. Ohne Anbindung erklärt gesperrt. BigBlueButton und Videoraum je Gespräch offen |
| UC-1412 (Teil) | Seite „Lern-Apps“: Katalog der Schule; Freigabe durch Systemverwaltung bzw. Schulleitung mit Vertrag zur Auftragsverarbeitung, Altersgrenze und Erlaubnis für Vornamen; Freischaltung je Lerngruppe; Klassenliste als CSV mit einem Pseudonym je App (keine Verknüpfung über Anbieter hinweg), Vorname nur mit Erlaubnis, jeder Export im Protokoll |
| FA-1407, FA-1421 bis FA-1426 | **Podium** (Audience Response von Klaus Liebler, MIT, tief integriert; Herkunft in `podium/HERKUNFT.md`): Seite „Podium (Quiz)“ mit Quizzen der Lehrkraft (normalisiert in der Hauptdatenbank, im Kollegium teilbar, Import und Export im Podium-JSON, ein gespieltes Quiz wird nur kopiert), Start aus der Klassenbuchstunde („Podium starten“) für eine Lerngruppe, in der die Person unterrichtet. Leinwand (three.js-Welten, Musik CC0) und Handy-Ansicht sowie der SignalR-Ablauf sind aus Podium übernommen (`/podium`, Hub `/podium/hub`). **Mit Konto**: nur Kinder der Lerngruppe treten mit ihrem Konto bei (Leinwand zeigt Vorname und Initial und wer noch fehlt), Schul-Tablets öffnen die Runde per Gerätebefehl „Adresse öffnen“, die Schüler-App zeigt „Jetzt mitmachen“; Ergebnis je Kind gespeichert, Auswertung mit Punkten und Notenvorschlag (Prozentskala ⚑), Übernahme als Lernzielkontrolle ins Notenbuch durch die Lehrkraft (Fehlende ohne Note). **Mit Spitzname**: Beitritt per QR/PIN wie in Podium, gespeichert nur anonym je Frage, keine Benotung. Live-Fragen (Auswahl, Zahl, Text) immer anonym. Keine Google-Schriften, keine Anfragen an Dritte. Seit 24.11.2026 (Podium-Stand `bec9f00`): Fragetypen Schätzfrage und Reihenfolge, Erklärung und Notizen je Frage, Markdown mit Bildern (Tabelle `Quizbild`, Inhalt in `Dateiinhalt`), Fernbedienung, Fragenauswahl beim Start und Überspringen (FA-1435 bis FA-1438). Skala und Wortwolke als eigene Fragetypen offen |
| FA-1413 (Teil), FA-1427 bis FA-1430 | **Werkzeug-Rahmen** (Seite „Werkzeuge“, Start aus der Stunde, Schüler-App „Werkzeuge“): Einbindung je App im Katalog (Link, LTI 1.3, GeoGebra, H5P, Zeichenfläche/Excalidraw); gehostete Werkzeuge brauchen nur die Freigabe, externe zusätzlich den AV-Vertrag. Stand des Kindes als Datei in „Meine Dateien/Werkzeuge“ (jede Speicherung eine Version), Abgaben je Kind für die Lehrkraft, H5P-Punkte aus xAPI. LTI-1.3-Plattform mit Anmeldestart, `/lti/auth` (GET/POST, form_post), JWKS `/lti/jwks/{schule}`, Pseudonym je App, Start im Protokoll. Excalidraw und H5P-Abspieler (h5p-standalone) sind gebaut eingecheckt (Quelle `werkzeugseiten/`), Schriften lokal, keine Anfragen an Dritte; GeoGebra-Bundle per Konfiguration `Werkzeuge:GeoGebraOrdner` (nicht im Repository, Lizenz ⚑). LTI Deep Linking und Notenrückgabe (AGS) offen |
| offen | Direkte Anbindung der Anbieter (SSO, automatischer Abgleich) ⚑, Zuweisung von Übungen (UC-1413), Fortschritt aus den Apps (UC-1414) |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-1401 | Dateiablage persönlich/Gruppe mit Quoten, Versionen, Freigabelinks; alternativ Anbindung von Nextcloud über SSO und Gruppensync | Soll | 4 |
| FA-1402 | Aufgaben mit Abgabe, Fristen, Rückmeldung und Übernahme in Noten | Soll | 3 |
| FA-1403 | E-Mail: eigene Postfächer oder Anbindung eines Mailservers mit automatischer Kontenpflege | Kann | 4 |
| FA-1404 | Videokonferenz per Anbindung (BigBlueButton, Jitsi) mit SSO und Raum je Kurs | Soll | 4 |
| FA-1405 | Lernplattform-Provisionierung (Moodle u. a.) aus Kursen und Mitgliedschaften | Soll | 3 |
| FA-1406 | Klausurmodus für verwaltete Geräte über MDM-Profile | Kann | 4 |
| FA-1407 | **Audience Response:** Lehrkraft (angemeldet) startet eine Runde; Schüler/innen treten per QR-Code oder Kurzcode **ohne Konto anonym** bei; Fragetypen Auswahl, Mehrfachauswahl, Skala, Freitext, Wortwolke, Quiz mit Punkten; Live-Ergebnis auf dem Smartboard | Muss | 2 |
| FA-1408 | Audience Response datensparsam: keine Personendaten, keine Geräte-IDs, Freitexte vor Anzeige moderierbar, Runde nach Ende löschbar oder anonym als Material speicherbar; optional pseudonymer Modus mit Konto für Lernstandsauswertung | Muss | 2 |
| FA-1409 | **Kollaborativer Editor:** Echtzeit-Mitschreiben mit Farbe je Person, Kommentaren, Versionen, Export; als eigene Komponente oder Anbindung (z. B. Etherpad, Collabora/OnlyOffice) über SSO und Gruppensync | Soll | 3 |
| FA-1410 | **Kollaboratives Whiteboard:** unendliche Fläche, Stifte, Formen, Haftnotizen, Bilder/PDF hinterlegen, Rechte je Person (zeichnen, nur ansehen), Präsentation auf Smartboard, Export als PDF | Soll | 3 |
| FA-1411 | Unterrichts-Apps kennen den Kurskontext (Mitglieder, Stunde, Lehrkraft); Ergebnisse lassen sich als Material, Abgabe oder Klassenbucheintrag übernehmen | Soll | 3 |
| FA-1412 | Lehrkraft kann Schreib-/Zeichenrechte einzelner Teilnehmender jederzeit entziehen, Inhalte entfernen; Moderationsprotokoll | Muss | 3 |
| FA-1413 | App-Katalog für externe Unterrichtsanwendungen mit SSO (OIDC), LTI 1.3 und Kursprovisionierung; Freigabe je App durch Systemverwaltung/Datenschutz mit AVV-Status | Soll | 3 |
| FA-1414 | Schnellumfrage und Exit-Ticket direkt aus der Klassenbuchstunde | Kann | 3 |
| FA-1415 | Curriculum/Jahresplanung je Fach und Jahrgang mit Abgleich gegen die dokumentierten Stundenthemen | Kann | 3 |
| FA-1416 | Foren mit Moderation und Leserechten je Bereich | Kann | 4 |
| FA-1417 | **Lern-App-Anbindung** (z. B. Anton, Antolin, Bettermarks, Sofatutor; Katalog nach FA-1413) über einen Adapter je Anbieter: Provisionierung von Klassen und Schülerkonten (z. B. OneRoster, CSV-Export, Anbieter-API, SSO über OIDC/Bildungslogin ⚑ je Anbieter prüfen), Lizenzzuordnung, Abgleich bei Klassenwechsel und Abgang | Soll | 2 |
| FA-1418 | Aufgaben aus SchulPerfekt in der Lern-App anlegen (wo die App es erlaubt) oder als verlinkte Aufgabe mit Frist; sie erscheinen in Klassenbuch, Hausaufgabenübersicht und Belastungsanzeige (FA-511) | Soll | 2 |
| FA-1419 | Fortschrittsrückmeldung aus der App (Status, Anzahl, Punkte) in die Aufgabe bzw. Langzeitaufgabe (FA-512); fehlt eine Schnittstelle, Erfassung per Abhaken oder Import | Kann | 3 |
| FA-1420 | Datensparsamkeit: an Lern-Apps nur Pseudonym oder Vorname + Klassenkürzel, wenn die App das erlaubt; Weitergabe nur bei AVV und Freigabe (FA-1413) | Muss | 2 |
| FA-1421 | Quiz-Wertung wie Podium: nur exakt Richtiges zählt (Auswahl genau getroffen, Reihenfolge vollständig richtig, Schätzung innerhalb der Toleranz – FA-1435), Punkte fallen über die Antwortzeit von 1000 auf 500, Serienbonus, Punktefaktor je Frage; aus den gespeicherten Antworten jederzeit neu berechenbar | Muss | 2 |
| FA-1422 | Runde aus der Stunde für die Lerngruppe starten; Teilnahmeart „mit Konto“ (Pflichtteilnahme, Realnamen) oder „Spitzname per QR/PIN“ (anonym) wählt die Lehrkraft | Muss | 2 |
| FA-1423 | Ergebnisse einer Runde normalisiert speichern: mit Konto je Kind, mit Spitzname ohne Person; Live-Fragen immer anonym; auch abgebrochene Runden | Muss | 2 |
| FA-1424 | Auswertung je Frage (anonym) und bei Teilnahme mit Konto je Kind mit Notenvorschlag; sieht die Lehrkraft der Runde bzw. wer Leistungen der Lerngruppe lesen darf | Muss | 2 |
| FA-1425 | Übernahme einer Runde mit Konto als Lernzielkontrolle ins Notenbuch (Vorschlag, die Lehrkraft entscheidet); Abwesende und Kinder ohne Gerät erhalten keine Note (NFA-21) | Soll | 2 |
| FA-1426 | Beitritt ohne Abtippen: Schul-Tablets der Lerngruppe öffnen die Runde selbst, Schüler-App zeigt laufende Runden der eigenen Lerngruppe | Soll | 2 |
| FA-1427 | **Werkzeug-Rahmen:** Lehrkraft setzt ein freigegebenes Werkzeug aus der Stunde für ihre Lerngruppe ein (Titel, Auftrag, Vorlage); Kinder öffnen es mit ihrem Konto; gehostete Werkzeuge (GeoGebra, H5P, Excalidraw) übermitteln nichts an Dritte | Soll | 2 |
| FA-1428 | Stand jedes Kindes wird in seinem persönlichen Ordner gespeichert (Versionen), bei H5P mit Punkten (xAPI); die Lehrkraft sieht die Abgaben ihrer Lerngruppe | Soll | 2 |
| FA-1429 | **LTI 1.3** als Standardweg für externe Werkzeuge: SchulPerfekt ist Plattform (OIDC-Start, signiertes id_token RS256, JWKS je Schule), übermittelt nur ein Pseudonym je App, Rolle und Lerngruppe als Pseudonym, Vorname nur mit Freigabe; nur mit Vertrag zur Auftragsverarbeitung; jeder Start im Protokoll | Soll | 2 |
| FA-1430 | GeoGebra selbst gehostet (Bundle der Schule, Lizenz ⚑ klären); ohne Bundle erklärt gesperrt | Kann | 2 |
| FA-1431 | **Unterrichts-Apps als ein Rahmen** (Klaus, 24.11.2026, [FK-15](../../fachkonzepte/15-unterrichts-apps.md)): ein Navigationspunkt „Unterrichts-Apps“ mit eingebauten (Podium, GeoGebra, H5P, Zeichenfläche) und angebundenen Apps (LTI 1.3, Link); keine einzelne App als eigener Bereich | Muss | 1 |
| FA-1432 | Art einer App (eingebaut/angebunden) ergibt sich aus der Einbindung; jede App-Karte nennt, wohin Daten gehen (bleiben in der Schule / Pseudonym / Vorname und Klasse) | Muss | 1 |
| FA-1433 | Eingebaute Apps brauchen keine Freigabe nach Auftragsverarbeitung (keine Daten an Dritte), angebundene nur mit Freigabe der Schule (FA-1413) | Muss | 1 |
| FA-1434 | App-Katalog, Quiz und Werkzeuge bleiben als Unterseiten der Unterrichts-Apps erreichbar und über die Alles-Suche auffindbar | Muss | 1 |
| FA-1435 | Podium-Fragetypen wie in Podium: **Auswahl** (auch Wahr/Falsch), **Schätzfrage** (Zahl, richtig innerhalb einer Toleranz; Leinwand zeigt richtigen Wert, Median, Mittelwert und die drei besten Schätzungen) und **Reihenfolge** (2 bis 6 Elemente, gemischt angezeigt, richtig nur vollständig richtig sortiert); Import und Export im Podium-JSON verlustfrei (Klaus, 24.11.2026) | Soll | 2 |
| FA-1436 | Je Quizfrage optional eine **Erklärung**, die mit der Lösung auf Leinwand und Geräten erscheint, und **Notizen** der Lehrkraft, die nur die Fernbedienung zeigt; Frage- und Antworttexte als Markdown (Formeln, Code, Listen) mit **Bildern** (PNG, JPEG, GIF, WebP bis 5 MB; Inhalt in der Schuldatenbank, Abruf über einen nicht erratbaren Schlüssel, kein SVG) | Soll | 2 |
| FA-1437 | **Fernbedienung** der Leinwand auf dem Handy der Lehrkraft (`/podium/#/remote/<pin>`): nur nach Anmeldung und nur für die Lehrkraft, die die Runde gestartet hat (der QR-Code auf der Leinwand enthält keinen Schlüssel); zeigt Stand, Lösung, Notizen und nächste Frage, steuert weiter, überspringen, beenden, Blitzfragen, Sieger-Song und Ton | Soll | 2 |
| FA-1438 | Beim Start **nur ausgewählte Fragen** spielen; während der Runde eine Frage **überspringen** (bereits abgegebene Antworten verfallen, die Frage zählt weder für Punkte noch für die Auswertung) | Soll | 2 |
