# Abnahme-Drehbuch Phase 0 und 1

Stand: 23.11.2026 · Grundschule am Lindenhof, Lindenbrück (erfundene Demodaten) · Fahrplan I5

Das Drehbuch spielt eine Schulwoche durch. Jeder Schritt hat einen **automatischen Nachweis** (Test, läuft bei `dotnet test`) und eine
**Sichtprüfung** in der laufenden Anwendung (`dotnet run --project src/SchulPerfekt.Web`, http://localhost:5300, Testanmeldung).
Touren und Barrierefreiheit prüft `node werkzeuge/browserpruefung.mjs` gegen den laufenden Server. Für Schritte, die eine Unterrichtszeit
brauchen, den Server mit `-- --Entwicklung:Zeitpunkt=2026-11-23T07:05:00+01:00` starten (Montag, 7:05 Uhr).

## Montag

| Nr. | Wer | Schritt | Erwartung | Automatischer Nachweis | Sichtprüfung |
| --- | --- | --- | --- | --- | --- |
| 1 | Julia Berger (Mutter) | 7:10 Uhr: Mia in der App krankmelden | Bestätigung mit Uhrzeit; keine Entschuldigung nötig, weil vor Unterrichtsbeginn | `Phase1Tests.W1_Krankmeldung_Vorbelegung_Erfassung_Fehlzeit_entschuldigt` | /app/krankmeldung |
| 2 | Katrin Lorenz (Lehrkraft 2b) | 1. Stunde: Anwesenheit erfassen | Mia ist als „krank gemeldet“ vorbelegt; Fehlzeit gilt als entschuldigt | dto. | /klassenbuch, App „Meine Stunden“ |
| 3 | Katrin Lorenz | Ben (krank gemeldet) sitzt doch in der Klasse | als anwesend erfassbar; Sekretariat und Klassenleitung erhalten eine Aufgabe, Eltern eine Nachricht (NFA-21) | `RobustheitTests.Krank_gemeldetes_Kind_ist_doch_da…` | /aufgaben als Sekretariat |
| 4 | Sekretariat (Nachfrage) | Noah fehlt ohne Meldung | Nachfrage an die Eltern, Aufgabe im Sekretariat; schließt sich mit späterer Krankmeldung | `Phase1Tests.Nachfrage_bei_unerklaertem_Fehlen…` | /aufgaben, Postfach (Mock) |

## Dienstag

| Nr. | Wer | Schritt | Erwartung | Automatischer Nachweis | Sichtprüfung |
| --- | --- | --- | --- | --- | --- |
| 5 | Jana Weber (Lehrkraft) | meldet sich in der App krank | offene Stunden erscheinen sofort in der Vertretung | `Phase1Tests.W2_Lehrkraft_krank_Vorschlag_Freigabe_Benachrichtigung` | /vertretung |
| 6 | Tobias Kranz (Konrektor, Vertretungsplanung) | Vorschlag erzeugen, prüfen, freigeben | jeder Fall mit Begründung, kein ersatzloser Entfall solange Personal frei; Benachrichtigung über den Postausgang | dto. | /vertretung, Monitor |
| 7 | Lehrkraft der Vertretung | Vertretung in der App bestätigen | Kenntnisnahme erfasst, sonst Aufgabe nach Frist | nur Sichtprüfung (automatischer Test fehlt noch) | App „Gesehen“ |

## Mittwoch

| Nr. | Wer | Schritt | Erwartung | Automatischer Nachweis | Sichtprüfung |
| --- | --- | --- | --- | --- | --- |
| 8 | Katrin Lorenz | Elternbrief „Wandertag“ an die 2b mit Bestätigung durch alle Sorgeberechtigten, persönlich signiert | Vorschau mit Kanälen; Versand nur signiert; Wechselmodell: beide Eltern erhalten den Brief | `Phase1Tests.Elternbrief_mit_Regel_alle_Wechselmodell_und_Bestaetigungsstand` | /nachrichten, /signatur |
| 9 | Julia Berger, Stefan Krause | bestätigen nacheinander | Stand „teilweise“, dann „erfüllt“; der zweite Elternteil sieht die erste Antwort | dto. | App „Nachrichten“ |
| 10 | Katharina Vogt | Beurlaubung vor den Ferien beantragen | zuständig ist die Schulleitung (Landesregel); Bescheid persönlich signiert; Klassenbuch zeigt „beurlaubt“ | `Phase1Tests.Beurlaubung_vor_Ferien…` | /beurlaubungen |

## Donnerstag

| Nr. | Wer | Schritt | Erwartung | Automatischer Nachweis | Sichtprüfung |
| --- | --- | --- | --- | --- | --- |
| 11 | Sekretariat | Neuaufnahme mit Dublettenprüfung | Dubletten nach Kölner Phonetik; Konto und Zugangsbrief automatisch | `PersonenUndRechteTests.Neuaufnahme_mit_Dublettenpruefung…` | /personen/neu |
| 12 | Schulleitung | Personenakte Mia: Familie | Wechselmodell mit Rhythmus, „heute hier“; Notfallkontakte vollständig, Zuständige hervorgehoben | `WechselmodellTests` | /personen → Mia → Familie |
| 13 | Schulleitung | „Warum darf Jonas Brandt keine Fehlzeitgründe sehen?“ | Prüfablauf mit Klartext und wer es darf | `OberflaechenfundeTests.Warum_darf…` | /rechte |

## Freitag

| Nr. | Wer | Schritt | Erwartung | Automatischer Nachweis | Sichtprüfung |
| --- | --- | --- | --- | --- | --- |
| 14 | Schulleitung, Sekretariat | Aufnahmeverfahren mit Überhang, Losverfahren, Freigabe | 108 Plätze, Geschwisterkind bevorzugt, Losprotokoll; Freigabe durch zwei Personen | `JahresplanungTests.Aufnahme_Trockenlauf_Los_Freigabe…` | /aufnahme |
| 15 | Schulleitung, Konrektor | Schuljahreswechsel: Vorschläge, Klassenbildung, Trockenlauf, Freigabe, Rücknahme | Trockenlauf ändert nichts; Teams wandern als Team; Rücknahme vor Stichtag stellt den alten Stand her | dto. | /schuljahreswechsel |
| 16 | Katrin Lorenz | Bildschirme ansehen, eigenen Bildschirm zeigen, Prüfungsmodus von Hand | nur in eigener Stunde (sonst mit Begründung), Hinweis auf dem Gerät, ohne Aufzeichnung | `BildschirmTests`, `android/geraete-app/werkzeuge/emulator-test.ps1` | /bildschirme |
| 17 | Systemverwaltung | Gerät einrichten, sperren, zurücksetzen | QR-Einrichtung, Befehle in Sekunden, Fernlöschen meldet ab | `GeraeteTests`, Emulator-Test | /geraete |

## Querschnitt

| Prüfung | Nachweis |
| --- | --- |
| Datenregeln (Zeitlichkeit, Fremdschlüssel, keine Listen in Spalten, Anzeigetexte) | `ArchitekturTests`, `OberflaechenfundeTests.Mehrwortige_Aufzaehlungswerte…` |
| Protokoll unveränderlich mit Prüfsummenkette | `DatenbankTests` (Infrastruktur) |
| Nur der Postausgang wirkt nach außen, keine Personendaten im Log | `OberflaechenTests` (Web) |
| Touren und Barrierefreiheit (Beschriftungen, Namen, Überschriften, Sprache) | `node werkzeuge/browserpruefung.mjs` – Stand 23.11.2026: 6 Touren, 33 Seiten, 0 Funde |

## Ergebnis

| Datum | Stand | Tests | Browserprüfung | Offen |
| --- | --- | --- | --- | --- |
| 23.11.2026 | `main` nach I5-Arbeitspaket „Drehbuch und Browserprüfung“ | alle grün | 0 Funde | siehe Fahrplan I5 (PDF-Signatur, Importe, Lasttest, RLS) |
