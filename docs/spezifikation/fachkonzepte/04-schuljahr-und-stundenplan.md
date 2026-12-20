# FK-04 Schuljahr, Lerngruppen und Stundenplan

Stand: 22.11.2026 · Entwurf 1

## Kurzfassung

Das Schuljahr liefert den Kalender (welche Tage Unterricht haben) und die Zeitraster (wann Stunden liegen). Lerngruppen (Klassen, Kurse,
Teilgruppen) und der Unterricht (wer unterrichtet welche Lerngruppe in welchem Fach mit wie vielen Stunden) bilden die
Unterrichtsverteilung. Der Stundenplan ist ein **versionierter Planstand**, in Phase 1 importiert, ab Phase 3 selbst erzeugt (FK-05).
Aus Kalender, gültigem Stundenplan und freigegebenen Vertretungen entsteht für jeden Tag der **Tagesplan**; jede Stunde darin hat eine
stabile Kennung, die **Stundeninstanz**, auf die Klassenbuch, Vertretung und Lagebild verweisen.

## Bezug

- UC-301 bis UC-305, UC-307; FA-301 bis FA-305, FA-307 (Phase 0–1); Planer FA-306, FA-311 ff. in [FK-05](05-planungsmodell-und-optimierer.md); vorbereitet für Phase 3: Materialreservierung je Stunde und gesperrte Geräte (UC-1009, FA-1009, FA-1010)
- W1, W2, W4, W15; benachbart: [FK-06](06-vertretungsplanung.md), [FK-07](07-klassenbuch-und-anwesenheit.md), [FK-03](03-schuljahreswechsel.md)

## Begriffe

| Begriff | Bedeutung |
| --- | --- |
| Schuljahr | Zeitraum (in NRW und BW 01.08.–31.07.) mit Abschnitten (Halbjahre, ggf. Quartale) |
| Kalendertag-Art | Unterrichtstag, Ferien, Feiertag, beweglicher Ferientag, unterrichtsfreier Tag (Konferenz, Fortbildung, pädagogischer Tag), Sondertag (z. B. Projekttag, Kurztag) |
| Zeitraster | Folge von Zeitfenstern (1. Stunde 8:00–8:45, große Pause …); eine Schule kann mehrere haben (Sek I, Oberstufe, Kurztag) |
| Zeitfenster | Unterrichtsstunde oder Pause im Raster mit Nummer, Beginn, Ende |
| Lerngruppe | Klasse, Kurs, Teilgruppe (Religion, Sport getrennt), AG, Förderkurs; hat Mitglieder mit Gültigkeit |
| Klasse | Lerngruppe mit Klassenleitung (eine Person oder ein Team), Jahrgang, Klassenraum; jede Schülerin, jeder Schüler hat höchstens eine Klasse je Stichtag |
| Fach | aus Landesprofil (Kürzel, Statistikschlüssel) plus schulische Fächer |
| Stundentafel | Soll-Wochenstunden je Fach und Jahrgang (Landesprofil + Schulprofil) |
| Unterricht | Lerngruppe(n) × Fach × Lehrkraft/-kräfte × Wochenstunden; Grundeinheit der Unterrichtsverteilung |
| Kopplung | mehrere Unterrichte zur selben Zeit (Religion/Ethik-Band, Kursschiene) |
| Planstand | eine Fassung des Stundenplans mit Gültigkeit, Status und Herkunft (Import, Planer, Handänderung) |
| Planeintrag | Unterricht × Wochentag × Zeitfenster × Raum × Wochenregel (jede Woche, A-/B-Woche) |
| Tagesplan | berechnete Sicht: alle Stunden eines Tages nach Kalender, Planstand und Vertretungen |
| Stundeninstanz | eine konkrete Stunde: Datum × Zeitfenster × Unterricht; stabile Kennung, auch wenn sie entfällt oder verlegt wird |

## Fachliches Datenmodell

