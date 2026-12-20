# FK-08 Krankmeldung, Beurlaubung und Elternkommunikation

Stand: 22.11.2026 · Entwurf 1

## Kurzfassung

Eltern melden ihr Kind in drei Schritten krank; die Meldung ist eine **Erklärung** für das Klassenbuch (FK-07) und wird sofort überall
wirksam. Beurlaubungen sind Anträge mit Zuständigkeitsregel und Bescheid. Elternbriefe und Mitteilungen werden **je Kind** zugestellt
und bestätigt: Beim Versand bestimmt das Familienmodell die Empfänger und wer bestätigen muss, das wird eingefroren (Festlegung F6).
Der Bestätigungsstand je Kind ist berechnet und für Absender und alle Sorgeberechtigten sichtbar. Familien ohne Portal bekommen Papier
und werden gleich behandelt.

## Bezug

- UC-801 bis UC-803, UC-807 bis UC-810, UC-812, UC-813, UC-815; FA-801 bis FA-804, FA-808 bis FA-815, FA-818 (FA-805, FA-807, FA-816 Phase 2; FA-806, FA-817 Phase 3)
- W1, W6, W11, W14; benachbart: [FK-02](02-personen-und-familie.md), [FK-07](07-klassenbuch-und-anwesenheit.md), [FK-09](09-aufgaben-und-dokumente.md)

## Begriffe

| Begriff | Bedeutung |
| --- | --- |
| Schülerabwesenheit (Meldung) | Krankmeldung oder sonstige Abwesenheitsmeldung für ein Kind: Zeitraum, Melder, Kanal |
| Beurlaubungsantrag | Antrag auf Befreiung vom Unterricht für einen Zeitraum mit Anlass; Entscheidung durch zuständige Rolle |
| Nachricht | Elternbrief oder Mitteilung: Absender, Zielgruppe, Wichtigkeit, Inhalt, Bestätigungsregel und -art, Frist |
| Zielgruppe | Ausdruck über Kinder („Eltern der 7b“, „alle Eltern Jg. 5“, „Teilnehmende der Fahrt“) oder Beschäftigte |
| Zustellung | eine Nachricht an eine empfangende Person für ein oder mehrere Kinder über einen Kanal (Portal/Push, Mail, Papier) |
| Bestätigungsregel | keine, mindestens ein Sorgeberechtigter, alle Sorgeberechtigten, Schüler/in selbst (FA-812) |
| Bestätigungsart | gelesen, Zu-/Absage, Auswahl, Formular, Einwilligung mit Textversion (FA-814) |
| Bestätigungsstand je Kind | erfüllt, teilweise, offen, nicht zustellbar, Konflikt (berechnet) |
| Einwilligung | Erklärung zu einem Zweck mit Textversion, Datum, erteilt durch, Widerruf |

## Fachliches Datenmodell

| Gegenstand | Wichtige Angaben | Zeitlichkeit |
| --- | --- | --- |
| Schülerabwesenheit | Kind, Art (krank, sonstiges), von/bis (Tag oder ab Stunde), gemeldet durch, Kanal (Portal, Telefon Sekretariat, Sprachagent ab Phase 2), Bemerkung (sensibel, keine Diagnose) | bitemporal (verlängern, früher gesund) |
| Kenntnisnahme | Meldung oder Entschuldigung, Lehrkraft/Klassenleitung, Zeitpunkt | Ereignis |
| Beurlaubungsantrag | Kind(er), Zeitraum, Anlass, Nachweis, beantragt durch, zuständige Rolle (berechnet bei Antrag), Entscheidung, Bescheid (Dokument) | Ereignis |
| Nachricht | Absender, Zielgruppe (Ausdruck), Wichtigkeit, Titel, Inhalt, Anhänge, Bestätigungsregel, -art, Frist, Erinnerungsplan, Versandzeitpunkt | eingefroren ab Versand |
| Empfängerzuordnung | Nachricht, Kind, empfangende Person, Befugnisgrundlage, Haushalt, bestätigungspflichtig ja/nein | eingefroren beim Versand (F6), Neuberechnung nur für offene |
| Zustellung | Empfängerzuordnung(en), Kanal, Zeitpunkt, Status (zugestellt, gelesen, fehlgeschlagen, gedruckt) | Ereignis |
| Bestätigung | Nachricht, Kind, Person, Art, Antwort, Kanal (Portal, Papierrücklauf, Telefonnotiz), erfasst durch | Ereignis |
| Einwilligungszweck | Name, Textversionen mit Gültigkeit, Pflicht für (z. B. Fotos in Klassenliste) | bitemporal |
| Einwilligung | Person (Kind), Zweck, Textversion, Antwort, erteilt durch, Widerruf | bitemporal |
| Kontaktänderungsantrag | Person, gewünschte Änderung, Antragsteller, Entscheidung Sekretariat | Ereignis |

