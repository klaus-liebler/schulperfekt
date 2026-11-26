# FK-05 Planungsmodell und Optimierer

Stand: 22.11.2026 · Entwurf 1

## Kurzfassung

Vertretungsplan, Stundenplan, Klassenbildung, Klausur-, Aufsichts- und Sprechtagsplan sind dieselbe Art Problem: Dinge auf Zeiten,
Personen und Räume verteilen, unter harten Bedingungen und mit weichen Zielen. SchulPerfekt löst sie mit **einer** Schicht (FA-322):
Ein **Planungsmodell** besteht aus Regeln, die aus einem festen **Bausteinkatalog** stammen und jeweils ihre Quelle nennen. Die KI
übersetzt natürlichsprachliche Wünsche und Konzepte in Bausteine mit Parametern, ein Mensch bestätigt sie. Ein deterministischer
**Prüfer** entscheidet über Zulässigkeit, ein austauschbarer **Löser** optimiert, und jede Entscheidung im Ergebnis ist begründet.
Phase 1 nutzt die Schicht für die Vertretung (kleines Problem, ein Tag), Phase 3 für den Stundenplan.

## Bezug

- FA-403 bis FA-406, FA-410, FA-413 (Phase 1); FA-311 bis FA-322 (Phase 3); FA-219, FA-226 bis FA-229 (Klassenbildung); UC-403, UC-2201, UC-309 bis UC-314
- W2, W15; benachbart: [FK-06](06-vertretungsplanung.md), [FK-10](10-ki-assistenz.md), [FK-04](04-schuljahr-und-stundenplan.md)

## Begriffe

| Begriff | Bedeutung |
| --- | --- |
| Planungsaufgabe | Art des Problems: Vertretung (Tag/Zeitraum), Stundenplan (Schuljahr/Abschnitt), Klassenbildung, später Klausur, Aufsicht, Sprechtag, Kurswahl |
| Entscheidung | was der Löser festlegt; je Planungsaufgabe fest definiert (Vertretung: je offenem Fall eine Maßnahme; Stundenplan: je Unterrichtsstunde Zeitfenster und Raum) |
| Baustein | Regeltyp aus dem Katalog mit benannten Parametern, Bedeutung in Klartext und Prüflogik (z. B. `NichtVerfuegbar(Person, Wochentag, Zeitfenster-Spanne)`) |
| Regel | ein Baustein mit Werten, Härte (hart/weich), Gewicht, Gültigkeit, Geltungsbereich (welche Planungsaufgaben), Quelle, Status |
| Quelle | woher die Regel kommt: Landesprofil, Schulregel, Satz im Stundenplankonzept, Wunsch von Lehrkraft L, Stundentafel, Raumdaten |
| Wunsch / Restriktion | natürlichsprachlicher Text einer Lehrkraft, aus dem eine oder mehrere Regeln entstehen |
| Modellfassung | eingefrorene Menge aktiver Regeln für einen Lauf (Planstand des Modells) |
| Prüfer | deterministische Prüfung aller harten Regeln und Grundbedingungen auf einem Ergebnis |
| Löser | Verfahren, das Entscheidungen sucht (exakt: MILP/CP-SAT; heuristisch: Simulated Annealing, Tabu-Suche, LNS; regelbasiert für kleine Fälle) |
| Lauf | eine Ausführung: Modellfassung, Datenstand, Verfahren, Startwert, Dauer, Ergebnis, Kennzahlen |
| Verletzung | nicht erfülltes weiches Ziel im Ergebnis, mit Gewicht und betroffener Person |
| Fairnesskonto | über Läufe und Jahre fortgeschriebene Belastung je Person (Vertretungen, ungeliebte Lagen, verletzte Wünsche) |

## Grundbedingungen und Bausteinkatalog

Grundbedingungen sind immer hart und nicht abschaltbar; sie stehen nicht als Regeln im Modell, sondern im Prüfer:

- niemand an zwei Orten zugleich (Lehrkraft, Lerngruppe, Raum)
- abwesende Personen und gesperrte Räume werden nicht eingeplant
- nur Personen mit Zugehörigkeit und Beschäftigung zum Zeitpunkt
- Kalender: keine Stunden an unterrichtsfreien Tagen
- rechtliche Grenzen aus dem Landesprofil, soweit als hart markiert (⚑ prüfen je Regel)

Bausteinkatalog (Auszug, Phase 1 fett):

