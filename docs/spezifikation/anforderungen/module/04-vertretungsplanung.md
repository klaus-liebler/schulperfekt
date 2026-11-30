# Modul 4 – Vertretungsplanung ★

Modul 4 der [Anforderungen](../README.md). Anwendungsfälle (UC-4nn) und funktionale Anforderungen (FA-4nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-401 | Lehrkraft meldet sich krank (App, auch vor 7 Uhr) oder Sekretariat trägt Abwesenheit ein | Lehrkraft / Sekretariat | Vertretungsvorschlag erzeugen | 1 |
| UC-402 | Planbare Abwesenheit melden (Fortbildung, Klassenfahrt, Prüfung, Elternzeit) mit Genehmigung | Lehrkraft / Schulleitung | Vertretung vorplanen | 1 |
| UC-403 | Eigene Restriktionen und Wünsche in natürlicher Sprache formulieren („dienstags erst ab der 3. Stunde, ungern Sport“) | Lehrkraft | übersetzte Regel prüfen und bestätigen | 1 |
| UC-404 | Vertretungsvorschlag für einen Tag oder Zeitraum erzeugen (KI und Regelwerk), mit Begründung je Entscheidung | Vertretungsplaner | prüfen, anpassen, freigeben | 1 |
| UC-405 | Vorschlag freigeben: Vertretungen, Raumtausch, Entfall, Aufgaben (EVA), Zusammenlegung | Schulleitung / Vertretungsplaner | Betroffene benachrichtigen, Anzeigen aktualisieren | 1 |
| UC-406 | Arbeitsaufträge der abwesenden Lehrkraft an die Vertretung bzw. Lerngruppe übergeben | Lehrkraft | Kenntnisnahme der Vertretung abwarten | 1 |
| UC-407 | Vertretungsplan anzeigen (Portal, App, Monitor im Foyer, digitale Raumschilder) | alle | eigene Änderungen hervorheben | 1 |
| UC-408 | Kurzfristige Änderung während des Tages (Lehrkraft geht krank nach Hause) | Vertretungsplaner | Neuplanung nur für die Reststunden | 1 |
| UC-409 | Vertretungsgerechtigkeit auswerten (wer hat wie oft vertreten, Mehrarbeit) | Schulleitung | Ausgleich in Folgeplanung gewichten | 3 |
| UC-410 | Klausuraufsichten und Pausenaufsichten bei Ausfall mitvertreten | Vertretungsplaner | Aufsichtsplan aktualisieren | 2 |

## Umsetzungsstand Monitore (23.11.2026)

| Anforderung | Stand |
| --- | --- |
| FA-412, FA-415, UC-407 | Seite „Monitore und Schwarzes Brett“ (Sekretariat, Schulleitung, Systemverwaltung): Monitore anlegen, Profil, neue Adresse, sperren; Adresse `/m/<token>` (nur Prüfwert gespeichert). Die frühere Ansicht `/monitor/<SchuleId>` ist entfallen |
| Lange Pläne (Klaus, 24.11.2026) | Für große Schulen: Blättern statt Scrollen, dazu (1) heute verschwinden Stunden 10 Minuten nach Stundenende, (2) gleiche Änderungen aufeinanderfolgender Stunden werden eine Zeile („3.–4.“), eine Klasse mit lauter gleichen Änderungen ab 4 Stunden wird „ganzer Tag“, (3) zwei Spalten auf breiten Bildschirmen (je 12 Einträge, „Demnächst“ dann auf einer eigenen Seite; einstellbar 1 oder 2 Spalten), (4) Sortierung nach Jahrgang und Klasse mit Jahrgangsköpfen, Jahrgangsbereich je Seite und Hinweis „weiter: Jahrgang 9–10 auf Seite 3/5“; Köpfe stehen nie allein am Seitenende, (5) Jahrgangsfilter je Monitor (z. B. Unterstufentrakt), (6) Durchlaufdauer im Kopf („Durchlauf 75 s“), (7) QR-Code zur App im Kopf (nicht in der Einbettung `?kompakt=1`). Reine Funktionen in `Fachregeln/Vertretungsanzeige` |
| Demnächst (Klaus, 24.11.2026) | „Demnächst“ zeigt nur Termine mit Datum, Uhrzeit und Ort: Ferien und unterrichtsfreie Tage, genehmigte Veranstaltungen, Elternsprechtag, Schultermine (öffentliche Monitore nur „öffentlich“ markierte, das Lehrerzimmer alle außer Klassenterminen) und im Lehrerzimmer Konferenzen mit Einladung. Aushänge stehen getrennt darunter als „Schwarzes Brett“ (📌), weil sie kein eigenes Datum haben |
| FA-412 Vorschau (Klaus, 24.11.2026) | Schaltfläche „Vorschau“ je Monitor öffnet die Ansicht in einem neuen Fenster. Weil die geheime Adresse nie gespeichert wird, erzeugt die Vorschau ein eigenes Token, das 30 Minuten in echter Zeit gilt (FK-14 R6, nur Prüfwert gespeichert); die Adresse des Geräts ändert sich dadurch nicht. Gesperrte Monitore haben keine Vorschau |
| FA-416 | 16:9-Monitor in den dunklen Monitorfarben, Schrift wächst mit der Bildschirmbreite; 12 Zeilen je Seite; Neuladen bei geändertem Stand (Abfrage alle 30 s), Hinweis „Keine Verbindung – Stand hh:mm“ |
| FA-417 | Ablauf als reine Funktion (`Fachregeln/Monitorablauf`); Folienwandler mit LibreOffice und Poppler, im Docker-Image optional (`--build-arg FOLIENWANDLER=1`, Paketnamen ⚑ prüfen); ohne Wandler erklärt die Seite den Weg über „Exportieren → PNG“. Bilder werden an der Signatur erkannt, nicht an der Endung |
| FA-418 | `?kompakt=1` umgesetzt; ein PNG-Schnappschuss als verknüpftes Bild für PowerPoint ist offen (bräuchte einen Browser auf dem Server bzw. ein neues Paket) |
| Demo | Demoschule: `/m/demo-foyer` (öffentlich, Beispielpräsentation „Advent im Lindenhof“) und `/m/demo-lehrerzimmer` |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-401 | Abwesenheiten von Lehrkräften mit Art (krank, Fortbildung, Fahrt, Dienstgeschäft, Sonderurlaub …) und Zeitraum; Krankmeldung per App jederzeit | Muss | 1 |
| FA-402 | Abwesenheiten von Lerngruppen und Räumen (Klasse auf Fahrt, Raum gesperrt) machen Lehrkräfte bzw. Räume frei oder erzwingen Umplanung | Muss | 1 |
| FA-403 | Restriktionen der Lehrkräfte in natürlicher Sprache erfassen; KI übersetzt in strukturierte Regeln (hart/weich, Gewicht, Gültigkeit, Wochentag/Stunde, Fach, Lerngruppe); Lehrkraft bestätigt die Übersetzung, Schulleitung sieht alle Regeln | Muss | 1 |
| FA-404 | Schulweite Regeln (z. B. maximale Vertretungen je Woche, Fachvertretung vor fachfremd, Klassenleitung vertritt eigene Klasse bevorzugt, Teilzeitkräfte schonen) konfigurierbar | Muss | 1 |
| FA-405 | Vorschlagsberechnung: deterministischer Prüfer für harte Regeln (keine Doppelbelegung, Anwesenheit, Rechtsvorgaben) + Optimierung weicher Regeln; KI darf vorschlagen, aber der Prüfer entscheidet über Zulässigkeit | Muss | 1 |
| FA-406 | Jede Zuordnung im Vorschlag mit Begründung („Frau K. hat Fach Mathe, freie Stunde, bisher 1 Vertretung diese Woche“) und Liste verletzter weicher Wünsche | Muss | 1 |
| FA-407 | Vertretungsarten: Vertretung, Entfall, Verlegung, Raumtausch, Zusammenlegung, Betreuung, Eigenverantwortliches Arbeiten (mit Aufgabe), Statistikschlüssel des Landesprofils | Muss | 1 |
| FA-408 | Freigabe durch berechtigte Rolle; danach Benachrichtigung (Push, Mail, Portal) und Aktualisierung aller Anzeigen in Echtzeit | Muss | 1 |
| FA-409 | Arbeitsaufträge und Material der abwesenden Lehrkraft an Vertretung und Lerngruppe; Lehrkraft kann von zu Hause hochladen | Muss | 1 |
| FA-410 | Teil-Neuplanung bei kurzfristigen Änderungen ohne bestehende freigegebene Vertretungen unnötig umzuwerfen (Stabilität als Ziel) | Muss | 1 |
| FA-411 | Gerechtigkeitskonto je Lehrkraft (Vertretungen, Mehrarbeit, Aufsichten) fließt als Gewicht in Vorschläge ein | Soll | 3 |
| FA-412 | Monitor- und Raumschildansicht ohne Anmeldung, nur mit Kürzeln/Klassen (Datensparsamkeit) | Muss | 1 |
| FA-413 | Planung funktioniert ohne KI (Regelwerk allein), wenn die Schule keine KI nutzt oder der Dienst ausfällt | Muss | 1 |
| FA-414 | Eltern und Schüler/innen sehen nur Änderungen, nie den Grund der Abwesenheit einer Lehrkraft | Muss | 1 |
| FA-415 | Mehrere Monitore je Schule mit Profil „Lehrerzimmer“ (mit Kürzeln) und „öffentlich“ (Foyer: nur Klasse, Stunde, Fach, Raum, Änderung; Lehrkraftkürzel abschaltbar, Standard aus; nie Namen oder Gründe); Zugriff ohne Personenanmeldung über ein geheimes, widerrufbares Token in der Adresse (Klaus, 23.11.2026) | Muss | 3 |
| FA-416 | Monitorinhalt: Vertretungsplan heute und ab einer einstellbaren Uhrzeit des nächsten Unterrichtstags, Blättern bei langen Listen, „Demnächst“ aus Kalender, (öffentlich markierten) Veranstaltungen, Elternsprechtag und Schwarzem Brett; aktualisiert sich selbst, bei Verbindungsabbruch bleibt der letzte Stand mit Hinweis „Stand hh:mm“ | Muss | 3 |
| FA-417 | Präsentationen im Wechsel mit der SchulPerfekt-Ansicht: Upload als Bilder, ZIP mit Bildern (PowerPoint-Export) oder – mit Folienwandler auf dem Server – PPTX/ODP/PDF; Takt (Sekunden je Planseite und Folie, Plan nach k Folien), Gültigkeitszeitraum, Reihenfolge; ausgeliefert wird nur als geprüftes Bild | Soll | 3 |
| FA-418 | Einbau in eine bestehende PowerPoint-Schleife: kompakte 16:9-Ansicht ohne Folienwechsel (`?kompakt=1`) für das Add-in „Web Viewer“ (https ⚑ prüfen) | Kann | 3 |
