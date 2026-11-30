# FK-02 Personen, Familienmodell und Schullaufbahn

Stand: 22.11.2026 · Entwurf 1

## Kurzfassung

Personendaten sind bitemporal wie in VhsPerfekt: jede Angabe als versioniertes Merkmal, nie als überschreibbare Spalte. Darüber liegt das
**Familienmodell** als eigene, zeitlich versionierte Struktur aus Sorgebeziehungen mit Befugnissen, Sperren, Haushalten,
Bezugspersonen und Geschwisterbeziehungen. Es ist die **einzige Quelle** für alles, was Familien betrifft (Rechte, Zustellung,
Bestätigungsregeln, Abholung, Ermäßigungen; FA-214), und jede Ableitung kann sich erklären („3 € wegen Geschwisterkind Lena, 7c“).
Die Schullaufbahn ist eine Zeitleiste aus Zugehörigkeit und Klassenzugehörigkeiten je Schule.

## Bezug

- UC-201 bis UC-204, UC-207 bis UC-210 (UC-205 Phase 2; UC-206, UC-211 bis UC-215 in [FK-03](03-schuljahreswechsel.md))
- FA-201 bis FA-206, FA-208 bis FA-216; FA-1214 (Masernschutz als Merkmal); FA-3302 (Wahlrecht der Eltern aus dem Familienmodell, Phase 2); FA-3402 (Geschwister bei der Anmeldung)
- W1, W8, W11, W16; benachbart: [FK-01](01-identitaet-und-rechte.md), [FK-08](08-krankmeldung-und-elternkommunikation.md)

## Begriffe

| Begriff | Bedeutung |
| --- | --- |
| Person | Mensch in der Installation (Festlegung F1), mit stabiler Id und versionierten Angaben |
| Merkmal | versionierte Angabe einer Person mit Art aus Katalog (Landesprofil oder Schule): Staatsangehörigkeit, Herkunftssprache, Religion, Zuzugsjahr, Masernschutznachweis … |
| Zugehörigkeit | Person ↔ Schule mit Art und Gültigkeit (FK-00) |
| Schullaufbahn | Zeitleiste der Zugehörigkeit als Schüler/in: Aufnahme, Klassenzugehörigkeiten, Wiederholung, Überspringen, Abschluss, Abgang mit Grund |
| Sorgebeziehung | Kind ↔ Person mit Art des Sorgerechts, Befugnissen, Nachweis, Gültigkeit |
| Befugnis | einzelnes Recht aus einer Sorgebeziehung: Auskunft, Zustellung, Abholung, Zahlung, Einwilligung, Krankmeldung |
| Sperre | gerichtliche oder behördliche Einschränkung gegen eine Person in Bezug auf ein Kind: Auskunftssperre, Kontaktsperre, Abholverbot |
| Haushalt | Wohngemeinschaft mit Anschrift; Kind gehört einem oder (Wechselmodell) zwei Haushalten an |
| Bezugsperson | Person ohne Sorgerecht mit Funktion: Notfallkontakt (mit Reihenfolge), Abholberechtigte/r, weitere Kontaktperson |
| Geschwisterbeziehung | Kind ↔ Kind mit Art (leiblich, Halb-, Stief-, Pflegegeschwister), Herkunft (abgeleitet, bestätigt, extern mit Nachweis) |

## Fachliches Datenmodell

