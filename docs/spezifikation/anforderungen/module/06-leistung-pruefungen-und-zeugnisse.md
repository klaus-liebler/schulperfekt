# Modul 6 – Leistung, Prüfungen und Zeugnisse

Modul 6 der [Anforderungen](../README.md). Anwendungsfälle (UC-6nn) und funktionale Anforderungen (FA-6nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-601 | Klassenarbeit bzw. Klausur eintragen mit automatischer Regelprüfung (Anzahl je Woche/Tag, Ferien, Fahrten) | Lehrkraft | Raum und Aufsicht reservieren | 2 |
| UC-602 | Klausurplan für die Oberstufe für ein Halbjahr erzeugen (Kurswahlen, Schienen, Räume, Aufsichten) | Oberstufenkoordination | veröffentlichen | 2 |
| UC-603 | Nachteilsausgleich erfassen und bei jeder Prüfung sichtbar machen (Zeitzugabe, eigener Raum, Hilfsmittel) | Klassenleitung / Sonderpädagogik | Raum- und Aufsichtsplanung anpassen | 2 |
| UC-604 | Nachschreibtermin für Fehlende organisieren | Lehrkraft | Schüler/in und Eltern informieren | 2 |
| UC-605 | Noten erfassen (Teilnoten, Gewichtung, sonstige Mitarbeit), Notenspiegel und Genehmigungsgrenze (⚑ prüfen) | Lehrkraft | Schulleitung zur Kenntnis geben | 2 |
| UC-606 | Leistungsstand für Eltern/Schüler freigeben (konfigurierbar je Schule) | Lehrkraft | Sprechtagstermin anbieten | 3 |
| UC-607 | Warnung („blauer Brief“) bei Versetzungsgefährdung erzeugen, mit Frist | Klassenleitung | Zustellung dokumentieren | 2 |
| UC-608 | Zeugniskonferenz vorbereiten: Notenliste, Gefährdungen, Nachprüfungsrechte, Bemerkungen | Klassenleitung / Schulleitung | Beschlüsse protokollieren | 2 |
| UC-609 | Zeugnisse erzeugen (Landesformular, Fehlzeiten automatisch, Bemerkungsbausteine), prüfen, unterschreiben, drucken | Sekretariat / Klassenleitung | Archiv und Zeugnisausgabe | 2 |
| UC-610 | Abschlüsse und Abitur: Zulassung, Prüfungsplanung, Berechnung, Abiturzeugnis (Landesprofil) | Oberstufenkoordination | Statistik melden | 4 |
| UC-611 | Lernstandserhebungen, zentrale Prüfungen organisieren (Termine, Räume, Nachteilsausgleich) | Koordination | Ergebnisse übernehmen | 3 |

## Umsetzungsstand (23.11.2026, Fahrplan I8)

| Anforderung | Stand |
| --- | --- |
| FA-601 | Leistungsnachweise je Lerngruppe und Fach mit Regelprüfung: Unterrichtstag laut Kalender, Klassenarbeiten je Tag und Woche als Regeln im Landesprofil (`Leistung.KlassenarbeitenJeTag` = 1, `…JeWoche` = 2 ⚑ prüfen); gesperrte Termine werden erklärt |
| FA-604 | Notenbuch mit Noten 1–6 und Tendenz, Gewicht je Nachweis, gewichtetem Schnitt und Notenvorschlag (der Vorschlag entscheidet nichts); Korrekturen nur mit Grund, versioniert |
| FA-610 | Kompetenzraster je Fach und Halbjahr nach den Bereichen des Lehrplans (Landesprofil `kompetenzbereiche`), dazu Arbeits- und Sozialverhalten; Stufen „noch nicht“ bis „sicher“ mit Beobachtung |
| FA-605, FA-606, UC-608, UC-609 | Zeugnisse: Art je Jahrgang und Halbjahr aus dem Landesprofil (`zeugnisse`: Berichtszeugnis Klasse 1/2 am Schuljahresende, Noten mit Bericht in Klasse 3, Noten mit begründeter Empfehlung in Klasse 4/1 ⚑ prüfen). Vorbereiten legt Entwürfe an; Notenvorschläge aus dem Notenbuch, Textbausteine aus dem Kompetenzraster (deterministisch, keine KI). Fachlehrkräfte schreiben ihr Fach, die Klassenleitung den Rest und meldet „fertig zur Konferenz“; die Konferenzübersicht zeigt Status, Fehlendes und mögliche Gefährdung (Note 5/6). Die Schulleitung gibt mit zweitem Faktor frei: versiegeltes PDF mit Fehltagen aus dem Klassenbuch; danach keine Änderung mehr. Ausgegebene Zeugnisse sehen die Eltern in der App |
| FA-603 (Teil) | Nachteilsausgleich je Kind und Art (Zeit, Raum, Hilfsmittel, Form) als befristete Version auf der Förderkarte, Beschreibung verschlüsselt; die Zeitzugabe erscheint im Prüfungsvorschlag der Geräte (FA-1511). Anzeige in Raum- und Aufsichtsplanung offen |
| FA-602, FA-604 (Teil) | **Klausurplan** aus der Kurswahl (Seite „Kurswahl“, Stufenleitung): je Kurs mit schriftlichen Teilnehmenden eine Klausur, CP-SAT hält je Person höchstens eine am Tag und drei je Woche ein (Landesprofil ⚑), meidet Wochenenden, Ferien und unterrichtsfreie Tage, schulweit höchstens vier am Tag; Übernahme als Leistungsnachweise der Art „Klausur“ (Gewicht 2). **Notenpunkte**: Im Notenbuch ab Jahrgang 11 (Landesprofil) Anzeige und Eingabe in Punkten 0–15; gespeichert wird Note mit Tendenz (eine Speicherung, zwei Darstellungen). Räume und Aufsichten im Klausurplan offen |
| FA-607 | (24.11.2026) Warnung bei Versetzungsgefährdung auf der Seite „Zeugnisse“: Kandidaten aus den Notenvorschlägen aller Fächer der Klasse (5 oder 6 ⚑), Warnung je Kind und Halbjahr (einmal) als versiegeltes Schreiben und als Nachricht mit Lesebestätigung an die Sorgeberechtigten; die erste Bestätigung ist der Zustellnachweis (abgeleitet). Klassenleitungen dürfen dafür einzelne Kinder ihrer Lerngruppen anschreiben. Die Konferenzübersicht unterscheidet „Gefährdung, gewarnt“ und „Gefährdung ohne Warnung“ (Nichtversetzung deswegen ggf. ausgeschlossen ⚑ Landesrecht) |
| Neuausstellung | (24.11.2026) Freigegebene Zeugnisse lassen sich mit Grund neu ausstellen (Schulleitung, zweiter Faktor): neues versiegeltes Dokument mit Verweis auf das bisherige und Grund im Vermerk; das bisherige bleibt nachprüfbar im Archiv, Eltern sehen nur das aktuelle |
| offen | Landesformulare als Druckvorlage (FA-606 ⚑), Versetzungsregeln je Land (FA-605), Frist der Warnung vor dem Zeugnistermin ⚑ |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-601 | Leistungsnachweise (Klassenarbeit, Klausur, Test, Facharbeit) mit Regelprüfung je Lerngruppe und Schüler/in: max. Anzahl je Tag/Woche, Sperrzeiten, Vorlauf, Ferien (Landesprofil + Schulregeln ⚑ prüfen) | Muss | 2 |
| FA-602 | Klausurplan-Generator für die Oberstufe auf Basis der Kurswahlen, Räume und Aufsichten | Soll | 2 |
| FA-603 | Nachteilsausgleich als befristetes Merkmal mit Art (Zeit, Raum, Hilfsmittel, Form) und automatischer Anzeige bei jeder Prüfung, Raum- und Aufsichtsplanung | Muss | 2 |
| FA-604 | Notenbuch je Lerngruppe mit Teilnoten, Gewichtung, Notenskala nach Schulstufe (Noten, Punkte, Kompetenzraster) | Muss | 2 |
| FA-605 | Zeugniskonferenz-Ansicht: Notenliste, Versetzungsprüfung nach Landesregel, Nachprüfungsberechtigung, Beschlussprotokoll | Muss | 2 |
| FA-606 | Zeugnisdruck in Landesformularen (Landesprofil), Fehlzeiten automatisch, Bemerkungsbausteine, Archiv mit SHA-256 | Muss | 2 |
| FA-607 | Warnungen/Mitteilungen bei Versetzungsgefährdung fristgerecht mit Zustellnachweis | Muss | 2 |
| FA-608 | Abschlussberechnungen und Abitur (Zulassung, Gesamtqualifikation) über Landesprofil | Kann | 4 |
| FA-609 | Leistungsstand für Schüler/Eltern optional freigeben (Schulkonferenzbeschluss) | Kann | 3 |
| FA-610 | Lernentwicklungsberichte (Grundschule) und Kompetenzraster als Alternative zu Noten | Soll | 2 (vorgezogen für den Grundschulpilot; NRW: Zeugnisse ohne Noten in der Schuleingangsphase, Berichtszeugnisse, begründete Empfehlung für die weiterführende Schule ⚑ prüfen) |