| Gegenstand | Wichtige Angaben | Zeitlichkeit |
| --- | --- | --- |
| Schuljahr, Abschnitt | Schule, Name, von/bis | Planstand (Kalender wird freigegeben) |
| Kalendereintrag | Datum bzw. Zeitraum, Art, Bezeichnung, betroffene Lerngruppen (alle oder Auswahl), Herkunft (Ferienkalender, Feiertagsberechnung, Schule), Kennung aus der Kalenderdatei | Planstand |
| Zeitraster, Zeitfenster | Name, Nummer, Beginn, Ende, Art (Stunde, Pause) | bitemporal |
| Rasterzuordnung | Lerngruppe oder Jahrgang × Wochentag → Zeitraster | bitemporal |
| Fach | Kürzel, Name, Landesschlüssel | bitemporal |
| Stundentafel | Schulform, Jahrgang, Fach, Wochenstunden, Herkunft | bitemporal |
| Lerngruppe | Art, Name, Jahrgang, Standort, Schuljahr | bitemporal |
| Lerngruppenmitgliedschaft | Lerngruppe, Person, Gültigkeit; für Klassen = Klassenzugehörigkeit (FK-02) | bitemporal |
| Klassenleitung | Klasse, Person, Funktion (Leitung, Stellvertretung), Gültigkeit; je Klasse und Person eine gültige Version. Mehrere Personen mit Funktion „Leitung“ bilden eine **Teamklassenleitung** mit gleichen Rechten (Klaus, 22.11.2026) | bitemporal |
| Raum | Standort, Name, Art, Plätze, Merkmale (Fachraum Chemie, barrierefrei) | bitemporal |
| Raumverfügbarkeit | Raum, Wochentag, Beginn, Ende, Quelle (z. B. Hallenbelegungsplan); ohne Einträge immer nutzbar (FA-325) | bitemporal |
| Fächergruppe | Name, Fächer (z. B. „Hauptfächer“ = D, M) für Regeln des Stundenplankonzepts (FA-326) | bitemporal |
| Lagerort | Raum, übergeordneter Lagerort, Bezeichnung (Schrank 3, Fach 2); Baum unter dem Raum, für Sammlungen ab Phase 3 | bitemporal |
| Unterricht | Schuljahr, Fach, Lerngruppe(n), Lehrkraft/-kräfte mit Anteil, Wochenstunden, Kopplung | bitemporal |
| Planstand | Schuljahr, Nummer, gültig ab/bis, Status (Entwurf, freigegeben, abgelöst), Herkunft, Vorgänger | Planstand |
| Planeintrag | Planstand, Unterricht, Wochentag, Zeitfenster, Raum, Wochenregel | Teil des Planstands |
| Stundeninstanz | Datum, Zeitfenster, Unterricht, Planstand der Entstehung | Ereignis (entsteht bei erster Verwendung) |

Mitgliedschaften in Kursen werden nicht aus Klassen kopiert: Eine Kurszugehörigkeit kann aus der Klasse **abgeleitet** sein (Klasse 7b
nimmt geschlossen an Mathe 7b teil) oder **ausdrücklich** sein (Französisch 7 gemischt aus 7a–7c). Abgeleitete Mitgliedschaften folgen
Klassenwechseln automatisch (FK-00 R3).

## Regeln

