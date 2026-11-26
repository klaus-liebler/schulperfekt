# FK-06 Vertretungsplanung

Stand: 22.11.2026 · Entwurf 1

## Kurzfassung

Abwesenheiten von Lehrkräften, Lerngruppen und Räumen erzeugen **offene Fälle**: Stundeninstanzen ohne Lehrkraft, mit frei gewordener
Lehrkraft oder ohne Raum. Für einen Tag oder Zeitraum berechnet die Planungsschicht (FK-05) einen **Vorschlag**, der jeden Fall mit
einer Maßnahme (Vertretung, Entfall, Verlegung, Raumtausch, Zusammenlegung, Betreuung, EVA) und einer Begründung belegt. Die
berechtigte Rolle prüft, ändert und gibt frei; dann entsteht ein **Vertretungsplanstand** des Tages, alle Betroffenen werden
informiert, alle Anzeigen aktualisiert. Spätere Änderungen planen nur die offenen Fälle neu und lassen Freigegebenes möglichst stehen.
„KI-Vertretungsplanung“ heißt: Die KI formuliert die Wünsche als Regeln, entschieden wird deterministisch.

## Bezug

- UC-401 bis UC-408 (UC-409 Phase 3, UC-410 Phase 2); FA-401 bis FA-410, FA-412 bis FA-414 (FA-411 Phase 3)
- W2, W6, W17; benachbart: [FK-05](05-planungsmodell-und-optimierer.md), [FK-04](04-schuljahr-und-stundenplan.md), [FK-07](07-klassenbuch-und-anwesenheit.md)

## Begriffe

| Begriff | Bedeutung |
| --- | --- |
| Abwesenheit | Person, Lerngruppe oder Raum ist in einem Zeitraum nicht verfügbar; mit Art und Status |
| Abwesenheitsart | Lehrkraft: krank, Fortbildung, Klassenfahrt/Ausflug, Dienstgeschäft, Prüfung, Sonderurlaub, Elternzeit …; Lerngruppe: Fahrt, Praktikum, Exkursion; Raum: gesperrt (Schlüssel des Landesprofils für die Statistik) |
| Offener Fall | Stundeninstanz, die eine Maßnahme braucht, mit Ursache |
| Freigesetzte Stunde | Stunde, in der eine Lehrkraft frei wird (Lerngruppe auf Fahrt) – Ressource für Vertretung, kein Fall |
| Maßnahme | Vertretung, Entfall, Verlegung (auf anderen Tag/Stunde), Raumtausch, Zusammenlegung, Betreuung, EVA (eigenverantwortliches Arbeiten mit Aufgabe) |
| Vorschlag | Ergebnis eines Laufs: Maßnahme je Fall mit Begründung, Verletzungen, Kennzahlen |
| Vertretungsplanstand | freigegebene Fassung der Maßnahmen eines Tages; Nummer je Tag (Stand 1 um 7:05, Stand 2 um 9:50) |
| Arbeitsauftrag | Material und Aufgabe der abwesenden Lehrkraft zu einer Stundeninstanz |

## Fachliches Datenmodell

| Gegenstand | Wichtige Angaben | Zeitlichkeit |
| --- | --- | --- |
| Abwesenheit | Betroffene/r (Person, Lerngruppe, Raum), Art, von/bis (Zeitpunkt oder Zeitfenster), Status (gemeldet, genehmigt, abgelehnt, zurückgezogen), gemeldet durch, Kanal, Bemerkung (sensibel) | bitemporal (Zeitraum kann korrigiert werden: früher gesund) |
| Genehmigung | Abwesenheit, Entscheidung, durch, Zeitpunkt | Ereignis |
| Offener Fall | berechnet aus Abwesenheiten und Tagesplan, nicht gespeichert | – |
| Vorschlag (Lauf) | siehe FK-05 Lauf | Ereignis |
| Vertretungsplanstand | Schule, Datum, Nummer, Status, freigegeben durch/um | Planstand |
| Maßnahme | Planstand, Stundeninstanz, Art, Lehrkraft, Raum, Ziel (bei Verlegung, Zusammenlegung), Begründung, Statistikschlüssel, Hinweis an Lerngruppe | Teil des Planstands |
| Arbeitsauftrag | Stundeninstanz, Text, Dateien, erstellt durch, Kenntnisnahme der Vertretung | Ereignis |

Offene Fälle werden nicht gespeichert, sondern immer neu berechnet (FK-00 R3): Tagesplan des Datums minus Maßnahmen des gültigen
Vertretungsplanstands, geschnitten mit Abwesenheiten.

## Regeln

