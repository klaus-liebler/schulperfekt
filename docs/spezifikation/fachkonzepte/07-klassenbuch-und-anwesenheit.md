# FK-07 Klassenbuch und Anwesenheit

Stand: 22.11.2026 · Entwurf 1

## Kurzfassung

Das Klassenbuch hängt an der Stundeninstanz (FK-04): Jede gehaltene Stunde hat einen Eintrag mit Thema, Hausaufgabe, Material und
Anwesenheit. Die Lehrkraft erfasst nur **Beobachtungen** („da“, „fehlt“, „15 Minuten zu spät“), vorbelegt mit allem, was schon bekannt
ist. **Erklärungen** (Krankmeldung, Beurlaubung, Fahrt, Befreiung, Entschuldigung) sind eigene Gegenstände aus anderen Abläufen. Ob eine
Fehlzeit entschuldigt ist, ergibt sich erst aus beidem, zur Laufzeit und nach Schulregel (Festlegung F2). So gibt es keine Konflikte,
wenn eine Krankmeldung nach der Offline-Erfassung eintrifft, und keine gezählten Fehlstunden, die veralten.

## Bezug

- UC-501 bis UC-505, UC-508 (UC-506, UC-507 Phase 2; UC-509 Phase 3); FA-501 bis FA-506, FA-509 (FA-507, FA-508, FA-511, FA-512 Phase 2; FA-510 Phase 3); vorbereitet: Lern-App-Aufgaben FA-1418, FA-1419
- W1, W4 (Anwesenheit des Tages), W7 (Fehlzeiten ins Zeugnis, Phase 2), W14, W19 (Langzeitaufgabe mit Lern-App, Phase 2)
- Benachbart: [FK-04](04-schuljahr-und-stundenplan.md), [FK-06](06-vertretungsplanung.md), [FK-08](08-krankmeldung-und-elternkommunikation.md), [FK-09](09-aufgaben-und-dokumente.md)

## Begriffe

| Begriff | Bedeutung |
| --- | --- |
| Stundeneintrag | Klassenbuchseite einer Stundeninstanz: Thema, Hausaufgabe, Material, Bemerkung, erfasst durch |
| Beobachtung | Anwesenheitsangabe der Lehrkraft je Person und Stundeninstanz: anwesend, abwesend, verspätet (Minuten), vorzeitig gegangen (ab), anwesend-nicht-teilnehmend |
| Erklärung | Grund für Abwesenheit aus anderem Ablauf: Krankmeldung, Beurlaubung, schulische Veranstaltung (Fahrt, Wettbewerb), Befreiung (Sport ärztlich), Entschuldigung (nachgereicht) |
| Fehlzeit | berechnete Abwesenheit je Stundeninstanz: Beobachtung „abwesend“ (oder Erklärung, die die Stunde abdeckt) mit Bewertung |
| Bewertung | offen (unerklärt), entschuldigt, unentschuldigt, schulisch veranlasst (zählt nicht als Fehlzeit) |
| Entschuldigungsfrist | Zeit, in der eine Entschuldigung nachgereicht werden kann (Schulregel ⚑ prüfen) |
| Attestpflicht | Schulregel oder Einzelanordnung, dass ab Tag n ein ärztliches Attest nötig ist ⚑ prüfen |
| Nachfrageschwelle | Zeitpunkt, bis zu dem unerklärtes Fehlen eine Nachfrage auslöst (Schulregel, z. B. Ende 2. Stunde) |

## Fachliches Datenmodell

| Gegenstand | Wichtige Angaben | Zeitlichkeit |
| --- | --- | --- |
| Stundeninstanz | siehe FK-04 | Ereignis |
| Stundeneintrag | Stundeninstanz, Thema, Material, Bemerkung, erfasst durch; Hausaufgaben als eigener Gegenstand „Aufgabe an Lerngruppe“ (siehe unten) | Ereignis, Korrektur als neues Ereignis mit Grund |
| Anwesenheitserfassung | Stundeninstanz, erfasst durch, Gerät, Zeitpunkt der Erfassung (Gerät) und des Eingangs (Server), Grundannahme „alle anwesend“ | Ereignis |
| Beobachtung | Anwesenheitserfassung, Person, Art, Minuten bzw. Uhrzeit | Teil der Erfassung |
| Erklärung | Person, Art, Zeitraum, Quelle (Verweis auf Krankmeldung, Beurlaubung, Veranstaltung, Befreiung, Entschuldigung), Status | gehört dem jeweiligen Quellablauf (FK-08, Phase 2 Modul 9) |
| Entschuldigung | Person, abgedeckte Fehlzeiten bzw. Zeitraum, eingereicht durch, Kanal, Attest ja/nein, angenommen/abgelehnt durch Klassenleitung | Ereignis |
| Abzeichnung | Klasse, Woche, Klassenleitung, Zeitpunkt; Prüfvermerk Schulleitung | Ereignis |