- **R1** Höchstens ein Planstand ist an einem Tag gültig; ein neuer freigegebener Planstand löst den alten ab seinem Gültigkeitsbeginn ab (UC-305), der alte bleibt abrufbar.
- **R2** Stundeninstanzen werden deterministisch aus Datum, Zeitfenster und Unterricht gebildet. Sie werden gespeichert, sobald etwas auf sie verweist (Klassenbucheintrag, Vertretung, Anwesenheit), und tragen dann den Planstand ihrer Entstehung (FK-00 R4).
- **R3** Ändert ein neuer Planstand eine bereits gespeicherte, zukünftige Stundeninstanz (Stunde fällt weg), bleiben Verweise erhalten; das System zeigt „Stunde existiert im neuen Plan nicht mehr“ und bietet Übertragen (z. B. vorbereitete Arbeitsaufträge) an.
- **R4** Unterricht an Tagen der Art Ferien, Feiertag, beweglicher Ferientag, unterrichtsfreier Tag entsteht nicht; Sondertage können für ausgewählte Lerngruppen gelten (Klasse 9 im Praktikum).
- **R5** Ferien kommen aus der amtlichen Kalenderdatei (FA-328), gesetzliche Feiertage werden für das Bundesland des Landesprofils berechnet, die Schule ergänzt; ein Import ersetzt nur diese beiden Herkünfte, nie Einträge der Schule; bewegliche Ferientage zählen gegen die Höchstzahl des Landesprofils (⚑ prüfen), Überschreitung ist ein blockierender Befund.
- **R6** Soll/Ist der Unterrichtsverteilung (FA-304) wird berechnet: Ist je Lehrkraft = Summe der Anteile ihres Unterrichts; Soll aus Beschäftigung (Deputat, Ermäßigungen in Phase 3); je Klasse Ist gegen Stundentafel.
- **R7** Die Stundeninstanz ist auch der Anker für Reservierungen ab Phase 3 (Material und Versuche je Stunde, FA-1010; Raumbuchung Modul 10). Reservierungen verweisen auf die Stundeninstanz und nicht auf Datum und Uhrzeit, damit eine Verlegung durch Vertretung oder Planstand sie mitnimmt bzw. als „Stunde verlegt“ meldet (R3).
- **R8** Öffnet eine Lehrkraft eine Stunde mit reserviertem oder im Raum vorgesehenem Gerät, das gesperrt ist (Defekt, überfällige Prüfung, FA-1008, FA-1009), zeigt die Stunde einen Warnhinweis mit Grund und Ersatzvorschlag; die Sperre selbst gehört zur Sammlung (Phase 3), der Tagesplan liest sie nur.

## Abläufe

### Schuljahr anlegen (UC-301)

1. Schulleitung legt das Schuljahr an (Schuljahreswechsel, FK-03); die landesweiten gesetzlichen Feiertage werden berechnet und gelten sofort als Kalenderstand 1.
2. Ferien importieren (FA-328): Kalenderdatei (.ics) des Landes von der Ferienseite der KMK hochladen. Übernommen werden Zeiträume, die das Schuljahr berühren, auf das Schuljahr zugeschnitten. Die Vorschau vergleicht mit dem letzten Kalenderstand (über die Kennung aus der Datei, sonst über Name und Zeitraum): neu, geändert, fällt weg; dazu nicht lesbare Termine und Feiertage, die nur in einem Teil des Landes gelten. Die Datei ersetzt alle früher importierten Ferien des Schuljahres. Ohne Unterschied entsteht kein neuer Stand; eine Datei ohne Ferien im Schuljahr wird abgelehnt.
3. Ergänzen von Hand: bewegliche Ferientage, unterrichtsfreie Tage (Konferenz, Fortbildung, pädagogischer Tag), Zeugnistermine, Sondertage.
4. Prüfung (R5), dann Freigabe als Planstand „Kalender 2027/28“.
5. Folgeschritt: Terminkalender veröffentlichen (Portal, iCal).

### Stundenplan importieren (UC-304, FA-305)

1. Stundenplanung lädt den Export des Stundenplanprogramms (Untis XML/GPU ⚑ prüfen) und wählt „gültig ab“.
2. Zuordnung über Schlüssel: Lehrkraftkürzel → Person, Klassenname → Lerngruppe, Fachkürzel → Fach, Raumname → Raum. Unbekannte Schlüssel werden zum Zuordnen angezeigt; Zuordnungen werden gespeichert und beim nächsten Import wiederverwendet.
3. Das System erzeugt einen **Planstand-Entwurf** und vergleicht mit dem gültigen Planstand: neue, entfallene, verschobene Stunden, Raumwechsel, Lehrkraftwechsel.
4. Prüfungen: Doppelbelegung von Lehrkraft, Lerngruppe oder Raum; Stunden außerhalb des Zeitrasters; Unterricht ohne Unterrichtsverteilung (wird dabei angelegt bzw. ergänzt); Abweichung von der Stundentafel als Warnung.
5. Freigabe → Ereignis „Planstand freigegeben“; Folgeschritt: Betroffene benachrichtigen (nur Personen mit Änderungen, mit Zusammenfassung „Ab 01.02.: Mathe Di 3. Std. statt Do 5. Std.“).

Wiederholter Import mit demselben „gültig ab“ ersetzt den Entwurf; nach Freigabe entsteht ein neuer Planstand, nie eine Kopie mit Dubletten (FA-305).

### Persönlicher Plan und Kalenderabo (UC-307, FA-307)