| Gegenstand | Wichtige Angaben | Zeitlichkeit |
| --- | --- | --- |
| Person | stabile Id | – |
| Personenname | Vorname(n), Rufname, Nachname, Geburtsname | bitemporal |
| Personenkern | Geburtsdatum, Geburtsort, Geschlecht (Schlüssel Landesprofil) | bitemporal |
| Merkmal | Person, Merkmalart, Wert (Werttyp der Art: Ja/Nein, Auswahl, Zahl, Datum, Text), Nachweis | bitemporal |
| Anschrift | Haushalt oder Person, Anschrift | bitemporal |
| Kontaktweg | Person, Art (Telefon mobil/fest/dienstlich, E-Mail), Wert, Verwendung (Notfall, Zustellung), Reihenfolge | bitemporal |
| Zugehörigkeit | Person, Schule, Art, Gültigkeit, Abgangsgrund (Schlüssel) | bitemporal |
| Klassenzugehörigkeit | Person, Klasse (Lerngruppe, FK-04), Gültigkeit, Anlass (Aufnahme, Versetzung, Wiederholung, Wechsel, Überspringen) | bitemporal |
| Beschäftigung | Person, Schule, Art (Lehrkraft, pädagogische Fachkraft, Verwaltung, Hausmeister …), Umfang, Abordnung von/an | bitemporal |
| Lehrbefähigung | Person, Fach, Art (Fakultas, fachfremd erteilbar), Nachweis | bitemporal |
| Sorgebeziehung | Kind, Person oder Organisation, Art, Gültigkeit, Nachweis | bitemporal |
| Befugnisabweichung | Sorgebeziehung, Befugnis, erteilt/entzogen, Grund | bitemporal |
| Sperre | Kind, gesperrte Person, Art, Gültigkeit, Aktenzeichen/Nachweis (Kategorie „sensibel“) | bitemporal |
| Organisation | Name, Art (Jugendamt, Träger, Einrichtung), Anschrift, Ansprechpersonen (Personen mit Funktion und Gültigkeit) (E5) | bitemporal |
| Haushalt | Id, Bezeichnung | – |
| Haushaltsmitgliedschaft | Haushalt, Person, Rolle (Kind, erwachsene Person), Anteil beim Wechselmodell (Hauptwohnung ja/nein) | bitemporal |
| Wechselrhythmus | Kind, Bezugstag (Beginn eines Zyklus, sein Wochentag ist der Wechseltag), Zykluslänge in Tagen (z. B. 14) – Klaus, 22.11.2026 | bitemporal |
| Wechselabschnitt | Kind, Tag im Zyklus (ab dem der Abschnitt gilt), Haushalt | bitemporal |
| Wechselausnahme | Kind, Haushalt, Grund; der Gültigkeitszeitraum ist der Ausnahmezeitraum (Ferienregelung, Tausch) und geht dem Rhythmus vor | bitemporal |
| Bezugsperson | Kind, Person, Funktion, Reihenfolge | bitemporal |
| Geschwisterbeziehung | Kind A, Kind B, Art, Herkunft, Nachweis (bei extern), bestätigt durch | bitemporal |
| Externe Schulzugehörigkeit | Person, Schulname/-nummer, Nachweis, Gültigkeit (nur für Geschwister an fremden Schulen, FA-212) | bitemporal |

```mermaid
flowchart LR
    Kind["Kind (Person)"] -->|Sorgebeziehung<br/>Art, Befugnisse| E1["Mutter"] & E2["Vater"]
    Kind -->|Bezugsperson<br/>Notfall 3, abholberechtigt| O["Oma"]
    Kind -->|Geschwister, leiblich| G["Lena (7c)"]
    E2 -.->|Sperre: Abholverbot| Kind
    H1["Haushalt Bergweg"] --- Kind & E1 & G
    H2["Haushalt Lindenstraße"] --- E2
```

Regeln zum Familienmodell:

- **R1** Die Art der Sorgebeziehung bestimmt die Standardbefugnisse (Tabelle unten); Abweichungen sind einzelne Befugnisabweichungen mit Grund, keine Kopie der Befugnisliste.
- **R2** Sperren gehen allen Befugnissen vor und wirken in allen Modulen (FA-213). Gezeigt wird nur „Besonderheit beim Sorgerecht“, die Details sehen Sekretariat und Schulleitung.
- **R3** Geschwister werden vorgeschlagen, wenn zwei Kinder in der Installation eine gemeinsame sorgeberechtigte Person oder eine gemeinsame Haushaltsmitgliedschaft haben; der Vorschlag wirkt erst nach Bestätigung durch das Sekretariat (Art wird dabei gewählt).
- **R4** Geschwister an fremden Schulen werden nur mit Nachweis und Gültigkeit erfasst (Schulbescheinigung, gültig bis Schuljahresende) und laufen danach automatisch aus; Erinnerung an die Eltern vier Wochen vorher.
- **R5** Jede Ableitung liefert eine **Begründungskette**: welche Beziehung, welche Art, welche Abweichung, welche Sperre, welcher Stichtag.
- **R6** Bei Volljährigkeit des Kindes enden zum Geburtstag die Befugnisse Auskunft, Zustellung, Einwilligung, Krankmeldung aus allen Sorgebeziehungen (⚑ prüfen); Bezugsperson-Funktionen (Notfallkontakt) bleiben.
- **R7** Das Familienmodell wird nie in Fachmodule kopiert (FA-214). Wer eine Nachricht bekommt, wird zum Versandzeitpunkt abgefragt und beim Versand eingefroren (Festlegung F6, FK-08).
- **R8** Stimmrecht in Mitwirkungsgremien ist eine Ableitung wie jede andere (FA-3302): Es wird zum Wahltag berechnet und im Wahlprotokoll nur als Zahl der Berechtigten und Stimmen eingefroren, nicht als gepflegte Liste. Wie zwei Sorgeberechtigte eine gemeinsame Stimme abgeben (eine/r für beide, Konflikt bei abweichender Stimme), legt das Landesprofil fest ⚑ prüfen.