Gespeichert werden nur Beobachtungen und Erklärungen. **Fehlzeiten, Fehlstunden, Fehltage und Summen werden nie gespeichert**
(FK-00 R3), sondern zum Stichtag berechnet; für Zeugnisse (Phase 2) wird das Ergebnis im Dokument eingefroren.

## Bewertung einer Fehlzeit

Für Person P und Stundeninstanz S (Ergebnis mit Begründung, FK-00 R17):

1. Gibt es eine Beobachtung? Wenn „anwesend“ oder „verspätet“ → keine Fehlzeit (Verspätung wird getrennt gezählt). Wenn keine Erfassung vorliegt und eine Erklärung S abdeckt → Fehlzeit laut Erklärung (Vorbelegung, R2).
2. Deckt eine **schulische Veranstaltung** oder Befreiung S ab → „schulisch veranlasst“ bzw. „befreit“, keine Fehlzeit.
3. Deckt eine **Beurlaubung** (genehmigt) S ab → entschuldigt.
4. Deckt eine **Krankmeldung** S ab → nach Schulregel: entschuldigt, wenn die Meldung bis Unterrichtsbeginn bzw. bis zur Frist vorlag; sonst offen bis zur Entschuldigung (Schulregel mit diesem Standard, Entscheidung E1 ⚑ prüfen).
5. Deckt eine angenommene **Entschuldigung** S ab → entschuldigt (Attest, wenn Attestpflicht greift).
6. Ist die Entschuldigungsfrist abgelaufen → unentschuldigt; sonst offen.

## Regeln

- **R1** Die Anwesenheit wird als „alle anwesend“ plus Abweichungen erfasst; ein Klick genügt, wenn alles stimmt (FA-501, Ziel unter 5 Sekunden).
- **R2** Vorbelegung (FA-502): Wer laut Erklärung abwesend ist, erscheint in der Erfassung schon als „fehlt (krank gemeldet)“; die Lehrkraft kann ihn trotzdem als anwesend beobachten (Kind kam doch) – das ist eine Beobachtung, die Erklärung bleibt und wird nicht gelöscht; das Sekretariat erhält einen Hinweis, die Krankmeldung zu prüfen.
- **R3** Beobachtungen sind die Wahrnehmung der Lehrkraft und werden nie automatisch geändert. Korrektur nur durch die erfassende Lehrkraft, Klassenleitung oder Schulleitung, mit Grund.
- **R4** Offline (FA-503): Das Gerät hält Tagesplan, Lerngruppenlisten und Erklärungen des Tages vor; Erfassungen werden mit Gerätezeit gespeichert und beim Abgleich übertragen. Konflikte gibt es nur, wenn zwei Personen dieselbe Stundeninstanz erfassen: Dann gelten beide Erfassungen als Ereignisse, und je Person gilt die spätere Gerätezeit; die Klassenleitung sieht einen Hinweis „zwei Erfassungen“.
- **R5** Erfassungsberechtigt ist, wer zur Zeit der Stunde „unterrichtend“ oder „Vertretung in Stunde“ ist (FK-01 R4), zusätzlich Klassenleitung und Schulleitung. Erfassen ist ab 15 Minuten vor Beginn möglich und bis zum Ende des Folgetags ohne Grund, danach mit Grund (Schulregel).
- **R6** Nachfrage (FA-505, UC-504): Ist P zur Nachfrageschwelle in mindestens einer Stunde als abwesend beobachtet und ist keine Erklärung vorhanden, wird **einmal je Person und Tag** nachgefragt: Push/Mail an die Sorgeberechtigten mit Zustellbefugnis (FK-02) mit „Krankmeldung abgeben“ bzw. „Mein Kind ist unterwegs“; parallel eine Aufgabe im Korb des Sekretariats, die sich selbst schließt, sobald eine Erklärung eingeht (FK-09).
- **R7** Kommt nach der Nachfrage eine Krankmeldung, ist der Fall erledigt; kommt bis zur zweiten Schwelle (Schulregel, z. B. 10:30) nichts, eskaliert die Aufgabe zur Schulleitung (Kinderschutz-Hinweis: Fehlen ohne Nachricht ernst nehmen ⚑ prüfen).
- **R8** Hausaufgaben (FA-504, als „Aufgabe an Lerngruppe“) erscheinen im Schülerportal der Lerngruppe mit Frist; bei Volljährigen und Eltern nach Schulregel.
- **R9** Der Stundeneintrag einer Vertretungsstunde trägt die Vertretungslehrkraft; die Fachlehrkraft sieht ihn und den Arbeitsauftrag (FK-06) zusammen.

