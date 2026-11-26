# FK-03 Schuljahreswechsel mit Trockenlauf

Stand: 22.11.2026 · Entwurf 1

## Kurzfassung

Der Schuljahreswechsel ist ein geführter Assistent mit neun Schritten, der beliebig oft als **Trockenlauf** in einer abgeschotteten
Probekopie läuft und erst nach Vier-Augen-Freigabe **scharf geschaltet** wird. Fachlich ist er nichts Besonderes: Er erzeugt nur
bitemporale Änderungen mit Gültigkeit ab Stichtag (Klassenzugehörigkeit ab 01.08., Abgang zum 31.07.). Darum kann er Wochen vor dem
Stichtag scharf geschaltet werden, der Echtbetrieb merkt bis zum 01.08. nichts, und Rückgängig ist bis dahin ein gewöhnlicher
Korrekturvorgang (Festlegung F3).

## Bezug

- UC-206, UC-211 bis UC-215; FA-207, FA-217 bis FA-225; FA-219, FA-226 bis FA-229 (Klassenbildung mit Wünschen, Wiederholern, Erfüllungsbericht); FA-3409 (Übernahme aus dem Aufnahmeverfahren)
- W16, W8, W18; benachbart: [FK-12](12-schulanmeldung-und-aufnahme.md), [FK-02](02-personen-und-familie.md), [FK-04](04-schuljahr-und-stundenplan.md), [FK-00](00-grundlagen.md#ausführungskontext-postausgang-und-trockenlauf)

## Begriffe

| Begriff | Bedeutung |
| --- | --- |
| Wechselvorhaben | ein Schuljahreswechsel einer Schule von Schuljahr A nach B, mit Stichtag und Stand je Schritt |
| Schritt | einer der neun Assistentenschritte; hat Eingaben, Prüfungen und einen Stand (offen, bearbeitet, geprüft) |
| Trockenlauf | Ausführung aller Schritte in der Probekopie mit Nummer, Zeitstempel, Eingabestand und Bericht |
| Probekopie (Schattenschuljahr) | abgeschotteter Datenstand der Schule im Ausführungskontext „Trockenlauf“; der Echtbetrieb läuft unverändert |
| Befund | Ergebnis einer Plausibilitätsprüfung: blockierend, Warnung, Hinweis |
| Prüfauftrag | Klassenliste an eine künftige Klassenleitung mit Rückmeldung „passt“ oder Anmerkung |
| Scharfschaltung | Übernahme des freigegebenen Trockenlaufs als ein zusammenhängender Vorgang |
| Rückgängig-Frist | Zeit, in der die Scharfschaltung als Ganzes zurückgenommen werden kann |

## Die neun Schritte

| Nr. | Schritt | Eingaben | Ergebnis | Blockierende Befunde (Beispiele) |
| --- | --- | --- | --- | --- |
| 1 | Neuanmeldungen importieren | aufgenommene Kinder aus dem Aufnahmeverfahren (FK-12, ohne Neuerfassung), Online-Voranmeldungen, CSV/Excel mit gespeicherter Spaltenzuordnung, Landesformat, Übergaben abgebender Schulen | neue Personen und Familien, Zugehörigkeit ab Stichtag | Pflichtfeld fehlt, ungeklärte Dublette |
| 2 | Abgänge und Schulwechsel | Abgangsliste, Abschlussjahrgang | Zugehörigkeit endet zum Stichtag−1, Abgangsgrund | Abgangsgrund fehlt |
| 3 | Versetzung, Wiederholung | Konferenzbeschlüsse (Phase 2 aus Modul 6, bis dahin Erfassung im Schritt) | Ziel-Jahrgang je Schüler/in | Beschluss fehlt |
| 4 | Klassen- und Gruppenbildung | Regeln (Größe, Freundes- und Trennungswünsche, Geschwister, Wiederholer, Förderbedarf, Geschlecht, Herkunftsschule, Religion/Ethik), optional Optimierer (FK-05); siehe [unten](#klassenbildung-schritt-4) | Klassenzugehörigkeiten ab Stichtag, Erfüllungsbericht | Kind ohne Klasse, hartes Wunschziel nicht erfüllbar |
| 5 | Klassenleitungen (auch Teams) und Räume | Vorschlag aus Vorjahr (Klasse wandert mit, Team bleibt Team) | Klassenleitungszuordnung, Klassenraum ab Stichtag | Klasse ohne Klassenleitung |
| 6 | Folgewirkungen prüfen | – | Liste: Konten, Gruppen, Geräte, Schulbücher, Lernplattform, Elterninformationen | – |
| 7 | Trockenlauf | Stand der Schritte 1–6 | Bericht (siehe unten) | – |
| 8 | Kontrolle | Bericht, Prüfaufträge, Stichproben | Rückmeldungen, Korrekturen | offene blockierende Befunde |
| 9 | Scharf schalten | zwei Freigaben, Zeitpunkt | Vorgang „Schuljahreswechsel“ | letzter Trockenlauf nicht aktuell oder mit blockierenden Befunden |

Schritte 1–5 lassen sich in beliebiger Reihenfolge bearbeiten; der Assistent zeigt den Fortschritt (FA-3208) und erscheint unterbrochen in
„Was als Nächstes?“ (FK-11).

## Klassenbildung (Schritt 4)

Die Klassenbildung ist eine Planungsaufgabe der gemeinsamen Planungsschicht ([FK-05](05-planungsmodell-und-optimierer.md#klassenbildung)).
Sie verteilt die Kinder eines Jahrgangs (Neuaufnahmen, Versetzte, Wiederholer, Zugänge) auf Klassen bzw. Profilklassen.

| Gegenstand | Wichtige Angaben | Zeitlichkeit |
| --- | --- | --- |
| Freundeswunsch | Kind, gewünschtes Kind (oder Name, solange nicht zuordenbar), Rang, Quelle (Anmeldung FK-12, Elterngespräch), Status (zugeordnet, offen) | bitemporal (gilt für ein Wechselvorhaben) |
| Trennungswunsch | Kind A, Kind B, Quelle (Grundschulgutachten, Elterngespräch), erfasst durch; Kategorie „sensibel“ | bitemporal |
| Klassenwunsch | Kind, Klasse bzw. Profil, Grund (z. B. Wiederholer möchte in die Klasse eines Freundes) | bitemporal |
| Klassenvorgabe | Klasse, Kapazität, Profil, Standort, Anteil Plätze für Wiederholer | Teil des Wechselvorhabens |
| Klassenvorgabeleitung | geplante Klasse, Person, Funktion (Leitung, Stellvertretung); mehrere Leitungen = Teamklassenleitung, ein Team wandert als Team mit | Teil des Wechselvorhabens |

Regeln:

- **R4** Je Kind höchstens n Freundeswünsche (Schulregel, z. B. 2). Ein Wunsch auf ein Kind, das (noch) nicht angemeldet ist, bleibt „offen“ und zählt im Erfüllungsbericht als „nicht erfüllbar“, nicht als „nicht erfüllt“ (FA-226).
- **R5** Gegenseitige Wünsche (A wünscht B und B wünscht A) werden erkannt und höher gewichtet; das Ziel „jedes Kind mit mindestens einem erfüllten Wunsch“ wählt die Schule je Wechselvorhaben als hart oder weich (FA-226).
- **R6** Trennungswünsche sind immer hart und vertraulich: Nur Schulleitung und Koordination sehen sie; im Bericht an Klassenleitungen und im Lauf-Protokoll erscheinen sie nur als „Regel erfüllt“ (FA-227).
- **R7** Wiederholer sind eine eigene Gruppe: Sie werden über die Klassen verteilt (Ziel „höchstens k je Klasse“), ihr Klassenwunsch ist ein weiches Ziel, und sie belegen Kapazität. Die erwarteten Wiederholer mindern die freien Plätze im Aufnahmeverfahren (FA-228, FK-12 R2).
- **R8** **Erfüllungsbericht** (FA-229) nach jedem Lauf: Anteil erfüllter Wünsche je Klasse und gesamt, gegenseitige Wünsche getrennt, Kinder ohne erfüllten Wunsch mit Begründung aus der Planungsschicht („Wunsch Lena: Klasse 5b voll durch Profil Musik“). Eltern erfahren nach der Scharfschaltung nur „Ihr Wunsch wurde erfüllt / nicht erfüllt“, nie die Wünsche anderer.
- **R9** Kommen die Kinder aus dem Aufnahmeverfahren, sind Freundeswünsche, Profilwunsch, Religion/Ethik und Geschwister bereits erfasst; Schritt 4 liest sie, ohne sie zu kopieren (FA-3409).

## Trockenlauf

Ablauf (UC-213):

1. Das System legt eine Probekopie der Schule an (Stand: Echtdaten zum Startzeitpunkt) und führt darin alle Schritte als echte Vorgänge im Ausführungskontext „Trockenlauf“ aus.
2. Alle Folgewirkungen laufen ebenfalls, bis zum Postausgang; dieser sammelt sie als „würde versendet“ (FK-00 F5). Keine Konten, keine Mails, keine Push-Nachrichten, keine Schnittstellen (FA-220).
3. Plausibilitätsprüfungen laufen auf dem Ergebnis.
4. Der Bericht wird eingefroren (Dokument mit Prüfsumme) und erhält eine Laufnummer.

**Bericht** (FA-222):

| Teil | Inhalt |
| --- | --- |
| Änderungsbericht | je Person: woher, wohin (Klasse alt → neu), neu, geht; je Klasse: Größe, Geschlechterverhältnis, Förderbedarf, Klassenleitung, Raum |
| Folgewirkungen | Konten neu/gesperrt, Gruppen geändert, Elterninformationen (Anzahl und Musterbrief), Geräte und Bücher (ab Phase 3) |
| Befunde | blockierend / Warnung / Hinweis, je mit Sprung in den Schritt zum Beheben |
| Postausgang | was versendet würde, als Liste mit Stichproben |
| Vergleich | Unterschied zum vorigen Lauf („+3 Kinder in 5b, Befund ‚5c über Höchstgröße‘ behoben“) (FA-221) |

Regeln:

- **R1** Ein Trockenlauf verändert keine Echtdaten; die Probekopie wird nach der Scharfschaltung bzw. nach einer Aufbewahrungsfrist (Schulregel, Standard 90 Tage) gelöscht, der Bericht bleibt.
- **R2** Nach jeder Änderung an einem Schritt ist der letzte Trockenlauf „veraltet“; Scharf schalten verlangt einen aktuellen Lauf.
- **R3** Echtdaten, die sich während der Kontrolle ändern (neue Aufnahme im Juni), machen den Lauf ebenfalls veraltet; der Assistent zeigt, was sich geändert hat.

## Kontrolle (UC-214)

- Prüfaufträge an die künftigen Klassenleitungen: Klassenliste mit Hinweisen (Geschwister, Wunschpartner erfüllt/nicht erfüllt, Förderbedarf als Anzahl, nicht namentlich, wenn die Rolle es nicht erlaubt). Rückmeldung „passt“ oder Anmerkung; Anmerkungen werden Aufgaben für das Sekretariat.
- Stichproben: Das System schlägt zehn Personen vor, die besonders viele Änderungen haben, zum Nachsehen.
- Alle blockierenden Befunde müssen behoben oder mit Grund als „bewusst so“ markiert sein (nur Warnungen können quittiert werden, blockierende nicht).

## Scharf schalten (UC-215)

1. Zwei verschiedene Personen mit der Rolle Schulleitung bzw. einer von der Schulleitung freigegebenen Rolle bestätigen mit zweitem Faktor (FA-223).
2. Wahl: sofort oder geplant (z. B. 01.08. 00:00, oder sofort vorausdatiert).
3. Vor der Übernahme: Sicherungspunkt der Schule (FA-224).
4. Übernahme als **ein Vorgang** „Schuljahreswechsel 2027/28“: alle Änderungen aus dem Lauf werden in die Echtdaten geschrieben, mit Gültigkeit ab Stichtag. Wird vor dem Stichtag scharf geschaltet, gilt bis zum 31.07. weiter alles Alte (Festlegung F3).
5. Folgewirkungen werden gestaffelt ausgeführt (FA-225), jeweils mit Protokoll und in „Heute automatisch erledigt“:
   - am Tag der Scharfschaltung: nichts nach außen; interne Planung (Unterrichtsverteilung für das neue Jahr kann beginnen)
   - am Stichtag 01.08.: abgeleitete Rollen und Gruppen gelten automatisch (keine Aktion nötig), Konten neuer Personen „vorbereitet“, Zugangsbrief-Aufgaben
   - ab Stichtag nach Plan der Schule: Elterninformationen (Klasse, Klassenleitung), Konten Abgänger nach Übergangsfrist sperren, Schnittstellen
6. Abschlussbericht mit Rückgängig-Frist.

**Rückgängig** (FA-224):

| Zeitpunkt | Möglichkeit |
| --- | --- |
| vor dem Stichtag, nichts nach außen | Rücknahme des ganzen Vorgangs: alle Versionen des Vorgangs werden ersetzt (Korrektur „Schuljahreswechsel zurückgenommen“) |
| nach ersten Wirkungen nach außen | Rücknahme nur noch der nicht wirksam gewordenen Teile; Hinweis, welche Wirkungen draußen sind (z. B. 412 Elternbriefe) |
| danach | gezielte Korrekturen je Person (Klassenwechsel mit Grund) |

Der Sicherungspunkt dient nur dem technischen Notfall; fachlich wird nie auf ihn zurückgesetzt, weil Vorgänge nach der Scharfschaltung
sonst verloren gingen.

## Rollen und Rechte

| Tätigkeit | Sekretariat | Schulleitung | künftige Klassenleitung | Systemverwaltung |
| --- | --- | --- | --- | --- |
| Schritte 1–6 bearbeiten | ja | ja | nein | nein |
| Trockenlauf starten | ja | ja | nein | nein |
| Bericht lesen | ja | ja | eigene Klasse | nur Folgewirkungen technisch |
| Prüfauftrag beantworten | – | – | ja | – |
| Scharf schalten | nein (kann zur Freigabe geben) | ja, zwei Personen | nein | nein |

## Ereignisse und Wirkungen

- Löst aus: Schuljahreswechsel scharf geschaltet; danach die normalen Ereignisse je Person (Zugehörigkeit begonnen/beendet, Klassenzugehörigkeit geändert), zeitlich zum Stichtag.
- Nutzt: Familienmodell (Geschwister bei Klassenbildung), Landesprofil (Abgangsgründe, Jahrgänge), Optimierer (FK-05, optional für Schritt 4).

## Bedienung

- Assistent mit Schrittleiste, Zwischenspeichern, Wiederaufnahme; jeder blockierende Befund mit Sprung zur Behebung.
- Erklärte Sperre „Scharf schalten“: „Bitte zuerst einen neuen Trockenlauf starten – seit Lauf 4 wurden 3 Aufnahmen geändert.“
- Folgeschritte nach Lauf: „Bericht prüfen“ (Haupt), „Prüfaufträge senden“; nach Scharfschaltung: „Abschlussbericht“, „Rückgängig-Frist beachten“.
- Tour „Schuljahreswechsel“ in der Übungsumgebung (FK-11) mit Beispielschule, damit das Sekretariat den Ablauf vor dem Sommer übt.

## Grenzfälle und Beispiele

- Ein Kind wird am 20.07., nach der Scharfschaltung, noch für Klasse 5 angemeldet: normale Neuaufnahme mit Klassenzugehörigkeit ab 01.08.; kein neuer Wechsellauf nötig.
- Nachprüfung im August verändert Versetzung: gezielter Klassenwechsel mit Gültigkeit ab 01.08. als Korrektur mit Grund „Nachprüfung bestanden“.
- **Freundeswünsche im Dreieck:** Mia wünscht Lena, Lena wünscht Ben, Ben wünscht Mia; keiner ist gegenseitig. Mit dem harten Ziel „mindestens ein Wunsch“ landen alle drei in derselben Klasse, wenn dort Platz ist; sonst meldet die Vorprüfung, welches Kind ohne Wunsch bliebe, und schlägt „weich“ vor.
- **Trennungswunsch gegen Freundeswunsch:** A wünscht B, ein Trennungswunsch A–B liegt vor; der Trennungswunsch gewinnt (R6), A erscheint im Bericht als „Wunsch nicht erfüllbar“ ohne Grund, die Begründung sieht nur die Schulleitung.
- Zwei Läufe ergeben unterschiedliche Klassenbildungen (Optimierer mit anderem Startwert): Der Vergleich zeigt die Unterschiede; der Startwert ist im Lauf gespeichert, Läufe sind reproduzierbar (FA-317).
- Die Schule hat zwei Standorte und bildet Klassen standortbezogen: Klassen tragen Standort; Regel „Geschwister am selben Standort“ als weiches Ziel.

## Entscheidungen und offene Punkte

- Festlegung F3: vorausdatierte Änderungen statt Stichtagsumschaltung.
- Offen für die Architektur: Probekopie als Datenbankkopie der Schule oder als Überlagerung; Anforderung fachlich: vollständige Abschottung, gleiche Fachlogik, Laufzeit für 2.000 Schüler/innen unter 5 Minuten (NFA-18, Entscheidung E7).