| Baustein | Parameter | Typische Quelle |
| --- | --- | --- |
| **NichtVerfuegbar** | Person, Wochentage, Zeitfenster-Spanne, Gültigkeit | Lehrkraft („dienstags erst ab der 3.“) |
| **UngernFach** | Person, Fach | Lehrkraft („ungern Sport vertreten“) |
| **HoechstensJeTag / JeWoche** | Person oder Gruppe, Art (Vertretungen, Stunden), Zahl | Schulregel, Teilzeit |
| **FachgleichBevorzugt** | – | Schulregel („Fachvertretung vor fachfremd“) |
| **KlassenleitungBevorzugt** | – | Schulregel |
| **LerngruppeKennt** | – | Schulregel („wer die Klasse unterrichtet, zuerst“) |
| **TeilzeitSchonen** | Faktor | Schulregel |
| **KeineFreistundeErzeugen** | Person | Lehrkraft, Schulregel |
| **Stabilitaet** | Gewicht je geänderter freigegebener Zuordnung | immer bei Neuplanung (FA-410) |
| **VertretungsartVorrang** | Reihenfolge (Vertretung, Zusammenlegung, EVA, Entfall) je Jahrgang | Schulregel (z. B. „Klasse 1–4 nie Entfall“ in der Grundschule, „Klasse 5/6 nie Entfall“ in der Sekundarstufe) |
| NichtInRandstunde | Fach, Jahrgänge | Stundenplankonzept |
| Doppelstunde | Fach/Fächergruppe, Jahrgänge, Anzahl oder „alle“ | Stundenplankonzept |
| HoechstensSpringstunden | Person, Zahl je Tag/Woche | Lehrkraft, Fairnessmodell |
| FreierTag | Person, Wunschtag(e) | Lehrkraft (Teilzeit) |
| RaumMerkmal | Fach/Fächergruppe, Merkmal, Jahrgänge – Löser wählt einen Raum der Gruppe; Nutzungszeiten der Räume gelten hart (FA-325) | Raumdaten, Hallenbelegungsplan |
| FachTaeglich | Fach/Fächergruppe, Jahrgänge (an so vielen Tagen wie Wochenstunden, höchstens jeden Tag) | Stundenplankonzept |
| NichtHintereinander | Fächergruppe, Jahrgänge (zwei verschiedene Fächer der Gruppe nicht direkt nacheinander) | Stundenplankonzept |
| NichtNachStunde, NichtInStunden | Fach/Fächergruppe, Stunde bzw. Stunden, Jahrgänge (z. B. Hauptfächer vormittags, Sport nicht in der 1. Stunde) | Stundenplankonzept |
| FachHoechstensJeTag, NichtAnFolgetagen | Fach/Fächergruppe, Anzahl, Jahrgänge (gleichmäßig über die Woche verteilen; ersetzt „VerteilungUeberWoche“) | Stundenplankonzept |
| GemeinsamGetrennt | Personen, zusammen/getrennt | Klassenbildung (Geschwister) |
| Freundeswunsch | Kind, gewünschtes Kind, Rang, gegenseitig ja/nein | Anmeldung (FK-12), Elterngespräch |
| MindestensEinWunschErfuellt | Kinder (alle des Jahrgangs), hart oder weich | Schulentscheidung je Klassenbildung |
| Trennung | Kind A, Kind B (immer hart, vertraulich) | Grundschulgutachten, Elterngespräch |
| VerteilenHoechstens | Gruppe (z. B. Wiederholer, Förderbedarf), Zahl je Klasse | Schulregel |
| Kapazitaet | Klasse/Profil, Plätze | Klassenvorgabe, Aufnahmeverfahren |
| Ausgewogen | Merkmal (Geschlecht, Förderbedarf, Herkunftsschule), Toleranz | Klassenbildung |

**Festlegung F4:** Die KI formuliert nur aus diesem Katalog. Passt ein Wunsch in keinen Baustein, wird er als „nicht abbildbar“ mit
Erklärung zurückgegeben und als Freitext-Hinweis für die planende Person gespeichert (sie sieht ihn, der Löser nicht). Neue Bausteine
entstehen durch Entwicklung mit Tests, nicht durch die KI.

## Regeln