## Abläufe

### Stunde erfassen (UC-501, UC-502)

1. Lehrkraft öffnet „Jetzt“: die laufende oder nächste Stundeninstanz (aus Tagesplan inkl. Vertretung).
2. Liste mit Fotos (wenn Einwilligung), vorbelegt (R2), Hinweise ohne Details (Sperre, ab Phase 2 Notfallhinweis).
3. „Alle anderen da“ → Erfassung gespeichert (unter 300 ms, NFA-05), offline vorgemerkt.
4. Folgeschritt: „Thema und Hausaufgabe eintragen“ (Haupt), „Material hochladen“.

### Verspätung, Gehen, Befreiung (UC-503)

Verspätung mit Minuten; „vorzeitig gegangen ab 10:15“ erzeugt Beobachtung „abwesend“ für die Folgestunden nur, wenn die Lehrkraft
„geht nach Hause“ wählt (dann Hinweis an Sekretariat, ob Eltern informiert sind; Folgeschritt „Eltern informieren“). Sportbefreiung ist
eine Erklärung mit Zeitraum (Attest), die die Lehrkraft als „anwesend, nicht teilnehmend“ vorbelegt sieht.

### Entschuldigung bearbeiten (UC-505, FA-506)

1. Eltern reichen im Portal eine Entschuldigung zu offenen Fehlzeiten ein (Auswahl der Tage), optional mit Attest-Foto.
2. Klassenleitung sieht in „Was als Nächstes?“ die offenen Entschuldigungen, nimmt an oder lehnt mit Grund ab.
3. Fristablauf: Fehlzeiten werden unentschuldigt (berechnet), Klassenleitung erhält eine Liste; Folgeschritt „Gespräch anstoßen“ (Phase 2: Maßnahmen).

### Klassenbuchkontrolle (UC-508, FA-509)

Wöchentliche Sicht der Klassenleitung: Stunden ohne Eintrag, ohne Anwesenheit, offene Entschuldigungen; Abzeichnen. Fehlende Einträge
erzeugen nach Schulregel Erinnerungen an die jeweilige Lehrkraft (nicht an die Klassenleitung). Die Schulleitung sieht eine
Prüfansicht über alle Klassen mit Quote je Lehrkraft nur als Zahl.

## Hausaufgaben, Langzeitaufgaben und Lern-App-Aufgaben (Ausblick Phase 2)

Damit Phase 2 ohne Umbau des Datenmodells möglich ist (Vorgabe: Datenbank-Design möglichst nie mehr anfassen), wird die
Hausaufgabe schon in Phase 1 als eigener Gegenstand **Aufgabe an Lerngruppe** geführt, nicht als Textfeld des Stundeneintrags:

| Gegenstand | Wichtige Angaben | Zeitlichkeit | Phase |
| --- | --- | --- | --- |
| Aufgabe an Lerngruppe | Lerngruppe (oder einzelne Personen), gestellt in Stundeninstanz, Art (Hausaufgabe, Langzeitaufgabe, Lern-App-Aufgabe), Text, Frist, geschätzter Aufwand, Quelle (SchulPerfekt, Lern-App mit externer Kennung), Zielwert (z. B. 10 Bücher) | Ereignis, Änderung mit Grund | 1 (Hausaufgabe), 2 (Rest) |
| Zwischenstand | Aufgabe, Person, Wert (abgehakt, Anzahl, Punkte), Quelle (Schüler/in, Lehrkraft, Lern-App-Rückmeldung, Import), Zeitpunkt | Ereignis | 2 (FA-512, FA-1419) |

- **R10** Fortschritt und Erfüllung werden aus Zwischenständen berechnet (letzter Wert bzw. Summe je Art), nie gespeichert.
- **R11** Eine Langzeitaufgabe (FA-512) erscheint über ihre ganze Laufzeit in Schülerportal, Elternportal und Klassenbuchsicht der Lehrkraft mit Fortschrittsanzeige; Erinnerungen bei Rückstand sind Automatik nach FK-09. Die Übernahme in Notenbuch oder Zeugnisbemerkung ist ein Vorschlag an die Lehrkraft (Phase 2/3), keine Automatik.
- **R12** Lern-App-Aufgaben (FA-1418) sind Aufgaben mit Quelle „Lern-App“: angelegt in der App, wo die Schnittstelle es erlaubt, sonst als verlinkte Aufgabe; Rückmeldungen der App kommen als Zwischenstände mit Quelle „Lern-App“ (FA-1419). Die App erhält nur Pseudonym oder Vorname + Klassenkürzel (FA-1420).