- **R1** Eine Krankmeldung einer Lehrkraft gilt ohne Genehmigung sofort; planbare Abwesenheiten (Fortbildung, Sonderurlaub) wirken erst nach Genehmigung auf die Planung, werden aber vorher als „beantragt“ angezeigt.
- **R2** Jede Stunde im Zeitraum einer Abwesenheit wird geprüft: Unterricht, und ab Phase 2 Aufsichten und Klausuraufsichten (UC-410).
- **R3** Lerngruppen-Abwesenheit (Klasse auf Fahrt) macht Stunden zu freigesetzten Stunden ihrer Lehrkräfte; begleitende Lehrkräfte haben eine eigene Abwesenheit „Fahrt“ (W6).
- **R4** Der Löser muss jeden offenen Fall belegen; Entfall ist eine Maßnahme, keine Lücke (immer lösbar, FK-05).
- **R5** Bei Neuplanung (UC-408) bleiben Maßnahmen des freigegebenen Stands erhalten, außer sie sind ungültig geworden (Vertretungslehrkraft jetzt selbst abwesend) oder ihr Ändern verbessert das Ergebnis über die Stabilitätsgrenze; jede Änderung an Freigegebenem wird im Vorschlag markiert.
- **R6** Ein neuer Stundenplan-Planstand oder eine geänderte Abwesenheit prüft künftige freigegebene Maßnahmen; ungültige werden zu offenen Fällen mit Hinweis „Vertretung wurde ungültig“.
- **R7** Vergangene Stunden werden nie neu geplant; Korrekturen an vergangenen Maßnahmen (wer hat wirklich vertreten) sind Korrekturvorgänge mit Grund, für Statistik und Mehrarbeit.
- **R8** Eltern und Schüler/innen sehen nur die Änderung („Mathe entfällt“, „Vertretung durch BRA, Raum 204“), nie die Art der Abwesenheit (FA-414). Im Kollegium wird nur „abwesend“ angezeigt (Festlegung F7).
- **R9** Monitor und Raumschild zeigen nur Kürzel, Lerngruppen, Räume und die Maßnahme (FA-412).
- **R10** Die Art der Maßnahme bestimmt den Statistikschlüssel (Landesprofil ⚑ prüfen); er wird beim Freigeben mitgespeichert, damit die Ausfallstatistik (Phase 2) nicht nachträglich deuten muss.

## Ablauf: der Morgen (W2)

```mermaid
sequenceDiagram
    participant L as Lehrkraft (App)
    participant S as SchulPerfekt
    participant V as Vertretungsplanung
    participant B as Betroffene
    L->>S: 6:30 krank, heute und morgen
    S->>S: offene Fälle: 5 Stunden, 1 Pausenaufsicht (ab Phase 2)
    S->>V: Push "6 offene Fälle für heute"
    V->>S: Vorschlag erzeugen
    S->>S: Lauf: Regeln, Löser, Prüfer, Begründungen (< 60 s)
    S-->>V: Vorschlag mit Begründungen und Verletzungen
    V->>S: 1 Zuordnung ändern, freigeben (7:05)
    S->>B: Vertretungslehrkräfte, Lerngruppen, Eltern (nur Änderung), Monitore
    S->>S: Ereignis "Vertretungsplan freigegeben" → Klassenbuch, Mehrarbeit (Phase 3)
```

Schritte im Einzelnen:

1. **Melden** (UC-401): Lehrkraft meldet in der App „krank“ mit Zeitraum (heute, bis einschließlich …, ab Stunde …). Das Sekretariat kann für sie erfassen (Kanal „Telefon“). Ab Phase 2 auch über den Sprachagenten.
2. **Fälle ermitteln:** sofort nach dem Speichern; die Vertretungsplanung erhält eine Benachrichtigung, ab Schulregel-Uhrzeit (z. B. vor 7:15) als Push.
3. **Arbeitsauftrag** (UC-406): Die abwesende Lehrkraft kann von zu Hause je Stunde Material hochladen; der Folgeschritt nach der Krankmeldung bietet das an („Möchten Sie Aufgaben für Ihre Stunden hinterlegen?“).
4. **Vorschlag** (UC-404): Lauf nach FK-05 für den Tag (oder Zeitraum). Anzeige je Fall: Maßnahme, Lehrkraft, Raum, Begründung, Alternativen auf Klick, verletzte Wünsche.
5. **Prüfen und ändern:** Planende ändern eine Zuordnung per Auswahl; die Auswahlliste zeigt je Kandidat sofort die Prüferfolgen („frei, fachfremd, 3. Vertretung diese Woche“), harte Verstöße sind gesperrt mit Grund.
6. **Freigeben** (UC-405): neuer Vertretungsplanstand des Tages; Benachrichtigung nur an Personen, deren Plan sich gegenüber dem vorigen Stand ändert (FA-408).
7. **Kenntnisnahme:** Vertretungslehrkräfte bestätigen per Klick; fehlt die Kenntnisnahme 15 Minuten vor Stundenbeginn (Schulregel), erinnert das System und meldet es der Vertretungsplanung.

### Kurzfristige Änderung (UC-408)

Lehrkraft geht um 9:40 krank nach Hause: Abwesenheit ab 9:40; Fälle nur für die Reststunden; Lauf mit Stabilität (R5); Freigabe als
Stand 2. Die Stunde, die gerade läuft, ist kein Fall für den Löser, sondern ein Hinweis „Lerngruppe ohne Aufsicht?“ an die
Vertretungsplanung (Aufsicht ist sofort von Menschen zu regeln).

