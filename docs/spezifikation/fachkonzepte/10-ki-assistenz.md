# FK-10 KI-Assistenz

Stand: 22.11.2026 · Entwurf 1

## Kurzfassung

KI ist in SchulPerfekt ein **austauschbarer Dienst hinter einem Adapter**, der für fest benannte KI-Funktionen strukturierte Vorschläge
liefert. Vor jedem Cloud-Aufruf werden Daten pseudonymisiert; die Antwort muss einem Schema entsprechen und wird deterministisch
geprüft, bevor ein Mensch sie sieht. KI entscheidet nie: Sie schlägt vor, ist als KI gekennzeichnet, begründet und protokolliert. Jede
Funktion ist je Schule abschaltbar, und alles funktioniert auch ohne KI.

## Bezug

- UC-2201 (Phase 1), UC-2202, UC-2205 (Phase 2), UC-2203, UC-2204 (Phase 3); FA-2201 bis FA-2206; NFA-09; Belegerkennung FA-1613 (Phase 3)
- W2, W15; benachbart: [FK-05](05-planungsmodell-und-optimierer.md) (Regelübersetzung), [FK-11](11-bedienhilfen.md) (Hilfe-Assistent)

## Begriffe

| Begriff | Bedeutung |
| --- | --- |
| KI-Anbieter | Adapter zu einem Sprachmodell: Cloud-API (z. B. Claude) oder lokal beim Träger betriebenes Modell |
| KI-Funktion | fest definierter Anwendungsfall mit Eingabeschema, Ausgabeschema, Prüfregeln, erlaubten Datenkategorien, Fallback |
| Pseudonymisierung | Ersetzen von Personen, Lerngruppen und Räumen durch Kürzel (L_07, K_03) vor dem Aufruf; Rückübersetzung danach im System |
| KI-Aufruf | Protokolleintrag: Funktion, Anbieter, Modell, Zeitpunkt, Prüfwert der Eingabe, Ergebnisstatus, Kosten |
| KI-Vorschlag | geprüftes Ergebnis mit Kennzeichnung „KI-Vorschlag“ und Begründung, bis ein Mensch es annimmt |

## KI-Funktionen

| Funktion | Phase | Eingabe (nach Pseudonymisierung) | Ausgabe | Deterministische Prüfung | Ohne KI |
| --- | --- | --- | --- | --- | --- |
| Restriktion übersetzen (UC-2201) | 1 | Wunschtext, Bausteinkatalog, Zeitraster, Fächerliste | Liste von Bausteinen mit Parametern, Härte, Gewicht, Klartext; „nicht abbildbar“ mit Grund | Bausteine existieren, Parameter gültig, Zeitfenster vorhanden, kein Bezug auf Dritte | Formular aus dem Katalog |
| Begründung glätten | 1 | Regelliste einer Entscheidung (FK-05) | kurzer Satz | enthält nur Regeln der Liste (Abgleich) | Satz aus Textbausteinen |
| Konzept übersetzen (UC-311) | 3 | freigegebenes Stundenplankonzept | Regeln mit Satzverweis | wie oben, Satzverweis existiert | Formular |
| Brief entwerfen (UC-2202) | 2 | Stichpunkte, Zielgruppe ohne Namen | Entwurf, einfache Sprache | keine Platzhalter mit Personendaten erfunden | – |
| Hilfe-Assistent (UC-2205) | 2 | Frage, Hilfetexte, Spezifikation | Antwort mit Quellenverweis und Sprungziel | Quelle existiert, Sprungziel existiert | Suche |
| Beleg erkennen (UC-1612, FA-1613) | 3 | Belegbild/PDF ohne Personenbezug der einreichenden Person; E-Rechnung wird strukturiert gelesen, nicht per KI | Betrag, Datum, Händler, Steuersatz, Positionen | Betrag/Steuer rechnerisch stimmig, Datum plausibel (nicht in der Zukunft, Einreichungsfrist), Dublette über Prüfsumme | Eingabe von Hand |
| Fragen an die Daten (UC-2203) | 3 | Frage, Schema der freigegebenen Auswertungssichten | Abfrage in Auswertungssprache | nur freigegebene Sichten, nur aggregiert, Rechteprüfung | Auswertungsbaukasten |

## Regeln