### Standardbefugnisse je Art

| Art | Auskunft | Zustellung | Krankmeldung | Einwilligung | Zahlung | Abholung |
| --- | --- | --- | --- | --- | --- | --- |
| gemeinsames Sorgerecht | ja | ja | ja | ja | ja | ja |
| alleiniges Sorgerecht | ja | ja | ja | ja | ja | ja |
| Elternteil ohne Sorgerecht (als Bezugsperson) | nein ⚑ prüfen | nein | nein | nein | nein | nur wenn erfasst |
| Vormund / Pflegschaft, Amtsvormundschaft | ja | ja | ja | ja | ja | ja |
| Pflegeeltern mit Befugnissen | ja | ja | ja | nach Umfang | ja | ja |
| Erziehungsbeauftragte | nein | nein | ja | nein | nein | ja |

⚑ prüfen: Auskunftsrechte nicht sorgeberechtigter Elternteile (§ 1686 BGB) und Umfang der Befugnisse von Pflegeeltern (§ 1688 BGB).

### Ableitungen (Auskunftsfunktionen)

| Frage | Ergebnis mit Begründung | Genutzt von |
| --- | --- | --- |
| Wer darf über Kind K zu Stichtag T Auskunft bekommen? | Personen mit Befugnis Auskunft, minus Sperren | FK-01 (Rechte) |
| An wen geht Post für K? | Personen mit Befugnis Zustellung, je Haushalt gruppiert; bei Volljährigkeit K selbst | FK-08 |
| Wer muss bei Bestätigungsregel R bestätigen? | „mindestens einer“ / „alle“ aus der Zustellmenge; „Schüler/in selbst“ | FK-08 |
| Wer darf K abholen? | Sorgeberechtigte mit Befugnis Abholung, Bezugspersonen „abholberechtigt“, minus Abholverbote | Ganztag (Phase 3), Notfall (Phase 2) |
| Welche Notfallkontakte in welcher Reihenfolge? | Bezugspersonen „Notfall“ nach Reihenfolge, davor Sorgeberechtigte nach Erreichbarkeit | Notfall (Phase 2) |
| Hat K zu Stichtag T ein Geschwisterkind an Schule S? | bestätigte Geschwisterbeziehungen mit gültiger Zugehörigkeit bzw. externer Schulzugehörigkeit | Einsammlungen (Phase 2), Klassenbildung (FK-03) |
| Wer hat für K in Mitwirkungsgremien Stimmrecht (Klassenpflegschaft) und wie viele Stimmen? | Sorgeberechtigte mit Befugnis Auskunft zum Wahltag, minus Sperren; Stimmen je Kind nach Landesregel (Pilot NRW: eine Stimme je Kind, die die Eltern gemeinsam ausüben ⚑ prüfen; BW: Elternbeiratsverordnung ⚑ prüfen), bei mehreren Kindern in derselben Klasse je Kind; Wählbarkeit nach Landesregel | Wahlen (Phase 2, Modul 33) |
| Hat ein Bewerberkind Geschwister an der Schule? | wie Geschwisterfrage, Stichtag = Aufnahmestichtag | Aufnahmekriterien (FK-12) |
| Welche Haushalte erhalten einen gemeinsamen Brief? | Haushalte aller Empfänger, Geschwister zusammengefasst (FA-210, FA-815) | FK-08, FK-09 |

