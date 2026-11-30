# FK-11 Bedienhilfen und Lernprogramm

Stand: 22.11.2026 · Entwurf 1

## Kurzfassung

Bedienhilfen sind kein Zusatz, sondern Teil jeder Funktion: Jede Prüfung liefert einen erklärten Grund (gesperrte Aktionen erklären),
jede Aktion liefert Folgeschritte, und „Was als Nächstes?“ sammelt für die angemeldete Person alles Anstehende in sinnvoller
Reihenfolge. Darauf baut das Lernprogramm auf: Touren sind Daten, laufen an der echten Oberfläche und werden in der Testpipeline
automatisch durchgespielt; Einarbeitungspfade bündeln sie je Rolle; die Übungsumgebung ist eine Beispielschule im Ausführungskontext
„Übung“ (FK-00 F5).

## Bezug

- UC-3201 bis UC-3205, UC-3207, UC-3209 (UC-3206, UC-3208 Phase 2); FA-3201 bis FA-3210, FA-3212 bis FA-3214, FA-3216 bis FA-3218 (FA-3211, FA-3215 Phase 2)
- Übernommen aus VhsPerfekt: `BegruendeterButton` mit `Freigabe`, `NaechsteSchritte`, Touren als JSON mit automatischer Tourprüfung
- Benachbart: alle Fachkonzepte (Abschnitte „Bedienung“), [FK-09](09-aufgaben-und-dokumente.md)

## Begriffe

| Begriff | Bedeutung |
| --- | --- |
| Prüfergebnis | erlaubt, Grundcode, Text, wer darf, Abhilfe (FK-00) |
| Folgeschritt | Aktion mit Text, Sprungziel, Hauptschritt ja/nein, aus dem Anwendungsfall |
| Anstehender Schritt | Eintrag in „Was als Nächstes?“: Art, Bezug, Dringlichkeit, Begründung, Sprungziel, Quelle |
| Tour | Folge von Schritten an der echten Oberfläche: Ziel (sichtbarer Text oder Feldbeschriftung), Sprechblase, Fortsetzungsbedingung |
| Einarbeitungspfad | Folge von Touren je Rolle mit Richtzeit und Abschlusszusammenfassung |
| Lernstand | je Person: Touren begonnen, abgeschlossen, übersprungen |
| Übungsumgebung | Beispielschule mit fiktiven Daten, zurücksetzbar, Ausführungskontext „Übung“ |
| Rückmeldung | „Hier komme ich nicht weiter“ oder Daumen je Tour, mit Seiten- und Schrittkontext, ohne Personendaten |

## „Was als Nächstes?“ (FA-3205, UC-3204)

Quellen der anstehenden Schritte (Phase 0–1):

| Quelle | Beispiel | Dringlichkeit |
| --- | --- | --- |
| Aufgaben (FK-09) | „Unerklärtes Fehlen: 3 Kinder“ | Fälligkeit, eskaliert = höchste |
| Stunden ohne Eintrag (FK-07) | „2 Stunden diese Woche ohne Anwesenheit“ | ab Folgetag hoch |
| Offene Bestätigungen (FK-08) | Eltern: „Elternbrief Wandertag bestätigen“ | Frist |
| Entschuldigungen, Beurlaubungen | Klassenleitung: „4 Entschuldigungen prüfen“ | Frist |
| Vertretung (FK-06) | Vertretungsplanung: „6 offene Fälle heute“; Lehrkraft: „Vertretung 3. Std. 8a bestätigen“ | Beginn der Stunde |
| Unterbrochene Assistenten (FA-3208) | „Schuljahreswechsel: Schritt 4 von 9“ | gering, außer Stichtag naht |
| Neue Wünsche (FK-05) | Planung: „5 neue Wünsche prüfen“ | gering |
| Fällige Wahlen und konstituierende Sitzungen (ab Phase 2, FA-3308) | Klassenleitung: „Klassensprecherwahl 7b bis 30.09.“, „Erster Klassenpflegschaftsabend: Einladungsfrist läuft am 12.09. ab“ | Frist |
| Aufnahmeverfahren (FK-12) | Schulleitung: „Anmeldezeitraum endet Freitag – 12 Anmeldungen ohne Nachweis“ | Frist |
| Einarbeitung | „Tour ‚Erste Stunde erfassen‘ (3 min)“ | gering |

