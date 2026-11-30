# Modul 12 – Sicherheit, Gesundheit und Notfall ★

Modul 12 der [Anforderungen](../README.md). Anwendungsfälle (UC-12nn) und funktionale Anforderungen (FA-12nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-1201 | Gesundheitsinformationen erfassen (Allergien, chronische Erkrankungen, Notfallmedikament, Handlungsanweisung), von Eltern bestätigt | Eltern / Sekretariat | berechtigte Lehrkräfte informieren | 2 |
| UC-1202 | Evakuierung auslösen oder übernehmen: alle Lehrkräfte sehen ihre Lerngruppe der aktuellen Stunde mit tagesaktueller Anwesenheit | Schulleitung / Krisenteam | Vollzähligkeit am Sammelplatz melden | 2 |
| UC-1203 | Am Sammelplatz Vollzähligkeit melden („alle da“, „fehlt: …“, „verletzt“) | Lehrkraft | fehlende Personen dem Krisenteam melden | 2 |
| UC-1204 | Bedrohungslage (Amok): Hinweis „Einschließen“ an alle, Raumstatus melden (sicher, Hilfe nötig, Anzahl Personen), Lagebild auf Gebäudeplan | Krisenteam / Lehrkraft | Lagebild an Einsatzkräfte übergeben | 2 |
| UC-1205 | Alarm aus zertifizierter Alarmanlage/Alarm-App empfangen und Lagebild automatisch öffnen | System | Krisenteam alarmieren | 2 |
| UC-1206 | Krisenchecklisten abarbeiten (Notfallordner des Landes ⚑ prüfen), jede Aktion mit Zeitstempel | Krisenteam | Nachbericht erzeugen | 2 |
| UC-1207 | Eltern mit vorbereiteter Krisennachricht informieren (Abholstelle, Entwarnung) erst nach Freigabe | Schulleitung | Lesequote verfolgen | 2 |
| UC-1208 | Erste Hilfe im Verbandbuch dokumentieren | Ersthelfer | ggf. Unfallanzeige anlegen | 2 |
| UC-1209 | Schulunfall melden: Lehrkraft erfasst Hergang mobil, Sekretariat erhält vorausgefüllte Unfallanzeige für die Unfallkasse | Lehrkraft / Sekretariat | Anzeige übermitteln, Frist überwachen | 2 |
| UC-1210 | Notfallmappe für Ausflug offline auf dem Handy (Teilnehmende, Notfallkontakte, Gesundheitshinweise, Schwimmerlaubnis) | Lehrkraft | nach der Fahrt automatisch löschen | 2 |
| UC-1211 | Meldepflichtige Krankheit / Infektionsgeschehen erfassen und Meldung an das Gesundheitsamt vorbereiten ⚑ prüfen | Schulleitung / Sekretariat | betroffene Eltern informieren | 3 |
| UC-1212 | Übungen (Räumungsübung) durchführen und auswerten (Dauer, Vollzähligkeit) | Schulleitung | Bericht an Träger | 2 |
| UC-1213 | Notfallinformation eines Kindes pflegen: Allergie mit Schweregrad und Auslösern, Notfallplan (z. B. Anaphylaxie, Diabetes, Epilepsie, Asthma), Notfallmedikament mit Aufbewahrungsort und Verfallsdatum, ärztlicher Nachweis | Eltern / Sekretariat | Medikamentengabe-Vereinbarung einholen | 2 |
| UC-1214 | Lehrkraft (auch Vertretung) sieht zu Beginn der Stunde die relevanten Notfallhinweise ihrer Lerngruppe; im Notfall Ein-Klick-Ansicht mit Handlungsplan und Notfallkontakten | Lehrkraft | Notfall dokumentieren (Verbandbuch, Eltern informieren) | 2 |
| UC-1215 | Gabe eines Notfallmedikaments dokumentieren (wer, wann, was, Rettungsdienst gerufen) | Lehrkraft / Ersthelfer | Eltern, Schulleitung und ggf. Unfallanzeige | 2 |

## Umsetzungsstand (23.11.2026, Fahrplan I7)

| Anforderung | Stand |
| --- | --- |
| FA-1201, FA-1202, FA-1215, FA-1217 | Notfallinformation je Kind (Art, Schweregrad, Bezeichnung, Handlungsplan, Medikament, Aufbewahrungsort, Verfall, ärztlicher Plan), versioniert; Bezeichnung, Handlungsplan und Medikament auf Feldebene verschlüsselt. Sichtbar für Sekretariat, Klassenleitung, wer die Stunde hält, Ganztag, Krisenteam und Eltern des Kindes; jeder Lesezugriff im Protokoll. Karte „Notfallinformationen“ in der Personenakte, Hinweise der Lerngruppe auf der Seite der Stunde |
| FA-1218 | Notfallansicht in der Stunde mit Handlungsplan, Medikament und Ort und allen Notfallkontakten mit Anruf-Link („zuerst 112“) |
| FA-1219 | Zeitplaner (werktags 7:15): Medikament läuft in 30 Tagen ab, ärztlicher Plan fehlt bei lebensbedrohlichem Befund, jährliche Bestätigung fehlt → Aufgabe für das Sekretariat |
| FA-1203 bis FA-1205, UC-1202, UC-1203 | Seite „Notfall und Lagebild“: Räumung oder Einschließen auslösen (eine Lage je Schule, zweites Auslösen übernimmt sie), Gruppen aus den laufenden Stunden mit tagesaktueller Anwesenheit, dazu „Ganztag“, „ohne laufende Stunde“ und „Beschäftigte“. Nach NFA-21 steht jedes Kind genau einmal im Lagebild; Krankgemeldete und als fehlend Erfasste stehen als „vielleicht da“ in ihrer Gruppe. Rückmeldung je Gruppe mit Status, Anzahl, Verletzten und fehlenden Personen namentlich; Abweichungen zur Erwartung werden angezeigt, nicht abgelehnt. Aktualisierung alle 5 Sekunden. In der App erscheint die laufende Lage oben mit Anweisung und Link |
| FA-1206 | Eingang für Alarmanlagen: `POST /api/notfall/alarm` mit Schlüssel im Kopf `X-Alarmschluessel` (`Notfall:Alarmschluessel`), öffnet die Lage automatisch. Ausgang (Lagebild-Link für Einsatzkräfte) offen |
| FA-1213, UC-1212 | Übung mit gleicher Bedienung, deutlich gekennzeichnet; beim Beenden ein versiegelter Bericht ohne Namen (Dauer, Zeit bis alle Gruppen gemeldet, Erwartung, Meldungen) |
| FA-1210, FA-1211, FA-1221, UC-1208, UC-1209, UC-1215 | Seite „Verbandbuch“: Erste Hilfe kurz eintragen (Hergang, Verletzung und Maßnahme verschlüsselt, Aufbewahrung 5 Jahre ⚑ prüfen). Mit Arzt oder Rettungsdienst entsteht die Unfallanzeige vorausgefüllt als versiegeltes PDF mit Frist (3 Tage ⚑ prüfen) und Aufgabe für das Sekretariat; Übermittlung wird vermerkt. Bei Arzt, Rettungsdienst oder Notfallmedikament werden die Eltern benachrichtigt, bei Rettungsdienst oder Medikament auch die Schulleitung (Aufgabe) |
| FA-1210 (Klaus, 24.11.2026) | Personensuche im Verbandbuch fehlertolerant wie die Alles-Suche (FA-3227), beschränkt auf Schülerinnen und Schüler, Beschäftigte per Schalter. **Berichtigen und Zurückziehen:** Die eintragende Person darf 30 Minuten lang ohne Begründung berichtigen oder zurückziehen ⚑ Schulregel, danach mit Begründung; Sekretariat und Schulleitung jederzeit mit Begründung. Der alte Eintrag bleibt durchgestrichen mit Grund erhalten, der neue ist als „berichtigt“ gekennzeichnet. Eine noch nicht übermittelte Unfallanzeige wird aufgehoben (Aufgabe geschlossen) und bei Bedarf neu erzeugt; eine übermittelte bleibt mit Hinweis, die Berichtigung nachzureichen. Eine schon versandte Elterninformation lässt sich nicht zurückholen |
| offen | Krisenchecklisten (FA-1208), Krisennachrichten an Eltern nach Freigabe (FA-1209), Raumstatus auf dem Gebäudeplan (UC-1204), Offline-Notfallmappe für Ausflüge (FA-1212, FA-1222), Medikamentengabe-Vereinbarung (FA-1216), Allergiekennzeichen für Mensa (FA-1220), Übermittlung an die Unfallkasse (Format ⚑) |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-1201 | Gesundheitsinformationen als besonders geschützte Kategorie (Art. 9 DSGVO): verschlüsselt auf Feldebene, Sichtbarkeit nur nach Notwendigkeit (Klassenleitung, unterrichtende Lehrkräfte, Ersthelfer, Fahrtbegleitung), jeder Zugriff protokolliert | Muss | 2 |
| FA-1202 | Notfallhinweis als kurze Handlungsanweisung („bei Atemnot EpiPen im Ranzen, 112, Eltern“) statt Diagnose; Eltern bestätigen jährlich | Muss | 2 |
| FA-1203 | Lagebild: aktuelle Stunde je Lehrkraft und Raum, erwartete Personen (Anwesenheit des Tages), Raumstatus, fehlende Rückmeldungen; Echtzeit für alle Beteiligten | Muss | 2 |
| FA-1204 | Lagearten Räumung/Evakuierung und Bedrohung/Einschließen mit unterschiedlichen Handlungsanweisungen und Rückmeldungen | Muss | 2 |
| FA-1205 | Rückmeldung je Raum/Lerngruppe: sicher, Hilfe nötig, Anzahl Personen, Verletzte, fehlende Personen namentlich | Muss | 2 |
| FA-1206 | Eingangsschnittstelle für zertifizierte Alarmsysteme und Alarm-Apps (Webhook/API) und Ausgangsschnittstelle (Lagebild-Link für Einsatzkräfte); SchulPerfekt ersetzt keine Alarmanlage und keine akustische Alarmierung | Muss | 2 |
| FA-1207 | Notfallmodus robust: schlanke Seite, funktioniert bei schwachem Netz, zwischengespeicherte Tageslisten auf dem Gerät, SMS-Fallback über Gateway optional | Muss | 2 |
| FA-1208 | Krisenchecklisten je Lageart (vom Landesnotfallordner abgeleitet, schulisch anpassbar), Aktionen mit Zeitstempel, Nachbericht | Soll | 2 |
| FA-1209 | Vorformulierte Krisennachrichten an Eltern, nur nach Freigabe durch Schulleitung bzw. nach Abstimmung mit Polizei versendbar | Muss | 2 |
| FA-1210 | Verbandbuch nach DGUV-Vorgaben ⚑ prüfen, mit Aufbewahrungsfrist | Muss | 2 |
| FA-1211 | Unfallanzeige vorausgefüllt aus Stammdaten und Erfassung der Lehrkraft, Fristüberwachung, Übermittlung an die Unfallkasse (Format/Weg ⚑ prüfen) | Muss | 2 |
| FA-1212 | Offline-Notfallmappe für Ausflüge, verschlüsselt auf dem Gerät, automatisch gelöscht nach Ende | Muss | 2 |
| FA-1213 | Übungsmodus mit identischer Bedienung, deutlich als Übung gekennzeichnet, Auswertung | Muss | 2 |
| FA-1214 | Masernschutznachweis und Impfnachweispflichten als Merkmal mit Frist und Meldung an das Gesundheitsamt ⚑ prüfen | Soll | 1 |
| FA-1215 | Medizinische Notfallinformation strukturiert: Erkrankung/Allergie (Katalog + Freitext), Schweregrad, Auslöser, Warnzeichen, Handlungsplan Schritt für Schritt, Notfallmedikament mit Dosierung laut ärztlichem Plan, Aufbewahrungsort (Ranzen, Sekretariat, Sporttasche) und Verfallsdatum, ärztlicher Plan als Dokument | Muss | 2 |
| FA-1216 | Vereinbarung zur Medikamentengabe durch Beschäftigte mit Unterschrift/Bestätigung der Sorgeberechtigten (FA-812) und Liste der eingewiesenen Personen ⚑ prüfen | Muss | 2 |
| FA-1217 | Kontextbezogene Sichtbarkeit: Hinweise erscheinen der Person, die gerade Verantwortung trägt (Unterricht, Vertretung, Aufsicht, Ausflug, Mensa, Ganztag), nur so lange und nur so viel wie nötig; jeder Zugriff protokolliert (FA-1201) | Muss | 2 |
| FA-1218 | Notfallansicht mit einem Klick aus Klassenbuch, Lagebild oder Ausflugsmappe: Foto, Handlungsplan, Medikament und Ort, Notfallkontakte mit Anruf-Knopf, Hinweis „112 rufen“ zuerst | Muss | 2 |
| FA-1219 | Erinnerungen: Verfallsdatum des Notfallmedikaments, jährliche Bestätigung durch Eltern, fehlender ärztlicher Plan | Muss | 2 |
| FA-1220 | Allergiekennzeichen an Mensa und Veranstaltungen (Kuchenverkauf, Kochen im Unterricht) als Warnung ohne Diagnose weitergeben (nur mit Einwilligung, FA-2504) | Soll | 3 |
| FA-1221 | Gabe eines Notfallmedikaments und Notfallverlauf dokumentieren; automatische Information der Sorgeberechtigten und Schulleitung, Übergang in Verbandbuch bzw. Unfallanzeige | Muss | 2 |
| FA-1222 | Notfallkarte je Lerngruppe für Sport, Schwimmen und Fahrten als Ausdruck oder Offline-Ansicht, mit Ablaufdatum und Hinweis zur Vernichtung | Soll | 2 |
| FA-1223 | **Hilferuf** (FK-16): „Lehrkraft braucht Unterstützung“ und „medizinischer Notfall“ mit Ort und kurzem Anlass, ausgelöst aus der Schnellauswahl | Muss | 1 |
| FA-1224 | Hilferufe erreichen sofort per Push und roter Leiste die Gerufenen: Schulleitung und Krisenteam, bei medizinischen Notfällen zusätzlich die Ersthelfer/innen (vergebene Rolle) | Muss | 1 |
| FA-1225 | „Ich komme“ (nur Gerufene) zeigt allen, wer unterwegs ist; „Erledigt“ durch Auslösende, Übernehmende oder Schulleitung; alles im Protokoll | Muss | 1 |
| FA-1226 | Hinweis an der Auslösestelle, dass SchulPerfekt weder Notruf (112/110) noch Alarmanlage ersetzt | Muss | 1 |