## Abläufe

### Neuaufnahme im Sekretariat (UC-201)

1. Daten kommen aus Online-Voranmeldung (FA-206, Phase 1), Import (FK-03) oder Erfassung am Tresen.
2. **Dublettenprüfung** (FA-205): gleicher Name und Geburtsdatum, ähnlicher Name (phonetisch) mit gleichem Geburtsdatum, gleiche Sorgeberechtigte. Treffer in anderen Schulen der Installation werden ohne deren Schuldaten gezeigt („Person existiert in der Installation“). Das Sekretariat wählt „dieselbe Person“ oder „andere Person“ (mit Grund, bleibt als Ausschluss gespeichert).
3. Person, Zugehörigkeit (gültig ab Aufnahmedatum), Merkmale und Familie erfassen; vorhandene Sorgeberechtigte (Geschwisterkind an der Schule) werden angeboten statt neu angelegt.
4. Geschwistervorschläge (R3) bestätigen.
5. Pflichtmerkmale des Landesprofils prüfen; fehlende werden Aufgaben mit Frist (z. B. Masernschutznachweis, FA-1214 ⚑ prüfen), nicht Blocker.
6. Folgeschritte: „Klasse zuordnen“ (Hauptschritt), „Masernschutznachweis anfordern“, „Einladungscodes für Eltern erzeugen“.

### Änderung ab Datum oder Korrektur (UC-203)

Wie VhsPerfekt: Die Maske fragt „Ändert sich etwas ab einem Datum?“ oder „War es schon immer so (Korrektur)?“, Standard ist Änderung ab heute,
Grund ist bei Korrektur Pflicht. Änderungen aus dem Elternportal (UC-809) sind Anträge, die das Sekretariat übernimmt (FA-810); die
Übernahme ist der Vorgang, der Antrag bleibt als Ereignis erhalten.

### Sorgerechtsänderung (UC-210)

1. Sekretariat erfasst die Änderung ab Datum (z. B. alleiniges Sorgerecht der Mutter ab 15.03., Beschluss liegt vor) mit Nachweis.
2. Das System zeigt vorab die **Wirkung**: Welche offenen Bestätigungen ändern sich, welche Zustellwege, welche Abholberechtigungen, welche Konten verlieren den Zugriff.
3. Nach dem Speichern: Ereignis „Familienbeziehung geändert“ → FK-08 rechnet offene Bestätigungen neu (bereits erteilte bleiben belegt), FK-01 entzieht abgeleitete Rechte, Klassenleitung erhält Hinweis ohne Details (UC-202).

### Klassenwechsel, Wiederholung, Überspringen (UC-204)

Klassenzugehörigkeit endet, neue beginnt ab Datum, Anlass aus Schlüssel. Folgeschritte: Stundenplan der Person prüfen, Gruppen und
Konten folgen automatisch (abgeleitet), Bücher/Geräte (Phase 3).

### Landesprogramm übernehmen und abgleichen (UC-207, FA-208)

1. Import einer Datei des Landesprogramms (Pilot NRW: SchILD-NRW, BW: ASV-BW; Format ⚑ prüfen) als Massenvorgang mit Vorschau (FK-00 R11).
2. Zuordnung über die Kennung des Landesprogramms, sonst über Dublettenprüfung.
3. Je Angabe ist konfiguriert, wer führend ist (Landesprogramm oder SchulPerfekt). Abweichungen bei SchulPerfekt-führenden Angaben werden nicht übernommen, sondern als Abweichungsliste gezeigt; bei Landesprogramm-führenden Angaben entsteht eine Änderung ab Datum mit Kanal „Import“.
4. Ergebnis: Bericht mit neu, geändert, unverändert, Abweichung, Fehler je Zeile.

## Rollen und Rechte