## Krankmeldung (UC-801, FA-802, FA-818)

Ablauf in höchstens drei Schritten:

1. **Wer:** Kind auswählen (mehrere möglich; an mehreren Schulen der Installation in einem Vorgang, je Schule eine Meldung).
2. **Wann:** „heute“, „heute und morgen“, „bis einschließlich …“, oder „ab der … Stunde“ (Kind geht krank nach Hause wird vom Sekretariat erfasst).
3. **Absenden:** optional Bemerkung („Fieber“ ist erlaubt, Hinweistext bittet um keine Diagnosen); Bestätigung mit Uhrzeit.

Regeln:

- **R1** Melden darf, wer die Befugnis Krankmeldung hat (FK-02; ab 18 nur das Kind selbst, R6 dort); das Sekretariat kann für Eltern erfassen (Kanal Telefon).
- **R2** Die Meldung wirkt sofort: Ereignis „Schülerabwesenheit gemeldet“ → Klassenbuch-Vorbelegung, ab Phase 2 Lagebild, ab Phase 3 Mensa.
- **R3** Verlängern und „früher gesund“ sind Änderungen des Zeitraums; Zurückziehen ist möglich, bis die erste betroffene Stunde begonnen hat.
- **R4** Die Kenntnisnahme durch die Klassenleitung (und auf Wunsch der Fachlehrkraft der ersten Stunde) ist für Eltern sichtbar (FA-818); sie wird beim Öffnen der Stunde mit einem Klick gesetzt, nicht erzwungen.
- **R5** Entschuldigung entfällt, wenn die Meldung nach Schulregel genügt (UC-801 Folgeschritt); sonst erinnert das System nach Ende der Abwesenheit an die Entschuldigung (FK-07).

## Beurlaubung (UC-802, FA-803)

1. Eltern beantragen mit Zeitraum und Anlass (Auswahl + Text), ggf. Nachweis.
2. Zuständigkeit wird beim Antrag berechnet und angezeigt: Klassenleitung bis zur Grenze der Schulregel (Standard 1 Tag), Schulleitung darüber und unmittelbar vor/nach Ferien (Regel ⚑ prüfen; Ferien aus dem freigegebenen Schuljahreskalender, FK-04).
3. Entscheidung mit Begründung; Bescheid als Dokument (FK-09) an die Antragstellenden, bei gemeinsamem Sorgerecht an beide Zustellberechtigten.
4. Genehmigung erzeugt eine Erklärung „beurlaubt“ für das Klassenbuch; Folgeschritt für Lehrkräfte: Klassenbuch ist vorgemerkt.

## Nachrichten mit Bestätigung (UC-803, UC-807, UC-812, UC-813, FA-804, FA-808, FA-812 bis FA-815)

### Versand