Regeln:

- **R1** Reihenfolge: Dringlichkeit (Zeitpunkt, an dem es zu spät ist), dann Ablaufreihenfolge (was zuerst erledigt sein muss), dann Alter. Jeder Eintrag sagt, warum er dort steht („fällig heute 12:00“).
- **R2** Einträge werden berechnet, nicht gespeichert (außer Aufgaben); was erledigt ist, verschwindet sofort.
- **R3** Jeder Eintrag springt direkt in die Maske, in der er erledigt wird; nach Erledigung bietet der Folgeschritt „Nächster Schritt“ den nächsten Eintrag an.
- **R4** Die Liste zeigt nur, was die Person selbst tun darf (Rechteprüfung je Eintrag).

## Gesperrte Aktionen und Folgeschritte (FA-3206, FA-3207)

- **R5** Jede deaktivierte Schaltfläche, jedes gesperrte Feld zeigt den Text des Prüfergebnisses als Tooltip und für Bildschirmleser, bei „wer darf“ und „Abhilfe“ mit Link.
- **R6** Nach jeder abgeschlossenen Aktion erscheinen die Folgeschritte des Anwendungsfalls; der Hauptschritt ist hervorgehoben. Die UC-Tabelle der Anforderungen ist die Quelle; ein Architekturtest prüft, dass jeder UC mit Phase ≤ aktueller Phase seinen Folgeschritt anbietet (Tour oder Oberflächentest).
- **R7** Leere Zustände erklären und bieten den ersten Schritt an (FA-3213).
- **R8** Einfache Aktionen sind rückgängig machbar (Rückgängig-Leiste für einige Sekunden bzw. Gegenvorgang); Massenaktionen zeigen vorher eine Vorschau (FA-3214, FK-00 R11).
- **R8a** Fehleingaben sind korrigierbar (FA-3235): 30 Minuten ohne Begründung für die eintragende Person, danach und für die Verwaltung mit Begründung; Storno statt Löschen, damit nichts spurlos verschwindet.

## Touren (FA-3201, FA-3202, FA-3218)

| Angabe | Inhalt |
| --- | --- |
| Kennung, Titel, Rolle(n), Richtzeit | „Erste Stunde erfassen“, Lehrkraft, 3 min |
| Startseite und Voraussetzungen | z. B. „Übungsumgebung, Lehrkraft L_Beispiel“ |
| Schritte | Ziel über sichtbaren Text/Feldbeschriftung, Sprechblase (in einfacher Sprache, mehrsprachig), Fortsetzung: Klick, Eingabe, Seitenwechsel oder „Weiter“ |
| Version | gehört zur Oberflächenversion |

- **R9** Touren sind Daten im Repository und werden mit der Oberfläche versioniert.
- **R10** Die Testpipeline spielt jede Tour in der Übungsumgebung durch (wie `tests/Touren/tourpruefung.mjs` in VhsPerfekt); eine Tour, deren Ziel nicht mehr gefunden wird, lässt den Build scheitern.
- **R11** Touren sind tastaturbedienbar, ohne Zeitlimit, mit Bildschirmleser-Text und auf 360 px Breite nutzbar; Eltern- und Schüler-App haben eigene Touren.