Jede Person sieht ihren Tagesplan (Lehrkraft: eigene Stunden inkl. Vertretungen; Schüler/in: Lerngruppen; Eltern: je Kind) mit hervorgehobenen
Änderungen von heute und morgen. Das Kalenderabo (iCal) enthält nur Fach, Lerngruppe, Raum und Kürzel, keine Gründe; der Link ist
persönlich und widerrufbar.

### Monitor und Raumschild (FA-307, FA-412)

Dienstkonten „Monitor“ zeigen den Tagesplan einer Schule bzw. eines Raums ohne Anmeldung einer Person; nur Kürzel, Klassen, Räume, Fächer.

## Rollen und Rechte

| Tätigkeit | Schulleitung | Stundenplanung | Lehrkraft | Schüler/in, Eltern |
| --- | --- | --- | --- | --- |
| Kalender pflegen, freigeben | ja | Entwurf | lesen | lesen (Termine) |
| Zeitraster, Räume | ja | ja | lesen | – |
| Unterrichtsverteilung | ja | ja | eigene lesen | – |
| Planstand importieren | ja | ja | – | – |
| Planstand freigeben | ja | wenn Schulregel | – | – |
| Tagesplan lesen | alle | alle | alle Lerngruppen (Kürzel) | eigene |

## Ereignisse und Wirkungen

- Löst aus: Kalender freigegeben, Planstand freigegeben, Klassenleitung geändert, Lerngruppenmitgliedschaft geändert.
- Empfängt: Schuljahreswechsel scharf geschaltet (FK-03), Vertretungsplan freigegeben (für den Tagesplan, FK-06), Raum gesperrt (Phase 3, Modul 11).

## Bedienung

- Tagesplan zeigt je Stunde ein Symbol für Änderung, Entfall, Vertretung; Klick öffnet die Stundeninstanz (Klassenbuch, Material).
- Erklärte Sperre: „Planstand kann nicht freigegeben werden: 2 Doppelbelegungen (Raum 204, Di 3. Std.).“
- Folgeschritte nach Freigabe: „Betroffene benachrichtigen“ (Haupt), „Unterschiede als PDF“.

## Grenzfälle und Beispiele

- **Halbjahreswechsel:** Planstand 2 gilt ab 01.02.; Klassenbucheinträge vom Januar verweisen weiter auf Planstand 1.
- **A-/B-Woche:** Planeintrag mit Wochenregel; der Kalender legt fest, welche Woche A ist (Ferienwochen zählen nicht ⚑ Schulregel).
- **Kopplung Religion/Ethik:** drei Unterrichte, ein Zeitfenster; Schüler/innen sind über Teilgruppen zugeordnet, nicht über die Klasse.
- **Stundenplan ändert sich mitten in der Woche** (neue Lehrkraft ab Mittwoch): Planstand gültig ab Mittwoch; bereits geplante Vertretungen für Do/Fr bleiben und werden auf Konflikte geprüft (FK-06 R6).

## Entscheidungen und offene Punkte

- Stundeninstanzen nur bei Bedarf speichern (R2) statt alle Stunden des Schuljahres im Voraus (vermeidet Neuberechnung bei jedem Planstand).
- ⚑ prüfen: Untis-Exportformate und Lizenzfragen; Höchstzahl beweglicher Ferientage (Pilot NRW); Zeitraster von „Schule von acht bis eins“ und Offener Ganztagsschule (Betreuungszeiten vor und nach dem Unterricht) ⚑ prüfen.
- **Kurzprüfung Kalendereintrag (20.12.2026):** dritte Normalform erfüllt. Bewusste Redundanz: Jeder Kalenderstand hält alle Einträge, auch die berechenbaren Feiertage, weil eine freigegebene Fassung sich nie ändert. Offen: `FuerAlle` ist aus `KalendereintragLerngruppe` ableitbar; diese Tabelle beschreibt noch niemand. Sobald Einträge für einzelne Lerngruppen kommen, `FuerAlle` entfernen und die Zuordnungen in jeden neuen Kalenderstand mitnehmen.
- Entschieden (E6): beliebig viele Zeitraster je Schule, Zuordnung je Jahrgang bzw. Lerngruppe und Wochentag.