1. Absender wählt Zielgruppe, Wichtigkeit (Info, wichtig, dringend), Bestätigungsregel und -art, Frist, Erinnerungsplan.
2. **Vorschau** (FK-00 R11): Anzahl Kinder, Haushalte, Empfänger je Kanal, Familien ohne Portal (Papier), Kinder ohne zustellbare Person.
3. Beim Versand wird je Kind aus dem Familienmodell ermittelt (FK-02 Ableitungen):
   - Empfänger = Personen mit Befugnis Zustellung zum Versandzeitpunkt, minus Sperren; bei Volljährigkeit das Kind selbst.
   - bestätigungspflichtig = nach Regel: „mindestens einer“/„alle“ → alle Empfänger mit Befugnis zur jeweiligen Bestätigungsart (für Einwilligung: Befugnis Einwilligung); „Schüler/in selbst“ → das Kind.
4. **Zusammenfassen** (FA-815): Ein Empfänger mit mehreren Kindern in der Aussendung bekommt eine Zustellung, bestätigt aber je Kind.
5. Signieren (FK-09 „Signatur“): Die absendende Person signiert im Browser, automatische Erinnerungen tragen das Schulsiegel.
6. Zustellung über den Postausgang: Push/Portal, sonst Mail mit Übersetzungslink, sonst Druckauftrag (Papier mit QR-Code „Translate this letter“, FK-09).

### Bestätigungsstand je Kind

| Regel | erfüllt | teilweise | offen | nicht zustellbar |
| --- | --- | --- | --- | --- |
| mindestens ein Sorgeberechtigter | ≥ 1 Bestätigung | – | 0 | kein Empfänger mit Portal/Mail, Papier ausstehend |
| alle Sorgeberechtigten | alle Pflichtigen | 1 von 2 | 0 | wie oben |
| Schüler/in selbst | Kind hat bestätigt | – | nein | Kind ohne Konto |

- **R6** Der Stand wird berechnet, nicht gespeichert; wer wann bestätigt hat, ist für Absender und alle Sorgeberechtigten des Kindes sichtbar (FA-813).
- **R7** Widersprechen sich zwei Antworten (Mutter: Zusage, Vater: Absage), ist der Stand „Konflikt“; nichts wird überschrieben, der Absender sieht beide (FA-814) und klärt (Folgeschritt „Familie kontaktieren“).
- **R8** Ändert sich das Familienmodell nach dem Versand (UC-210), werden nur **offene** Pflichten neu berechnet: Wer keine Befugnis mehr hat, ist nicht mehr pflichtig; neu Befugte erhalten die Nachricht nachträglich. Erteilte Bestätigungen bleiben mit ihrer damaligen Befugnisgrundlage belegt.
- **R9** Erinnerungen laufen automatisch nach Plan nur an Pflichtige mit offenem Stand (FA-815); jede Erinnerung ist eine Automatik im Protokoll.
- **R10** Papierrücklauf und Telefonnotiz trägt die Lehrkraft bzw. das Sekretariat nach; Kanal und erfassende Person werden gespeichert. Eine Einwilligung per Telefon ist nur zulässig, wenn der Zweck es erlaubt (Einstellung am Zweck ⚑ prüfen).
- **R11** Die Lesequote (FA-808) zählt Kinder mit mindestens einer gelesenen Zustellung, nicht Konten.

## Einwilligungen (UC-810, FA-809)

- Je Zweck gibt es Textversionen; eine Einwilligung gilt für genau die Version, die bestätigt wurde. Eine neue Version erfordert nach Einstellung erneute Einwilligung (Nachricht mit Bestätigungsart Einwilligung).
- Bei gemeinsamem Sorgerecht ist der Zweck so eingestellt, dass „alle“ oder „mindestens einer“ einwilligen muss (⚑ prüfen je Zweck); Widerruf durch eine/n Sorgeberechtigte/n genügt.
- Die Wirkung ist überall sichtbar, wo sie gilt (Foto ausgeblendet in Klassenliste, FA-809), als Hinweis ohne Begründung.

## Kontaktdaten selbst pflegen (UC-809, FA-810)