- **R1** Jede Regel hat genau eine Quelle; Regeln ohne Quelle gibt es nicht. Die Quelle wird in jeder Begründung genannt.
- **R2** Der Status einer Regel: vorgeschlagen (KI) → bestätigt (Urheber/in) → angenommen, abgeschwächt (anderes Gewicht, weich statt hart) oder verworfen (planende Rolle, mit Grund). Nur angenommene und abgeschwächte Regeln sind aktiv.
- **R3** Wünsche von Lehrkräften sind standardmäßig **weich**. Hart werden sie nur, wenn sie auf einer Tatsache beruhen, die die Schulleitung bestätigt (Teilzeit mit festem freien Tag, Abordnung an eine andere Schule).
- **R4** Gewichte sind Stufen (gering, mittel, hoch, sehr hoch) mit festen Zahlen je Schule, nicht frei wählbare Zahlen; das hält Modelle vergleichbar und erklärbar.
- **R5** Jeder Lauf ist reproduzierbar: Modellfassung, Datenstand (Wissenszeit), Verfahren, Startwert werden gespeichert (FA-317).
- **R6** Kein Ergebnis wird angezeigt, bevor der Prüfer jede harte Regel und Grundbedingung bestätigt hat (FA-405). Findet der Prüfer einen Verstoß, ist das ein Fehler des Lösers, wird protokolliert und das Ergebnis verworfen.
- **R7** Die Planung funktioniert ohne KI (FA-413): Regeln lassen sich auch direkt aus dem Katalog per Formular anlegen; der Löser braucht keine KI.
- **R8** Lehrkräfte sehen nur ihre eigenen Regeln und deren Erfüllung (FA-324); die planende Rolle sieht alle; Gründe für harte Regeln (z. B. „Abordnung“) sind sensibel.

## Abläufe

### Wunsch formulieren und bestätigen (UC-403, UC-2201, FA-403)

1. Lehrkraft schreibt: „Dienstags erst ab der 3. Stunde, weil ich mein Kind zur Kita bringe. Ungern Sport vertreten.“
2. Die KI erhält den Text **ohne Namen** (Pseudonym, FK-10), den Bausteinkatalog und das Zeitraster und liefert strukturiert:
   - `NichtVerfuegbar(L_07, Di, 1–2)` weich, Gewicht hoch, Klartext „Dienstags in der 1. und 2. Stunde möglichst nicht“
   - `UngernFach(L_07, Sport)` weich, Gewicht mittel, Klartext „Möglichst keine Sportvertretung“
   - Hinweis: „Der Grund ‚Kita‘ wird nicht gespeichert.“ (Begründungen der Lehrkraft verlassen das Gerät nicht als Regelinhalt)
3. Das System prüft die Ausgabe gegen den Katalog (Parameter gültig, Zeitfenster existieren) und zeigt die Klartexte.
4. Lehrkraft bestätigt, ändert (z. B. Gewicht) oder verwirft je Regel.
5. Die planende Rolle sieht die Regel im Modell, kann sie annehmen, abschwächen, verwerfen (R2); die Lehrkraft wird informiert.

Folgeschritt: „Meine Regeln ansehen“; für die Planung: „Alle neuen Wünsche prüfen“ (in „Was als Nächstes?“).

### Lauf (gemeinsam für alle Planungsaufgaben)

1. **Modellfassung bilden:** aktive Regeln mit Gültigkeit zum Planungszeitraum und Geltungsbereich der Aufgabe.
2. **Vorprüfung:** Widersprüche zwischen harten Regeln ohne Lösen erkennen (z. B. zwei Personen exklusiv im selben Raum zur selben Zeit).
3. **Lösen:** Verfahren nach Aufgabengröße: Vertretung eines Tages exakt (Zuordnungsproblem mit wenigen hundert Kandidaten, Ziel < 60 s, NFA-05); Stundenplan Heuristik für Startlösung, exakte Verbesserung von Ausschnitten (FA-316).
4. **Prüfen:** Prüfer bestätigt harte Regeln (R6).
5. **Begründen:** je Entscheidung die ausschlaggebenden Regeln (siehe unten); Verletzungen weicher Ziele mit Gewicht und betroffener Person.
6. **Kennzahlen:** Zielwert, Anzahl Verletzungen je Stufe, Fairness je Person, Änderungen gegenüber freigegebenem Stand.
7. Ergebnis ist ein **Entwurf**; Freigabe in der jeweiligen Planungsaufgabe (FK-06, später Stundenplan).

### Unlösbarkeit (FA-318)

Findet der Löser keine Lösung, ermittelt der Prüfer eine kleinste widersprüchliche Menge harter Regeln und Grundbedingungen und
erklärt sie in Klartext: „Frau K. ist nur Di–Do verfügbar (Abordnung, Schulleitung) + 3 Doppelstunden Chemie in Q1 + einziger
Chemieraum Di–Do belegt.“ Dazu Lockerungsvorschläge mit Wirkung („Doppelstunde Chemie Q1 als weiches Ziel: lösbar, 1 Verletzung“).
In der Vertretung heißt Unlösbarkeit fast immer „nicht genug Personal“; dann schlägt der Löser die Maßnahmen mit dem geringsten
Schaden vor (Betreuung, Zusammenlegung, EVA, Entfall nach VertretungsartVorrang), was immer lösbar ist.

### Begründung einer Entscheidung (FA-406)