- **R1** Jede KI-Funktion ist eine benannte, getestete Funktion mit Schema; es gibt keinen freien Chat mit Daten aus SchulPerfekt.
- **R2** Cloud-Aufrufe erhalten keine Klarnamen, keine Daten der Schutzstufen „sensibel“ und „besonders“ (FK-00 R15) und keine Freitexte, die solche enthalten könnten, ohne vorherige Prüfung; eine Namenserkennung ersetzt bekannte Namen der Schule auch in Freitexten (Wunschtext „wie Frau Müller“ → „wie L_12“).
- **R3** Die Pseudonymzuordnung gilt nur für einen Aufruf und bleibt im System; der Anbieter darf Daten nicht zum Training verwenden (Vertrag, ⚑ prüfen).
- **R4** Was die KI liefert, wird vor der Anzeige geprüft; fällt die Prüfung durch, sieht der Mensch „Die KI konnte das nicht sicher übersetzen“ und den Fallback, nicht die fehlerhafte Antwort.
- **R5** KI-Vorschläge sind gekennzeichnet und werden erst durch eine menschliche Handlung wirksam (bestätigen, annehmen); diese Handlung ist der Vorgang, der KI-Aufruf ist sein Bezug.
- **R6** Keine KI-Funktion trifft oder bereitet Entscheidungen mit rechtlicher Wirkung für Schüler/innen vor, die ein Mensch nur noch abnickt (Noten, Versetzung, Maßnahmen, FA-2205); Zeugnisbemerkungen (Phase 3) nur als Formulierungshilfe aus Stichpunkten der Lehrkraft.
- **R7** Je Schule und Funktion: ein/aus, Anbieter, Budget je Monat; bei Budgetende oder Ausfall greift der Fallback, die Planung läuft weiter (FA-2206, FA-413).
- **R8** Das Protokoll speichert den Prüfwert der Eingabe, nicht die Eingabe selbst; die vollständige Eingabe wird nur bei aktivierter Fehlersuche und kurz (Schulregel, Standard 7 Tage) aufbewahrt.
- **R9** Erkannte Belegangaben sind Vorschläge: Die einreichende Person bestätigt sie, gespeichert wird die bestätigte Fassung getrennt vom unveränderten Original (FK-09 R10). Belegbilder können Namen Dritter enthalten (Kundenkarte, Lieferanschrift); für Cloud-Anbieter gilt deshalb dieselbe Datenschutzfreigabe wie für alle Dokumente, sonst nur lokale Texterkennung.

## Ablauf eines KI-Aufrufs

1. Fachfunktion ruft eine KI-Funktion mit Fachdaten auf.
2. **Freigabeprüfung:** Funktion aktiv? Budget vorhanden? Anbieter lokal oder Cloud?
3. **Pseudonymisieren** (bei Cloud): Personen, Lerngruppen, Räume → Kürzel; unzulässige Kategorien entfernen.
4. **Aufruf** mit Ausgabeschema (strukturierte Ausgabe bzw. Werkzeugaufruf).
5. **Prüfen:** Schema, dann die fachlichen Prüfregeln der Funktion.
6. **Rückübersetzen** der Kürzel.
7. **Protokollieren** (KI-Aufruf) und Vorschlag anzeigen.

## Rollen und Rechte

| Tätigkeit | Schulleitung | Systemverwaltung | Datenschutzbeauftragte/r | alle Nutzenden |
| --- | --- | --- | --- | --- |
| Funktionen ein/aus, Budget | ja | technisch (Anbieter, Schlüssel) | lesen | – |
| KI-Protokoll lesen | Zusammenfassung | technisch | ja | eigene Aufrufe |
| KI-Funktion nutzen | nach Fachrecht der Funktion | | | |

## Grenzfälle und Beispiele

- Der Wunschtext enthält eine Diagnose („wegen meiner Chemotherapie nur vormittags“): Die Vorprüfung erkennt Gesundheitsbegriffe, entfernt den Begründungsteil vor dem Aufruf und weist die Lehrkraft darauf hin, dass der Grund nicht gespeichert wird; die Regel wird hart nur über Bestätigung der Schulleitung (FK-05 R3).
- Der Anbieter liefert Bausteine, die es nicht gibt: Prüfung schlägt fehl (R4), Fallback-Formular erscheint vorausgefüllt mit dem, was gültig war.
- Lokales Modell beim Träger: keine Pseudonymisierung nötig nach Datenschutzfreigabe, Prüfung und Protokoll bleiben gleich.

## Entscheidungen und offene Punkte

- Festlegung F4 (KI nur aus Bausteinkatalog).
- Entschieden (Anforderungen „KI-Betrieb“, 22.11.2026): Pilot mit Cloud-API und Pseudonymisierung; Datenschutzfreigabe und KI-Verordnung (NFA-09 ⚑ prüfen) vor Phase 1.
