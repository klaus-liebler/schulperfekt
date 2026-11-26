# FK-12 Schulanmeldung und Aufnahmeverfahren

Stand: 22.11.2026 · Entwurf 1

## Kurzfassung

> **Pilot (Grundschule in NRW, fiktiver Ort Lindenbrück):** In NRW wählen Eltern die Grundschule grundsätzlich frei (Schulbezirke nur, wenn der Schulträger sie festlegt ⚑ prüfen). Angemeldet wird im Herbst vor der Einschulung; die Gemeinde schreibt die schulpflichtigen Kinder an (Liste ⚑ prüfen). Bei Anmeldeüberhang gilt die Kriterienkette der AO-GS (z. B. Geschwisterkinder, Schulweg ⚑ prüfen) mit Losverfahren als letzter Stufe; dazu kommen Schuleingangsuntersuchung, Zurückstellung nur in Ausnahmefällen und vorzeitige Einschulung als Entscheidungen mit Bescheid. Die Variante [Einschulung](#variante-einschulung-grundschule) beschreibt die Grundschulschritte, die Kriterienkette oben gilt auch hier.


Das Aufnahmeverfahren führt von der Planung der Plätze über die Anmeldung der Eltern bis zur Entscheidung, bei Überhang nach einer
geordneten Kette von Aufnahmekriterien und einem nachprüfbaren Losverfahren. Ein angemeldetes Kind ist von Anfang an eine **Person der
Installation** mit der Zugehörigkeit „angemeldet“ (Festlegung F8), damit Dublettenprüfung, Familienmodell und Geschwisterkriterium
ohne Kopien arbeiten und aufgenommene Kinder ohne Neuerfassung in Klassenbildung und Schuljahreswechsel gehen. Die Aufnahmeentscheidung
läuft zuerst als Trockenlauf mit veränderbaren Kriterien und Kapazitäten und wird dann als ein Vorgang verbindlich.

## Bezug

- UC-3401 bis UC-3407; FA-3401 bis FA-3407, FA-3409 (Phase 1); FA-3408, FA-3410 (Phase 2); ergänzt UC-201, FA-206
- W18; benachbart: [FK-02](02-personen-und-familie.md), [FK-03](03-schuljahreswechsel.md), [FK-05](05-planungsmodell-und-optimierer.md), [FK-08](08-krankmeldung-und-elternkommunikation.md), [FK-09](09-aufgaben-und-dokumente.md)

## Begriffe

| Begriff | Bedeutung |
| --- | --- |
| Aufnahmeverfahren | Verfahren einer Schule für einen Aufnahmejahrgang (z. B. Klasse 5 zum 01.08.2028) mit Zeitraum, Terminen, Kapazitäten, Kriterienkette, Status |
| Kapazität | Plätze je Klasse bzw. Profil/Zweig; Vorgabe des Trägers und Zügigkeit |
| Erwartete Wiederholer und Rückkehrer | Prognose mit Bandbreite (mindestens, wahrscheinlich, höchstens) aus Versetzungsgefährdungen und Beschlüssen |
| Freie Plätze | Kapazität minus erwartete Wiederholer und Rückkehrer (FA-3403) |
| Anmeldung | Antrag der Eltern für ein Kind mit Profilwunsch (Priorität), Religion/Ethik, Freundeswünschen, Schulweg, Nachweisen, Erst-/Zweitwunsch |
| Aufnahmekriterium | Baustein der Kriterienkette (Geschwister an der Schule, Schulweg, Geschlechterverhältnis, Härtefall, Los …) aus Landesprofil und Schulbeschluss ⚑ prüfen |
| Kriterienkette | geordnete Liste von Kriterien; jedes trennt die verbleibenden Anmeldungen in „vor“, „gleich“, „nach“ |
| Losverfahren | Auflösung von Gleichstand mit dokumentiertem Zufallswert, Zeugen und Protokoll |
| Entscheidungslauf | Ausführung der Kette auf dem Anmeldestand: Ergebnis je Kind mit entscheidendem Kriterium; als Trockenlauf oder verbindlich |
| Nachrückliste | Rangfolge der nicht aufgenommenen Kinder aus dem verbindlichen Lauf |

## Fachliches Datenmodell

| Gegenstand | Wichtige Angaben | Zeitlichkeit |
| --- | --- | --- |
| Aufnahmeverfahren | Schule, Aufnahmejahrgang, Stichtag, Anmeldezeitraum, Status (in Planung, Anmeldung offen, Anmeldung geschlossen, entschieden, abgeschlossen) | bitemporal |
| Kapazitätsvorgabe | Verfahren, Klasse/Profil, Plätze, Quelle (Träger, Schulbeschluss) | bitemporal |
| Wiederholerprognose | Verfahren, Profil, mindestens/wahrscheinlich/höchstens; berechnet aus Versetzungsgefährdungen (ab Phase 2) oder erfasst | berechnet bzw. bitemporal |
| Kriterienkette | Verfahren, Reihenfolge, Kriterium, Parameter, Quelle (Landesprofil, Schulkonferenzbeschluss vom …) | bitemporal |
| Anmeldung | Kind (Person), Verfahren, eingereicht durch, Kanal (online, Termin im Sekretariat), Erst-/Zweitwunsch, Status (vorbereitet, vollständig, zurückgezogen, aufgenommen, abgelehnt, nachgerückt) | bitemporal (Status) |
| Profilwunsch | Anmeldung, Profil/Zweig, Priorität | bitemporal |
| Freundeswunsch | siehe FK-03 (Quelle „Anmeldung“) | bitemporal |
| Nachweis | Anmeldung, Art (Geburtsurkunde, Halbjahreszeugnis, Grundschulempfehlung ⚑, Masernschutz), Dokument, geprüft durch | Ereignis |
| Anmeldetermin | Verfahren, Zeitfenster, gebucht für Anmeldung | Ereignis |
| Entscheidungslauf | Verfahren, Nummer, Kontext (Trockenlauf, verbindlich), Anmeldestand (Wissenszeit), Kriterienkette, Kapazitäten, Zufallswert, Ergebnis je Anmeldung mit entscheidendem Kriterium | eingefroren |
| Losprotokoll | Lauf, Verfahren der Ziehung, Zufallswert, Zeugen, Zeitpunkt, Ort | eingefroren |
| Bescheid | Anmeldung, Art (Aufnahme, Ablehnung mit Rechtsbehelfsbelehrung, Nachrückangebot), Dokument, Bestätigung (FK-08) | eingefroren |

**Festlegung F8:** Das Kind einer Anmeldung wird als Person der Installation angelegt (bzw. als vorhandene Person erkannt) und erhält
die Zugehörigkeit „angemeldet“ zum Aufnahmeverfahren, nicht „Schüler/in“. Die Eltern werden als Sorgebeziehungen im Familienmodell
erfasst. Bei Aufnahme beginnt mit dem Schuljahreswechsel die Zugehörigkeit „Schüler/in“ ab Stichtag; bei Ablehnung endet „angemeldet“, und
die Daten werden nach der Frist des Landesprofils gelöscht ⚑ prüfen. Aus FK-02 gilt: Die Schule sieht die Person nur über diese
Zugehörigkeit; eine Anmeldung an einer anderen Schule der Installation ist für sie unsichtbar, außer für die Erkennung von
Mehrfachanmeldungen durch den Träger (FA-3408, Phase 2).

## Regeln

- **R1** Eine Anmeldung ist erst „vollständig“, wenn die Pflichtangaben und Pflichtnachweise des Landesprofils vorliegen; fehlende Teile werden Aufgaben mit Frist (FK-09), keine Blocker der Eingangsbestätigung.
- **R2** Freie Plätze werden berechnet (FA-3403), nie gepflegt; für die Entscheidung wählt die Schulleitung, mit welchem Wert der Prognose gerechnet wird (Standard „wahrscheinlich“), und der Lauf speichert diese Wahl.
- **R3** Die Kriterienkette kommt aus dem Landesprofil und wird durch Schulkonferenzbeschluss ergänzt bzw. geordnet, soweit das Landesrecht es zulässt (FK-00 R16) ⚑ prüfen. Jedes Kriterium ist ein Baustein mit deterministischer Auswertung; die Begründung je Kind nennt das entscheidende Kriterium und seinen Wert („aufgenommen: Geschwisterkind Lena, 7c“; „Nachrückliste Platz 3: Los“).
- **R4** Das Geschwisterkriterium fragt das Familienmodell (FK-02 Ableitung „Hat ein Bewerberkind Geschwister an der Schule?“) zum Aufnahmestichtag; Geschwister, die die Schule zum Stichtag verlassen, zählen nicht ⚑ prüfen.
- **R5** Schulweg wird aus der Anschrift berechnet (Geokodierung über Adapter, Entfernung nach Landesregel) und nicht als Zahl gepflegt.
- **R6** Ein Losverfahren ist nur mit Protokoll möglich (FA-3405): Der Zufallswert wird vor dem Lauf öffentlich bestimmt (z. B. gezogene Zahl), mit Zeugen erfasst und ist Startwert eines deterministischen Verfahrens; dasselbe Protokoll ergibt immer dasselbe Ergebnis.
- **R7** Entscheidungsläufe gibt es beliebig oft als Trockenlauf (FA-3406, FK-00 F5) mit Vergleich der Läufe; verbindlich wird genau ein Lauf, nach Vier-Augen-Freigabe der Schulleitung, als ein Vorgang. Danach sind Änderungen nur noch über Nachrücken oder Korrektur mit Grund möglich.
- **R8** Bescheide gehen an alle Sorgeberechtigten mit Zustellbefugnis, mit Bestätigungsregel „mindestens ein Sorgeberechtigter“ (FA-3407); die Frist für die Annahme des Platzes ist eine Schulregel.
- **R9** Sagt eine Familie ab oder verstreicht die Frist, erhält die erste Anmeldung der Nachrückliste automatisch ein Nachrückangebot (Automatik im Protokoll, FK-09), mit eigener Frist.
- **R10** Aufgenommene Kinder gehen mit allen Angaben (Profil, Religion/Ethik, Freundeswünsche, Familie) in Schritt 1 und 4 des Schuljahreswechsels (FA-3409, FK-03 R9); nichts wird dort neu erfasst.

## Abläufe

### Verfahren planen (UC-3401)

1. Schulleitung legt das Verfahren an: Aufnahmejahrgang, Stichtag, Anmeldezeitraum, Termine für Anmeldegespräche.
2. Kapazitäten je Klasse/Profil aus Trägervorgabe und Zügigkeit; Prognose der Wiederholer und Rückkehrer.
3. Kriterienkette übernehmen (Landesprofil) und nach Schulbeschluss ordnen; Prüfung gegen den Rahmen des Landesprofils.
4. Folgeschritte: „Anmeldung öffnen“ (Haupt), „Infoabend verknüpfen“ (Modul 30).

### Anmelden (UC-3402)

1. Eltern bereiten online vor: Kind, Sorgeberechtigte, Profilwunsch mit Priorität, Religion/Ethik, Freundeswünsche (Name und Grundschule, Zuordnung erfolgt später), Nachweise hochladen; Termin buchen.
2. Im Termin prüft das Sekretariat Identität und Nachweise, führt die Dublettenprüfung durch (FK-02) und übernimmt; bei Anmeldung ohne Vorbereitung erfasst es alles am Tresen.
3. Freundeswünsche werden den angemeldeten Kindern zugeordnet, sobald möglich; Wünsche auf nicht angemeldete Kinder bleiben „offen“ (FK-03 R4).
4. Eingangsbestätigung an die Eltern (Folgeschritt).

### Anmeldestand verfolgen (UC-3403)

Übersicht für die Schulleitung: Anmeldungen je Profil und Wunschrang, vollständig/unvollständig, freie Plätze mit Bandbreite,
Geschwisterkinder, Prognose Überhang; nur Zahlen, Einzelheiten nach Rechten.

### Entscheiden bei Überhang (UC-3404, UC-3405)

1. Anmeldung schließen.
2. Trockenläufe mit verschiedenen Kapazitätsannahmen und, soweit zulässig, Kriterienreihenfolgen; Vergleich (wer wechselt zwischen aufgenommen und Nachrückliste).
3. Losverfahren durchführen, wenn die Kette mit Gleichstand an der Kapazitätsgrenze endet: Zufallswert öffentlich bestimmen, Zeugen erfassen, Protokoll.
4. Verbindlicher Lauf mit Vier-Augen-Freigabe; Ergebnis mit Begründung je Kind eingefroren.
5. Folgeschritt: „Bescheide erzeugen“.

### Bescheide und Nachrücken (UC-3406)

Bescheide aus Vorlagen (FK-09) mit Rechtsbehelfsbelehrung, versendet nach FK-08; Nachrückangebote automatisch (R9). Ab Phase 2:
Weiterleitung abgelehnter Anmeldungen an die Zweitwunschschule bzw. den Träger (FA-3408).

### Übernahme in den Schuljahreswechsel (UC-3407)

Aufgenommene Anmeldungen erscheinen in Schritt 1 des Schuljahreswechsels als Quelle „Aufnahmeverfahren“; Folgeschritt „Trockenlauf“.

## Rollen und Rechte

| Tätigkeit | Eltern | Sekretariat | Koordination | Schulleitung | Träger |
| --- | --- | --- | --- | --- | --- |
| Verfahren planen, Kriterien ordnen | – | lesen | lesen | ja | Kapazitätsvorgabe |
| Anmeldung vorbereiten | eigenes Kind | für Eltern erfassen | – | – | – |
| Anmeldungen prüfen, übernehmen | – | ja | lesen | ja | – |
| Entscheidungslauf (Trockenlauf) | – | nein | ja | ja | – |
| verbindlich entscheiden | – | – | – | ja, zwei Personen | – |
| Bescheide versenden | – | ja | – | ja | – |
| Statistik (aggregiert, FA-3410) | – | – | – | ja | ja (Phase 2) |

## Ereignisse und Wirkungen

- Löst aus: Anmeldung eingegangen/vollständig, Aufnahmeentscheidung verbindlich, Bescheid versendet, Platz angenommen/abgesagt (Nachrücken), Kinder übergeben an Schuljahreswechsel.
- Empfängt: Familienbeziehung geändert (Geschwisterkriterium neu bewerten, solange nicht verbindlich entschieden), Versetzungsgefährdungen (Prognose, ab Phase 2).

## Bedienung

- Assistent „Aufnahmeverfahren“ mit Schrittleiste (Planen, Anmeldung, Prüfen, Entscheiden, Bescheide, Übergabe), Wiederaufnahme in „Was als Nächstes?“.
- Erklärte Sperre: „Verbindlich entscheiden nicht möglich: Gleichstand an der Grenze, bitte zuerst Losverfahren mit Protokoll durchführen.“
- Eltern sehen den Stand ihrer Anmeldung (eingegangen, vollständig, entschieden) und fehlende Nachweise, nie Ranglisten.

## Variante Einschulung (Grundschule)

Gleiches Datenmodell, andere Konfiguration des Landesprofils (Pilot NRW, AO-GS ⚑ prüfen):

| Schritt | Inhalt |
| --- | --- |
| Schulpflichtige ermitteln | Kinder aus der Gemeinde (bzw. dem Schulbezirk, falls festgelegt), die bis zum Stichtag das Einschulungsalter erreichen; Übernahme einer Liste der Gemeinde als Import mit Dublettenprüfung (FK-02) |
| Anmeldung | wie oben, ohne Profilwunsch; Freundeswünsche (meist aus dem Kindergarten), Religion/Ethik, Betreuungs-/Ganztagsbedarf, Nachweise (Masernschutz) |
| Schuleingangsuntersuchung | Termin und Ergebnis als Merkmal mit Nachweis (Kategorie „besonders“, nur Schulleitung) ⚑ prüfen |
| Entscheidungen je Kind | Aufnahme, Zurückstellung (mit Grund und Frist, Wiedervorlage im Folgejahr als Aufgabe), vorzeitige Einschulung auf Antrag, bei festgelegten Schulbezirken Aufnahme von außerhalb des Bezirks |
| Kapazität | Zügigkeit (Pilot: vier Klassen je Jahrgang) und Klassenhöchstgröße; bei Überhang Kriterienkette mit Losverfahren (R-Regeln oben) |
| Übergang | wie R10: Klassenbildung im Schuljahreswechsel (FK-03) mit Freundeswünschen und Ausgewogenheit |

## Grenzfälle und Beispiele

- **Kapazität 112, 131 Anmeldungen, 4 erwartete Wiederholer:** 108 freie Plätze; Geschwisterkinder (34) zuerst, Schulweg teilt die nächsten 80 bei 4 km Grenze, Gleichstand von 6 Kindern auf 2 Plätze → Los.
- **Zwillinge:** zwei Anmeldungen mit gegenseitigem Freundeswunsch; Kriterium „Geschwister gemeinsam“ als Schulbeschluss (beide oder keiner) ⚑ prüfen.
- **Anmeldung zurückgezogen nach verbindlicher Entscheidung:** Nachrücken (R9), die Nachrückliste bleibt das Ergebnis des verbindlichen Laufs.
- **Mehrfachanmeldung** an zwei Schulen der Installation: ab Phase 2 erkennt der Träger sie (FA-3408); in Phase 1 nur Hinweis an die Schule, wenn die Person bereits eine Zugehörigkeit „angemeldet“ an einer anderen Schule hat, ohne deren Daten.

## Entscheidungen und offene Punkte

- Festlegung F8 (angemeldetes Kind ist Person der Installation mit Zugehörigkeit „angemeldet“).
- ⚑ prüfen: Einschulung in NRW (Stichtag, Aufnahmekriterien nach AO-GS, Schulbezirke des Trägers, Schuleingangsuntersuchung, Zurückstellung); Aufnahmekriterien bei Überhang an weiterführenden Schulen (Anforderungen „Entscheidungen und offene Fragen“), Rolle der Grundschulempfehlung, Löschfrist für abgelehnte Anmeldungen, Zulässigkeit von Losverfahren und Härtefallregeln.