### Planbare Abwesenheit (UC-402)

Fortbildung in drei Wochen: Antrag, Genehmigung durch Schulleitung (ab Phase 2 als Genehmigungskette, FA-2004), danach Vorplanung als
Entwurf möglich, Freigabe frühestens nach Schulregel (z. B. ab 7 Tage vorher), damit kurzfristige Änderungen nicht zu viele Stände erzeugen.

## Rollen und Rechte

| Tätigkeit | Lehrkraft | Sekretariat | Vertretungsplanung | Schulleitung | Schüler/in, Eltern |
| --- | --- | --- | --- | --- | --- |
| eigene Abwesenheit melden | ja | – | – | – | – |
| Abwesenheit für andere erfassen | nein | ja | ja | ja | – |
| Art der Abwesenheit sehen | eigene | ja (erfasst sie) | ja | ja | nie |
| planbare Abwesenheit genehmigen | – | – | nein | ja | – |
| Vorschlag erzeugen, ändern | – | – | ja | ja | – |
| freigeben | – | – | ja (Schulregel, Standard ja) | ja | – |
| Vertretungsplan sehen | eigene Änderungen hervorgehoben, alle Kürzel | ja | ja | ja | eigene Lerngruppen, ohne Grund |

## Ereignisse und Wirkungen

- Empfängt: Beschäftigtenabwesenheit gemeldet/geändert, Planstand (Stundenplan) freigegeben, Lerngruppenabwesenheit (Fahrt, Phase 2 aus Modul 9), Raum gesperrt (Phase 3).
- Löst aus: Vertretungsplanstand freigegeben (Klassenbuch belegt Stundeninstanzen mit der Vertretungslehrkraft, FK-07; Tagesplan; Anzeigen in Echtzeit; Benachrichtigungen über Postausgang), Maßnahme mit Statistikschlüssel (Ausfallstatistik Phase 2), Vertretung gehalten (Mehrarbeitskonto Phase 3).
- W17: Mit Phase 2 sieht die Vertretungslehrkraft beim Öffnen der Stunde die Notfallhinweise der Lerngruppe (Kontext „Vertretung in Stunde“, FK-01 R4).

## Bedienung

- Tagesansicht „Vertretung heute“: offene Fälle oben, Zähler im Menü, „Vorschlag erzeugen“ als Hauptschritt.
- Erklärte Sperre: „Freigeben nicht möglich: 2 Fälle ohne Maßnahme“ (kann nur bei Handbearbeitung vorkommen); „Herr B. ist nicht wählbar: unterrichtet zur selben Zeit 8a“.
- Folgeschritte nach Freigabe: „Plan für morgen vorbereiten“ (Haupt, wenn Abwesenheit andauert), „Aushang drucken“.
- Lehrkraft nach Krankmeldung: „Arbeitsaufträge hinterlegen“ (Haupt), „Krankmeldung verlängern“.
- Tour „Vertretung am Morgen“ in der Übungsumgebung mit vorbereitetem Krankheitsfall.

## Grenzfälle und Beispiele

- **Doppelte Meldung:** Lehrkraft meldet sich krank, das Sekretariat erfasst denselben Anruf noch einmal → das System erkennt die überlappende Abwesenheit derselben Art und bietet Zusammenführen an.
- **Früher gesund:** Abwesenheit bis Freitag, Lehrkraft kommt Donnerstag → Korrektur des Zeitraums; freigegebene Maßnahmen für Donnerstag werden als „überflüssig“ markiert, der Vorschlag gibt die Stunden an die Lehrkraft zurück (Stand 2 für Donnerstag).
- **Alle Fachlehrkräfte weg:** Klasse 3b der Pilot-Grundschule hat in der 4. Stunde niemanden; Regel „Klasse 1–4 nie Entfall“ (Verlässliche Grundschule ⚑ prüfen) (VertretungsartVorrang) erzwingt Betreuung durch eine fachfremde Lehrkraft; Verletzung „fachfremd“ wird angezeigt.
- **Lehrkraft vertritt in Klasse mit eigenem Kind:** Hinweis (FK-01 Befangenheit), keine Sperre.
- **KI aus:** Regeln aus dem Formular, Löser und Prüfer laufen unverändert (FA-413).

## Entscheidungen und offene Punkte

- Festlegung F7 (Sichtbarkeit der Abwesenheitsart im Kollegium: nur „abwesend“).
- Entschieden (E2): Die Rolle „Vertretungsplanung“ darf ohne Schulleitung freigeben, wenn die Schulregel es erlaubt (Standard: ja).
- ⚑ prüfen: Statistikschlüssel der Vertretungsarten (Unterrichtsausfallstatistik des Landesprofils, Pilot NRW), Mehrarbeitsregeln (Phase 3).