## Rollen und Rechte

| Tätigkeit | Lehrkraft (unterrichtend/Vertretung) | Klassenleitung | Schulleitung | Sekretariat | Eltern | Schüler/in |
| --- | --- | --- | --- | --- | --- | --- |
| Anwesenheit erfassen | eigene Stunden | Klasse | ja | nein | – | – |
| Fehlzeiten sehen | eigene Lerngruppe, ohne Erklärungsdetails | Klasse mit Erklärungen | ja | Erklärungen erfassen | eigenes Kind | ab 14 eigene (Schulregel) |
| Entschuldigung annehmen | nein | ja | ja | nein | einreichen | ab 18 selbst |
| Stundeneintrag | eigene Stunden | lesen | lesen | – | Hausaufgaben (Schulregel) | Hausaufgaben |

Erklärungsdetails (z. B. Bemerkung der Eltern zur Krankheit) sind „sensibel“; die Fachlehrkraft sieht nur „entschuldigt“ bzw. „krank gemeldet“.

## Ereignisse und Wirkungen

- Empfängt: Schülerabwesenheit gemeldet/geändert/zurückgezogen (FK-08), Beurlaubung genehmigt (FK-08), Vertretungsplanstand freigegeben (FK-06), Planstand freigegeben (FK-04).
- Löst aus: Anwesenheit erfasst (Lagebild W4 in Phase 2: „anwesend heute“ je Person = letzte Beobachtung des Tages), Fehlen unerklärt bis Schwelle (Nachfrage, Aufgabe), Hausaufgabe veröffentlicht, Erinnerung fehlender Eintrag.
- W1 vollständig: Krankmeldung um 7:10 → Vorbelegung → Lehrkraft sieht nur unerklärt Fehlende → Nachfrage automatisch → Fehlzeiten berechnet für Zeugnis.

## Bedienung

- Mobil zuerst; ein Daumen-Klick „alle da“; Abweichung per Tipp auf das Foto, langes Drücken für Verspätung.
- Offline-Hinweis dezent („3 Erfassungen warten auf Netz“), nie blockierend.
- Erklärte Sperre: „Anwesenheit kann nicht mehr ohne Grund geändert werden (älter als ein Tag).“
- „Was als Nächstes?“ für Lehrkräfte: fehlende Einträge der Woche; für Klassenleitungen: offene Entschuldigungen, Abzeichnung.

## Grenzfälle und Beispiele

- **Krankmeldung kommt nach der Erfassung** (Kind fehlt in der 1. Stunde, Mutter meldet um 8:20): Beobachtung bleibt „abwesend“, Erklärung kommt hinzu, Bewertung wird nach Schulregel entschuldigt oder offen; keine Änderung der Erfassung, kein Konflikt.
- **Kind ist krank gemeldet, kommt aber zur 3. Stunde**: Lehrkraft beobachtet „anwesend“, Erklärung bleibt; Stunden 1–2 entschuldigt (wenn beobachtet abwesend), Hinweis ans Sekretariat „krank gemeldet, aber anwesend ab 3. Std.“.
- **Klasse auf Fahrt**: Stundeninstanzen entfallen oder werden zu Fahrt-Erklärungen für alle Teilnehmenden; nicht mitfahrende Kinder erscheinen in der Betreuungsgruppe (Phase 2, Modul 9).
- **Zwei Lehrkräfte im Teamteaching** erfassen dieselbe Stunde offline unterschiedlich: R4.
- **Volljährige Schülerin** entschuldigt sich selbst (FK-01 Volljährigkeit).

## Entscheidungen und offene Punkte

- Festlegung F2 (Beobachtung und Erklärung getrennt).
- Entschieden (E1, E3): Krankmeldung bis Unterrichtsbeginn zählt als entschuldigt; Nachfrage standardmäßig am Ende der 2. Stunde, Eskalation zur Schulleitung um 10:30; beides Schulregeln.
- ⚑ prüfen: Entschuldigungsfristen, Attestpflicht, Einsichtsalter von Schüler/innen in eigene Fehlzeiten (Pilot NRW: SchulG NRW § 43; BW: SchG BW und Schulbesuchsverordnung ⚑).
