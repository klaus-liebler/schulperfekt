# Modul 3 – Schuljahr und Unterrichtsorganisation

Modul 3 der [Anforderungen](../README.md). Anwendungsfälle (UC-3nn) und funktionale Anforderungen (FA-3nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-301 | Schuljahr anlegen: Ferien aus der amtlichen Kalenderdatei importieren (Vorschau, FA-328), Feiertage berechnet, bewegliche Ferientage, unterrichtsfreie Tage (Konferenz, Fortbildung, pädagogischer Tag) und Zeugnistermine von Hand | Schulleitung | Terminkalender an alle veröffentlichen | 0 |
| UC-302 | Stundentafel je Jahrgang und Schulform pflegen (Landesvorgabe + Schulprofil) | Koordination | Unterrichtsverteilung starten | 1 |
| UC-303 | Unterrichtsverteilung: Lehrkräfte Fächern und Lerngruppen zuordnen, Soll/Ist je Lehrkraft und Klasse sehen | Schulleitung / Stundenplaner | Stundenplan erzeugen | 1 |
| UC-304 | Stundenplan importieren (Untis u. a.) oder mit eigenem Planer erzeugen (UC-309 bis UC-314) | Stundenplaner | Konflikte und Plausibilität prüfen | 1 (Import) / 3 (Planer) |
| UC-305 | Stundenplan ab Datum ändern (Halbjahreswechsel, neue Lehrkraft) | Stundenplaner | Betroffene benachrichtigen | 1 |
| UC-306 | Kurswahlen Oberstufe (und Wahlpflicht/AG) online durchführen, Belegverpflichtungen prüfen | Schüler/innen / Oberstufenkoordination | Kurse bilden, Schienen planen | 3 |
| UC-307 | Persönlichen Stundenplan einsehen und als Kalender abonnieren | alle | heutige Änderungen anzeigen | 1 |
| UC-308 | Aufsichtsplan (Pausen, Bus, Mensa) erstellen | Koordination | in Vertretungsplanung berücksichtigen | 3 |
| UC-309 | Stundenplankonzept des Kollegiums beschließen und hinterlegen (Leitlinien: „Hauptfächer nicht in Randstunden“, „Doppelstunden in Naturwissenschaften“, „Klasse 5 mit Klassenleitungsstunden am Montag“) | Kollegium / Schulleitung | Konzept für die KI freigeben | 3 |
| UC-310 | Wünsche und Restriktionen der Lehrkräfte natürlichsprachlich für das neue Schuljahr erfassen | Lehrkraft | KI-Übersetzung prüfen und bestätigen | 3 |
| UC-311 | KI formuliert aus Konzept, Wünschen, Stundentafel, Unterrichtsverteilung, Räumen und Fairnessmodell ein Optimierungsmodell; Stundenplaner prüft es Regel für Regel | Stundenplaner | Optimierer starten | 3 |
| UC-312 | Optimierer berechnet Planvarianten; bei Unlösbarkeit erklärt das System den Widerspruch und schlägt Lockerungen vor | Stundenplaner | Varianten vergleichen | 3 |
| UC-313 | Varianten mit Fairnessbericht vergleichen (je Lehrkraft und Klasse), eine auswählen, von Hand nachbessern (Prüfer bleibt aktiv) | Stundenplaner / Schulleitung | zur Freigabe geben | 3 |
| UC-314 | Plan freigeben und veröffentlichen; spätere Änderungen als Teil-Neuplanung mit möglichst wenig Umwürfen | Schulleitung | Betroffene informieren | 3 |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-301 | Schuljahreskalender mit Ferien (amtliche Kalenderdatei, FA-328) und berechneten gesetzlichen Feiertagen des Bundeslands aus dem Landesprofil, beweglichen Ferientagen und schulischen Sonderterminen | Muss | 0 |
| FA-302 | Zeitraster (Stunden, Pausen, Doppelstunden, Tagesformen wie Kurztag) mehrfach je Schule | Muss | 0 |
| FA-303 | Stundentafel je Schulform/Jahrgang aus Landesprofil, schulspezifisch anpassbar | Muss | 1 |
| FA-304 | Unterrichtsverteilung mit Soll/Ist-Anzeige je Lehrkraft (Deputat) und je Klasse (Stundentafel) | Muss | 1 |
| FA-305 | Stundenplan-Import aus Untis (und weiteren Formaten) mit Gültigkeitszeitraum; wiederholter Import erzeugt Änderungen, keine Kopien | Muss | 1 |
| FA-306 | Eigener Stundenplaner nach FA-311 bis FA-322 (KI formuliert, Optimierer löst) | Soll | 3 |
| FA-307 | Stundenplan als Kalenderabo (iCal) und als Monitor-/Raumschild-Ansicht | Muss | 1 |
| FA-308 | Kurswahlen Oberstufe mit Prüfung der Belegverpflichtungen nach APO-GOSt (Landesprofil ⚑ prüfen), Kursbildung und Schienenplanung | Soll | 3 |
| FA-309 | Wahlpflicht-, AG- und Projektwahlen mit Prioritäten und fairer automatischer Zuteilung | Soll | 3 |
| FA-310 | Aufsichtsplan (Pausen, Bus, Mensa, Klausuren) als Teil der Planung | Soll | 3 |
| FA-311 | **Planungsgrundlagen:** Stundentafel, Unterrichtsverteilung, Zeitraster, Räume mit Merkmalen, Kopplungen/Bänder, Lehrkraft-Verfügbarkeiten, Teilzeit-Regeln, schulweite Regeln, das hinterlegte **Stundenplankonzept des Kollegiums** und die natürlichsprachlichen Wünsche aller Lehrkräfte | Muss | 3 |
| FA-312 | Stundenplankonzept als versioniertes Dokument mit Beschluss (Lehrerkonferenz), Gültigkeit und Priorität der Leitlinien; die KI nutzt nur die freigegebene Fassung | Muss | 3 |
| FA-313 | **Fairnessmodell** mit festen, erklärbaren Kennzahlen je Lehrkraft (Springstunden, Randstunden, Tage mit Unterricht, Tagesbelastung, Wunscherfüllungsquote, ungeliebte Lagen) und je Klasse (Verteilung der Hauptfächer, Nachmittagsunterricht); Ausgleich über mehrere Jahre über ein Fairnesskonto (wer dieses Jahr zurücksteckt, wird nächstes Jahr bevorzugt) | Muss | 3 |
| FA-314 | **KI formuliert das Optimierungsmodell** in einer deklarativen, lesbaren Modellsprache von SchulPerfekt (Variablen, harte Bedingungen, weiche Ziele mit Gewicht); jede Bedingung verweist auf ihre Quelle (Satz im Konzept, Wunsch von Lehrkraft L_07, Stundentafel) | Muss | 3 |
| FA-315 | Modellprüfung vor dem Lösen: Stundenplaner sieht das Modell als Liste in Klartext, kann Bedingungen annehmen, ändern, abschwächen oder verwerfen; jede Änderung protokolliert; ohne Freigabe kein Lauf | Muss | 3 |
| FA-316 | **Eingebauter Optimierer** mit austauschbaren Verfahren: ganzzahlige Optimierung (MILP/CP-SAT, z. B. über OR-Tools oder HiGHS ⚑ Lizenz prüfen) für exakte Teilprobleme und Metaheuristik (Simulated Annealing, Tabu-Suche, Large Neighbourhood Search) für große Instanzen; Kombination (Heuristik findet Start, MILP verbessert Ausschnitte) | Muss | 3 |
| FA-317 | Ergebnis ist deterministisch reproduzierbar (Startwert, Modellversion, Datenstand gespeichert); der unabhängige Prüfer (FA-405) bestätigt jede harte Bedingung, bevor ein Plan angezeigt wird | Muss | 3 |
| FA-318 | Bei Unlösbarkeit: minimale widersprüchliche Bedingungsmenge ermitteln und in Klartext erklären („Frau K. nur Di–Do + 3 Doppelstunden Chemie im einzigen Chemieraum + …“), Lockerungen mit Auswirkung vorschlagen | Muss | 3 |
| FA-319 | Mehrere Planvarianten mit Fairnessbericht, Wunscherfüllung je Person und Verletzungen weicher Ziele nebeneinander vergleichen | Soll | 3 |
| FA-320 | Handbearbeitung mit Live-Prüfung (Drag-and-drop, Tausch), Fixieren von Stunden und Neuoptimierung des Rests | Muss | 3 |
| FA-321 | Teil-Neuplanung unterjährig (neue Lehrkraft, Elternzeit) mit Ziel „möglichst wenige Änderungen“ als zusätzlichem Ziel | Soll | 3 |
| FA-322 | Dieselbe Modell- und Optimiererschicht dient Vertretungsplanung (Modul 4), Klausurplan (FA-602), Aufsichtsplan (FA-310), Klassenbildung (FA-219), Kurswahlen (FA-308/309) und Sprechtag (FA-807) | Muss | 3 |
| FA-323 | Export des freigegebenen Plans an Untis und andere Programme, damit Schulen schrittweise umsteigen können | Soll | 3 |
| FA-324 | Lehrkräfte sehen nach Freigabe ihre persönliche Auswertung (welche Wünsche erfüllt, welche nicht und warum), ohne Daten anderer Personen | Soll | 3 |
| FA-325 | **Raumgruppen und Nutzungszeiten:** Unterricht braucht „einen Raum mit Merkmal X“ (z. B. eine der Sporthallen); der Planer wählt den konkreten Raum je Stunde (möglichst derselbe am Tag). Räume können nur zu bestimmten Zeiten nutzbar sein (z. B. städtische Halle laut Hallenbelegungsplan „Di ab 10:00“); Uhrzeiten werden auf das Zeitraster abgebildet, die Zeiten gelten hart, sind bitemporal und werden unter „Räume“ gepflegt. Vorprüfung vergleicht Bedarf und nutzbare Raumstunden | Muss | 3 |
| FA-326 | **Pädagogische Regeln** als Bausteine, je hart oder weich und auf Jahrgänge einschränkbar: Fach täglich, Fächer einer pflegbaren Fächergruppe (z. B. „Hauptfächer“) nicht direkt nacheinander, Doppelstunde „immer“, Fach nicht nach der n-ten Stunde, nicht in bestimmten Stunden, höchstens n Stunden am Tag, nicht an aufeinanderfolgenden Tagen | Muss | 3 |
| FA-327 | Qualitätsbericht je Variante: jede Schulregel mit „erfüllt“ bzw. Zahl der Verletzungen (gleiche Auslegung wie der Prüfer) und Belegung der Räume mit Merkmal oder Nutzungszeiten; bei Unlösbarkeit nennt der Planer die widersprüchlichen Regeln (z. B. Hallenzeiten, Doppelstunde, Wochenstunden) | Muss | 3 |
| FA-328 | **Ferienimport:** Die Schulleitung lädt die amtliche Kalenderdatei (.ics, Ferienseite der KMK) je Schuljahr hoch; Vorschau mit neuen, geänderten und weggefallenen Zeiträumen und nicht lesbaren Terminen, dann Übernahme als neuer freigegebener Kalenderstand. Ersetzt nur importierte Ferien und berechnete Feiertage, Einträge der Schule bleiben; wiederholter Import ändert nichts. Feiertage, die nur in einem Teil des Landes gelten, werden genannt, aber nicht eingetragen | Muss | 0 |

## Umsetzungsstand (23.11.2026)

| Anforderung | Stand |
| --- | --- |
| UC-301, FA-301, FA-328 | **Ferienimport (20.12.2026):** Seite „Kalender“ mit Auswahl des Schuljahres, Datei-Upload, Vorschau und „Übernehmen und freigeben“; Lesen der Datei und Feiertage über den Baustein CorePerfect.Kalender. Ein neues Schuljahr aus dem Schuljahreswechsel bekommt seine Feiertage sofort berechnet. Demoschule mit nachgestellter Datei, Ferientermine ⚑ prüfen; Zuordnung der Feiertage zu den Ländern ⚑ prüfen (CorePerfect) |
| FA-305 | Import des Untis-Exports GPU001.TXT (wird im Importfeld erkannt; Komma oder Semikolon, mit oder ohne Anführungszeichen) in einen Planstand-Entwurf mit Vergleich, Befunden und Zuordnung unbekannter Schlüssel; nicht lesbare Zeilen werden Befund. ⚑ Spalten gegen einen echten Export prüfen; weitere Untis-Dateien (Unterrichtsverteilung GPU002, Räume, Vertretungen) offen |
| FA-306, FA-316, UC-312 | Seite „Stundenplaner“ (Stundenplanung, Schulleitung): CP-SAT (OR-Tools) setzt jede Wochenstunde der Unterrichtsverteilung auf Tag und Stunde des Zeitrasters. Hart: Wochenstunden, keine Lehrkraft, Klasse oder kein Fach-/Hallenraum doppelt, Kopplungen gleichzeitig, höchstens zwei Stunden eines Unterrichts je Tag und dann nebeneinander, Klassen ohne Lücken (Grundschule; abschaltbar). Weich: wenig Springstunden, früh beginnen, zweite Stunde am Tag nur mit Regel „Doppelstunde“. Räume aus dem geltenden Plan (Klassenraum bzw. fester Fachraum). Metaheuristik für große Instanzen (FA-316) offen |
| FA-311, FA-314, FA-315 | Grundlage sind Unterrichtsverteilung, Zeitraster und nur angenommene Regeln aus dem Bausteinkatalog (Wünsche in eigenen Worten → KI-Vorschlag → Bestätigung → Annahme durch die planende Rolle, Seite „Planung und Wünsche“); Bausteine für den Stundenplan: nicht verfügbar, freier Tag, nicht in Randstunde, Doppelstunde, höchstens n Springstunden. Stundenplankonzept des Kollegiums als Dokument (FA-312, UC-309/310) und Lehrkraft-Verfügbarkeiten aus Teilzeitregeln offen |
| FA-313 (Teil) | Fairnessbericht je Variante, zur Laufzeit aus den Planeinträgen berechnet (auch für importierte Pläne): je Lehrkraft Stunden, Springstunden, Randstunden, Unterrichtstage, erfüllte Wünsche; je Klasse Lücken und Stunden nach der 4. Stunde. Fairnesskonto über mehrere Jahre offen |
| FA-317 | Jeder Lauf ist gespeichert (Startwert, Regelversionen, Wissenszeit, Verfahren, Zielwert) und verweist auf seinen Entwurf; verschränkte Suche mit deterministischer Zeitgrenze, gleiche Eingabe ergibt denselben Plan; ein unabhängiger Prüfer bestätigt jede harte Bedingung, bevor ein Plan angezeigt wird |
| FA-318 | Unlösbar: Löser ermittelt über Annahmen eine widersprüchliche Teilmenge (z. B. „Wochenstunden laut Unterrichtsverteilung“ + „freier Tag Mo–Fr“) und nennt je Bedingung eine Lockerung; Vorprüfung meldet zu viele Stunden je Lehrkraft, Klasse oder Unterricht |
| FA-319, UC-313 | Bis zu drei Varianten mit verschiedenen Startwerten nebeneinander mit Fairnessbericht, Verletzungen weicher Ziele und Zahl der Unterschiede zum geltenden Plan; Freigabe wie beim Import (Befunde des Prüfers blockieren). Nachbessern von Hand im Planer offen |
| FA-325, FA-326, FA-327 | **Raum- und pädagogische Regeln (23.11.2026):** Räume mit Merkmal bilden Raumgruppen (Baustein „RaumMerkmal“, der Löser wählt den Raum, Raumwechsel am Tag kosten etwas); Nutzungszeiten (Tabelle „Raumverfuegbarkeit“, Seite „Räume“) gelten hart und sind bei Unlösbarkeit als eigene Annahme benannt („Sporthalle Nord nur nutzbar: Mo; Di ab 10:00; Fr … → weitere Nutzungszeiten beim Schulträger anfragen“). Neue Bausteine FachTaeglich, NichtHintereinander, NichtNachStunde, NichtInStunden, FachHoechstensJeTag, NichtAnFolgetagen; Doppelstunde mit „alle“; Fach-Parameter als Kürzel, Liste oder Fächergruppe (Seite „Stundenplaner“, Rahmen). Schulregeln legt die Schulleitung im Formular unter „Planung und Wünsche“ an (deterministisch geprüft). Prüfer und Bericht nutzen dieselbe Auswertung. Demoschule: Turnhalle plus zwei städtische Hallen (Nord: Mo, Di ab 10:00, Fr; Süd: Mi, Do), Fächergruppe „Hauptfächer“ (D, M), Regeln Sport in Sporthalle und immer Doppelstunde (hart), Hauptfächer täglich und nicht nacheinander (weich), Sport nicht in der 1. Stunde (weich). Klaus' Beispiel mit allen drei Hallen nur Mo, Di ab 10:00 und Fr ist für 16 Klassen nicht lösbar (48 Sportstunden, 45 Hallenstunden) – der Planer erklärt genau das |
| FA-308, FA-309 | **Oberstufe:** Landesprofil NRW mit Abschnitt „oberstufe“ (Stufen EF/Q1/Q2, Aufgabenfelder, LK-Fähigkeit, Wochenstunden GK/LK, Klausurgrenzen, Belegregeln als Daten mit Quelle, alle ⚑ prüfen). Jahrgangsstufe = Lerngruppe (Art Klasse, z. B. „Q1“), ihre Klassenleitung heißt **Stufenleitung**, dazu Funktion **Beratung** (Rolle „Beratungslehrkraft“: Kurswahlen pflegen, Stammdaten und Leistungen lesen). Seite „Kurswahl (Oberstufe)“: Kurswahlverfahren je Stufe (Zielschuljahr, Wahlschluss, Schienen, Fächerangebot mit LK-Möglichkeit); Wahlbogen für Schülerinnen und Schüler mit sofortiger Belegprüfung (Regel und Quelle; Belegfehler hindern das Speichern nicht, sie werden erklärt); Stand der Stufe für Stufenleitung und Beratung; Kursbildung mit CP-SAT (Kurse je Fach und Niveau nach Höchstgröße, je Kurs eine Schiene, keine Überschneidung, ausgeglichene Größen, Kollisionen statt Abbruch) und Übernahme als Kurs-Lerngruppen mit Mitgliedern und Unterricht (Wochenstunden laut Profil, Kopplung = Schiene, Lehrkraft-Vorschlag aus Lehrbefähigung). Seite „Wahlen (AG, Projekt)“: Wahlpflicht-, AG- und Projektwahlen mit Wünschen in Reihenfolge, faire Zuteilung (Kosten quadratisch im Wunschrang, Angebote unter Mindestzahl fallen aus), Übernahme als Lerngruppen. Demoschule „Städtisches Gymnasium Lindenbrück“ (fiktiv) mit EF und Q1. Offen: Abitur (FA-608), Kurswechsel nach der Bildung, Unterrichtsverteilung der Kurse von Hand |