Einarbeitungspfade (FA-3203, UC-3201): je Rolle eine Folge, z. B. Klassenleitung: Anmelden und App → Stunde erfassen → Thema und
Hausaufgabe → Krankmeldungen verstehen → Entschuldigung prüfen → Elternbrief mit Rücklauf → Klassenbuch abzeichnen. Beim ersten
Anmelden angeboten, jederzeit fortsetzbar, Abschluss mit „Das können Sie jetzt“. Der Lernstand gehört der Person; die Schulleitung sieht
ab Phase 2 nur Gruppenzahlen (FA-3215).

„Was ist neu?“ (FA-3212): Nach einem Update je Rolle eine Liste geänderter Abläufe mit Mini-Tour, abschaltbar.

## Übungsumgebung (FA-3204, UC-3203)

- Eine eigene Schule „Übungsschule“ in der Installation mit vollständigen fiktiven Daten: Klassen, Stundenplan, Familien mit Sonderfällen (Wechselmodell, Sperre, Geschwister), Abwesenheiten, Nachrichten; ab Phase 2 fiktive Notfallinformationen.
- **R12** Ausführungskontext „Übung“: Postausgang sammelt in einer Übungs-Postbox (die Person sieht „Diese Mail wäre an … gegangen“), keine Schnittstellen.
- **R13** Jede Person kann die Übung aus dem Echtbetrieb betreten und erhält dort eine Übungsidentität mit ihrer Rolle (Lehrkraft übt als Lehrkraft); Rückkehr mit einem Klick, deutlich anderes Farbschema und Banner.
- **R14** Zurücksetzen je Person (eigene Übungsänderungen verwerfen) und nächtlich für alle.

## Kontexthilfe und Hilfeseite (FA-3209, FA-3210)

Je Seite und Feld ein Fragezeichen mit kurzem Text in einfacher Sprache, Beispiel, Glossarbegriff und passender Tour. Die Hilfeseite
zeigt Grundprinzipien (Änderung ab Datum vs. Korrektur, Bestätigungsregeln, Trockenlauf) und Abläufe je Rolle, erzeugt aus denselben
Daten wie die Touren. Eine Suche findet Hilfe, Touren und Funktionen.

## Rückmeldung und Dokumentation (FA-3216, FA-3217)

„Hier komme ich nicht weiter“ speichert Seite, Tourschritt, Rolle und Zeitpunkt, keine Inhalte der Seite. Die Auswertung zeigt Schritte,
an denen viele abbrechen. Für Projekt- und Pilotphase sind Dokumentation und Spezifikation in der Anwendung je Abschnitt kommentierbar
(wie VhsPerfekt: Kommentare mit Status, Export als Markdown).

## Rollen und Rechte

| Tätigkeit | alle | Schulleitung | Systemverwaltung |
| --- | --- | --- | --- |
| Touren, Übung, Hilfe nutzen | ja | ja | ja |
| eigenen Lernstand sehen | ja | | |
| Lernstand der Gruppe (aggregiert) | | ab Phase 2 | |
| Übungsumgebung für alle zurücksetzen | | | ja |
| Rückmeldungen auswerten | | Zusammenfassung | ja |

## Grenzfälle und Beispiele

- Eine Tour „Elternbrief mit Rücklauf“ wird im Echtbetrieb gestartet: Sie fragt, ob in der Übung geübt werden soll; im Echtbetrieb endet sie vor dem Versand mit dem Hinweis „Jetzt würden Sie senden“.
- Die Oberfläche benennt „Abwesenheit melden“ in „Krank melden“ um: Die Tourprüfung schlägt fehl (R10), die Tour wird im selben Commit angepasst.
- Eine Lehrkraft ohne Klassenleitung sieht keine Klassenleitungs-Touren im Pfad, kann sie aber in der Übung mit Übungsrolle ausprobieren.

## Entscheidungen und offene Punkte

- Festlegung F5 (Übung als Ausführungskontext, gleicher Code wie Echtbetrieb).
- Offen: Format der Touren (JSON wie VhsPerfekt) und Testwerkzeug hängen vom Tech-Stack ab; fachlich gelten R9–R11 unabhängig davon.