Eltern ändern eigene Kontaktwege und Notfallkontakte als Antrag; das Sekretariat übernimmt (FK-02 „Änderung ab Datum“) oder fragt nach.
Telefonnummern für den Notfall werden nach Übernahme an alle Schulen der Kinder wirksam (Festlegung F1).

## Rollen und Rechte

| Tätigkeit | Eltern | Lehrkraft | Klassenleitung | Sekretariat | Schulleitung |
| --- | --- | --- | --- | --- | --- |
| Kind krankmelden | mit Befugnis | – | – | für Eltern erfassen | ja |
| Beurlaubung beantragen / entscheiden | beantragen | – | bis Grenze | erfassen | ja |
| Nachricht an Klasse/Lerngruppe | – | eigene Lerngruppen | Klasse | Schule | Schule, Kollegium |
| Bestätigungsstand sehen | eigenes Kind | eigene Nachrichten | Klasse | ja | ja |
| Papierrücklauf erfassen | – | eigene Nachrichten | Klasse | ja | ja |
| Einwilligung erteilen/widerrufen | mit Befugnis; ab 18 Kind | – | – | Papier erfassen | – |

## Ereignisse und Wirkungen

- Löst aus: Schülerabwesenheit gemeldet/geändert/zurückgezogen, Beurlaubung genehmigt, Nachricht versendet, Bestätigung eingegangen, Frist überschritten (Aufgabe „Rücklauf schließen“), Einwilligung geändert.
- Empfängt: Familienbeziehung geändert (R8), Fehlen unerklärt (FK-07 R6: Nachfrage ist eine Nachricht mit Bestätigungsart „Auswahl“: krank / unterwegs / weiß nicht).

## Bedienung

- Eltern-App: Startseite mit „Kind krankmelden“ als größter Schaltfläche; offene Bestätigungen oben; Wechsel zwischen Kindern und Schulen (FA-216).
- Absender: Liste „Kinder ohne gültige Bestätigung“ als Folgeschritt (UC-812), mit „Erinnern“, „Papier drucken“, „Rücklauf erfassen“.
- Erklärte Sperre: „Kind kann nicht krankgemeldet werden: Sie haben für Ben keine Befugnis zur Krankmeldung. Bitte wenden Sie sich an das Sekretariat.“
- Leerer Zustand: „Noch keine Nachrichten. So senden Sie einen Elternbrief mit Rücklauf …“ (FK-11).

## Grenzfälle und Beispiele

- **Geschwister in einer Aussendung:** Elternbrief an Jg. 5 und 7, Ben (5a) und Lena (7c) → Mutter erhält eine Zustellung, bestätigt je Kind; Bens Vater (anderer Haushalt) erhält nur Bens Teil.
- **Regel „alle“ bei getrennten Eltern:** Mutter bestätigt sofort, Vater nach Erinnerung am Tag 5 → Stand „teilweise“ bis Tag 5, dann „erfüllt“; beide sehen die Bestätigung des anderen.
- **Sorgerechtsänderung während offener Frist:** Vater verliert ab 15.03. das Sorgerecht; seine offene Pflicht entfällt (R8), seine frühere Bestätigung zu einem anderen Brief bleibt gültig.
- **Familie ohne Portal:** Papierbrief mit QR-Code; Rücklaufzettel wird von der Klassenleitung erfasst; Stand bis dahin „nicht zustellbar – Papier ausstehend“.
- **Kind wird während der Frist 18:** Pflicht geht auf das Kind über (FK-01 Volljährigkeit), Eltern sehen den Brief weiter, wenn sie ihn schon hatten, aber keine neuen.

## Entscheidungen und offene Punkte

- Festlegung F6 (Empfänger beim Versand einfrieren, offene Pflichten neu berechnen).
- ⚑ prüfen: Zuständigkeit für Beurlaubungen (Pilot NRW: SchulG NRW § 43; BW: Schulbesuchsverordnung ⚑), Einwilligungen bei gemeinsamem Sorgerecht je Zweck, telefonische Einwilligung.