Für jede Entscheidung vergleicht das System die gewählte Alternative mit den nächstbesten: „Frau K. (Mathe, frei in der 3. Std., bisher
1 Vertretung diese Woche) statt Herrn B. (Mathe, frei, aber bereits 3 Vertretungen) und Frau S. (fachfremd).“ Die Begründung wird aus den
Regeln erzeugt, nicht von der KI erfunden; die KI darf sie sprachlich glätten, der Inhalt bleibt die Regelliste (FK-10 R4).

## Klassenbildung

Entscheidung: je Kind genau eine Klasse. Besonderheiten gegenüber Vertretung und Stundenplan:

- **Gewichtung der Freundeswünsche:** Ein erfüllter gegenseitiger Wunsch zählt höher als ein einseitiger (Stufe „sehr hoch“ statt „hoch“), ein Wunsch mit Rang 1 höher als Rang 2. Das Ziel „mindestens ein Wunsch je Kind“ ist ein eigenes Ziel über allen Wünschen eines Kindes; als hartes Ziel ist es eine Bedingung, deren Unerfüllbarkeit die Vorprüfung mit den betroffenen Kindern erklärt (FA-226, FA-318).
- **Offene Wünsche** (Kind nicht angemeldet) erzeugen keine Regel; sie erscheinen nur im Erfüllungsbericht als „nicht erfüllbar“.
- **Vertrauliche Regeln:** Trennungen und ihre Quellen sind im Modell nur für Schulleitung und Koordination lesbar; Begründungen gegenüber anderen Rollen nennen sie nicht („aus vertraulichem Grund“, FA-227).
- **Kennzahlen** für den Erfüllungsbericht (FA-229): erfüllte Wünsche je Klasse und gesamt, Anteil Kinder mit mindestens einem erfüllten Wunsch, Ausgewogenheit je Merkmal, Wiederholer je Klasse.
- Der Lauf ist reproduzierbar (R5), damit zwei Trockenläufe des Schuljahreswechsels vergleichbar bleiben (FK-03).

## Fairness

| Kennzahl | je | Phase |
| --- | --- | --- |
| Vertretungen (Woche, Halbjahr), Mehrarbeit | Lehrkraft | 1 (Zählung), 3 (Gewicht im Löser, FA-411) |
| Springstunden, Randstunden, Unterrichtstage, Tagesbelastung | Lehrkraft | 3 |
| Wunscherfüllungsquote (gewichtet) | Lehrkraft | 1 (Vertretung), 3 (Stundenplan) |
| Hauptfächer in Randstunden, Nachmittagsunterricht | Klasse | 3 |

Das Fairnesskonto (FA-313) ist eine berechnete Sicht über die gespeicherten Läufe und freigegebenen Pläne, kein gepflegter Wert.

## Rollen und Rechte

| Tätigkeit | Lehrkraft | Vertretungsplanung | Stundenplanung | Schulleitung |
| --- | --- | --- | --- | --- |
| eigene Wünsche formulieren, bestätigen | ja | ja | ja | ja |
| Regeln aller sehen | nein | Vertretungsregeln | alle | alle |
| Regeln annehmen/abschwächen/verwerfen | nein | Vertretungsregeln | Stundenplanregeln | alle |
| Schulregeln pflegen | nein | nein | nein | ja |
| Lauf starten | nein | Vertretung | Stundenplan, Klassenbildung | alle |

## Grenzfälle und Beispiele

- Widersprüchliche Wünsche zweier Lehrkräfte (beide montags frei) sind weich und gleich gewichtet; das Fairnesskonto entscheidet über die Jahre (wer dieses Jahr zurücksteckt, wird nächstes bevorzugt).
- Die KI übersetzt „nie vor 9 Uhr“ für eine Schule mit 7:55-Beginn in `NichtVerfuegbar(…, Mo–Fr, 1–1)`; die Klartextanzeige „nicht in der 1. Stunde (7:55–8:40)“ lässt die Lehrkraft den Unterschied erkennen.
- Eine Lehrkraft schreibt „nicht mit Herrn X in einer Klasse“: personenbezogen über Dritte, kein Baustein → „nicht abbildbar“, Hinweis an Schulleitung nur, wenn die Lehrkraft das ausdrücklich will.
- Ausfall des KI-Dienstes: Formulareingabe (R7); bereits bestätigte Regeln bleiben aktiv.

## Entscheidungen und offene Punkte

- Festlegung F4 (Bausteinkatalog).
- Offen (Anforderungen „Optimierer“): Bibliothek für exakte Verfahren (OR-Tools CP-SAT, HiGHS; Lizenz und Anbindung ⚑ prüfen). Für Phase 1 reicht ein exaktes Zuordnungsverfahren für die Vertretung; Vorschlag: Prototyp mit CP-SAT.
- Die Modellsprache (FA-314) ist fachlich die Liste der Regeln mit Bausteinen; eine Textform zum Lesen und Versionieren wird im Architekturdokument festgelegt.