| Tätigkeit | Sekretariat | Schulleitung | Klassenleitung | Lehrkraft | Eltern |
| --- | --- | --- | --- | --- | --- |
| Stammdaten lesen | ja | ja | eigene Klasse | Name, Klasse, Foto der Lerngruppen | eigenes Kind |
| Stammdaten ändern | ja | ja | nein | nein | Antrag (UC-809) |
| Familienmodell lesen | ja | ja | Kontaktwege, Hinweis auf Besonderheit | Kontaktwege der Sorgeberechtigten | eigene Beziehungen |
| Sperren lesen | ja | ja | nur Hinweis | nur Hinweis | nein |
| Familienmodell ändern | ja | ja | nein | nein | nein |
| Laufbahn ändern | ja | ja | nein | nein | nein |

## Ereignisse und Wirkungen

- Löst aus: Zugehörigkeit begonnen/beendet, Klassenzugehörigkeit geändert, Familienbeziehung geändert, Merkmal geändert (für Statistik-Plausibilität, Phase 2).
- Empfängt: Volljährigkeit (Nachtlauf, FK-01), Schuljahreswechsel scharf geschaltet (FK-03).

## Wechselrhythmus und Notfall (Klaus, 22.11.2026; NFA-21)

- **Abgeleitet, nie gespeichert:** Wer an einem Tag laut Wechselmodell zuständig ist (Abholung, erster Ansprechpartner), ergibt sich zur Laufzeit:
  Ausnahme für den Tag, sonst Abschnitt des Rhythmus (Tag im Zyklus = Tage seit Bezugstag modulo Zykluslänge), dann die Erwachsenen dieses Haushalts.
- **Nur hervorheben:** Im Notfall zeigt SchulPerfekt immer **alle** Sorgeberechtigten und Bezugspersonen mit Telefonnummern; die laut Modell
  Zuständigen werden hervorgehoben, nie die anderen ausgeblendet. Sperren (z. B. Abholverbot) erscheinen als Warnung beim Kontakt, nicht als Lücke.
- **Fehlerhafte Daten:** Passt der Rhythmus nicht (kein Abschnitt, Haushalt ohne Erwachsene), wird nichts hervorgehoben – alle Kontakte bleiben sichtbar.
- Beispiel Mia: wochenweise im Wechsel ab Montag, 03.08.2026 (Woche 1 bei der Mutter, Woche 2 beim Vater), Ausnahme 24.–27.12. beim Vater.

## Grenzfälle und Beispiele

- **Wechselmodell:** Mia lebt je zur Hälfte bei Mutter (Bergweg) und Vater (Lindenstraße), gemeinsames Sorgerecht. Zwei Haushalte, Brief an beide; Bestätigungsregel „mindestens einer“ ist erfüllt, wenn einer bestätigt; beide sehen, wer bestätigt hat (FA-813).
- **Amtsvormundschaft:** Sorgebeziehung zum Jugendamt (Organisation mit Ansprechperson, E5); keine Haushaltsmitgliedschaft; Post an die Dienststelle.
- **Patchwork:** Ben (5a) und Lena (7c) haben dieselbe Mutter, verschiedene Väter → Halbgeschwister, vorgeschlagen über die Mutter. Bens Vater erhält Post nur für Ben.
- **Geschwister an fremder Schule:** Bruder am Gymnasium der Nachbarstadt, Schulbescheinigung bis 31.07. → Geschwisterbeziehung „extern“ gültig bis 31.07.; ab 01.08. ohne neuen Nachweis nicht mehr berücksichtigt; die Begründung nennt das.
- **Abholverbot:** Vater hat Abholverbot. Die Ganztagskraft sieht bei ihm „Abholung nicht erlaubt – Sekretariat/Schulleitung informieren“, nicht den Grund.

## Entscheidungen und offene Punkte

- Festlegung F1 (Person je Installation) gilt hier besonders: Familienbeziehungen sind schulübergreifend; Befugnisse wirken an allen Schulen des Kindes.
- Entschieden (E5): Organisationen (Jugendamt, Träger) sind ein eigener Gegenstand „Organisation“ mit Ansprechpersonen; Sorgebeziehung, Bezugsperson und Zustellung dürfen auf eine Person oder eine Organisation zeigen.
- ⚑ prüfen: Standardbefugnisse je Art (BGB; Schulgesetz des Landesprofils, Pilot NRW), Pflichtmerkmale und Masernschutz (IfSG).
