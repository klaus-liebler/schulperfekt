# FK-15 Unterrichts-Apps: eingebaut oder angebunden

Stand: 24.11.2026 · Entwurf 1 (Auftrag von Klaus, 24.11.2026: Podium weniger hervorheben, stattdessen ein Konzept „Unterrichts-Apps“)

## Kurzfassung

Alles, was Lehrkräfte und Kinder im Unterricht digital **benutzen** – Quiz und Abstimmung, Geometrie, interaktive Übungen, Zeichenfläche,
Lese- und Rechen-Apps –, ist eine **Unterrichts-App**. Es gibt genau zwei Arten: **eingebaute** Apps laufen in SchulPerfekt bzw. auf dem
Schulserver (Daten bleiben in der Schule, Anmeldung über SchulPerfekt, kein Vertrag mit Dritten nötig), **angebundene** Apps gehören einem
externen Anbieter und werden über LTI 1.3 oder einen Link mit Freigabe der Schule eingebunden. Für beide gilt derselbe Ablauf: die Schule
nimmt eine App in den **Katalog** auf und gibt sie frei, die Lehrkraft **setzt sie in einer Lerngruppe ein**, die Kinder öffnen sie mit ihrem
Konto, Ergebnisse kommen – wo möglich – zurück. Podium ist eine eingebaute App unter mehreren, kein eigener Bereich.

## Bezug

- Modul 14 (UC-1410 bis UC-1414, FA-1407, FA-1413, FA-1417 bis FA-1430); neu FA-1431 bis FA-1434
- Benachbart: [FK-11](11-bedienhilfen.md) (Bedienung), Geräteverwaltung (Modul 15: Android-Paket je App, Unterrichtsprofil), Leistung (Modul 6: Übernahme ins Notenbuch)
- Löst die bisherige Dreiteilung der Navigation („Podium (Quiz)“, „Werkzeuge“, „Lern-Apps“) ab

## Begriffe

| Begriff | Bedeutung |
| --- | --- |
| Unterrichts-App | etwas, das im Unterricht von Lehrkraft und Kindern benutzt wird; Eintrag im Katalog der Schule |
| Eingebaute App | läuft in SchulPerfekt oder auf dem Schulserver: **Podium** (Quiz, Abstimmung, Direktfrage), **GeoGebra**, **H5P**, **Zeichenfläche** (Excalidraw); Stand und Ergebnisse liegen in der Schuldatenbank bzw. im Ordner des Kindes |
| Angebundene App | externer Anbieter (z. B. Anton, Antolin, Bettermarks); Start über **LTI 1.3** (Pseudonym, Rolle, Lerngruppe als Pseudonym) oder als **Link**; nur mit Freigabe (Auftragsverarbeitung, Altersgrenze, Vorname ja/nein) |
| Katalog | Liste der Apps der Schule mit Art, Einbindung, Freigabe und Android-Paket |
| Einsatz | eine App in einer Lerngruppe mit Titel, Auftrag und ggf. Vorlage (eine Podium-Runde ist ein Einsatz) |
| Ergebnis | was zurückkommt: Antworten einer Podium-Runde, Abgaben (GeoGebra, Zeichnung), Punkte über LTI, wo der Anbieter sie liefert |

## Fachliches Datenmodell

Keine neuen Tabellen: die bestehenden Gegenstände tragen das Konzept.

| Gegenstand | heute | Rolle im Konzept |
| --- | --- | --- |
| `Lernapp` mit `Einbindung` (Link, LTI 1.3, GeoGebra, H5P, Excalidraw) | Katalog der Schule | **Art** ergibt sich aus der Einbindung: GeoGebra, H5P, Excalidraw = eingebaut; Link, LTI = angebunden (abgeleitet, nicht gespeichert) |
| Podium (Quiz, Runde, Antworten) | eigene Tabellen | eingebaute App mit eigener Oberfläche; immer im Katalog sichtbar, ohne Freigabe (keine Daten an Dritte) |
| `Lernappfreigabe`, `Lernappnutzung` | Freigabe der Schule, Freischaltung je Lerngruppe | unverändert, gelten nur für angebundene Apps verpflichtend |
| Werkzeugeinsatz, Abgaben | Werkzeug-Rahmen | Einsatz und Ergebnis eingebauter Apps |

## Abläufe

1. **Katalog pflegen** (Systemverwaltung, Schulleitung): App aufnehmen, Einbindung wählen; angebundene Apps freigeben (Vertrag, Altersgrenze, Vorname). Eingebaute Apps sind sofort nutzbar.
2. **Einsetzen** (Lehrkraft): auf der Seite „Unterrichts-Apps“ eine App wählen → eingebaut: Podium-Runde starten bzw. Werkzeug mit Auftrag einsetzen; angebunden: für die Lerngruppe freischalten (Klassenliste mit Pseudonymen).
3. **Benutzen** (Kinder): Schüler-App „Werkzeuge“ bzw. Podium-Handyansicht, Anmeldung über SchulPerfekt (LTI für angebundene).
4. **Ergebnisse**: Podium-Auswertung → Notenbuch (Übernahme durch die Lehrkraft), Abgaben im Ordner des Kindes, LTI-Punkte wo verfügbar.

## Regeln

- **R1** Die Art (eingebaut/angebunden) ergibt sich aus der Einbindung und wird nirgends doppelt gespeichert.
- **R2** Eingebaute Apps übermitteln nichts an Dritte; sie brauchen keine Freigabe nach Auftragsverarbeitung, nur die Lizenzprüfung der Schule (GeoGebra ⚑).
- **R3** Angebundene Apps erhalten nur ein Pseudonym je App, Rolle und Lerngruppe als Pseudonym; der Vorname nur mit Erlaubnis (FA-1420, FA-1429).
- **R4** In Oberfläche und Präsentationen erscheinen Unterrichts-Apps gleichrangig; keine einzelne App (auch nicht Podium) ist ein eigener Navigationspunkt.

## Bedienung

- Ein Navigationspunkt **„Unterrichts-Apps“** (Bereich Unterricht) mit zwei Abschnitten „In SchulPerfekt eingebaut“ und „Angebunden (externe Anbieter)“; jede Karte nennt, wohin Daten gehen.
- Die bisherigen Seiten bleiben als Unterseiten: Podium (`/quiz`), Werkzeuge (`/werkzeuge`), App-Katalog (`/lernapps`); die Alles-Suche findet sie weiterhin.

## Entscheidungen und offene Punkte

- **Einordnung:** GeoGebra, H5P und die Zeichenfläche gelten als **eingebaut**, weil sie selbst gehostet auf dem Schulserver laufen (Klaus: „ggf. GeoGebra/H5P je nach Einordnung“). Wird eine App beim Anbieter gehostet (z. B. GeoGebra-Classroom in der Cloud), ist sie angebunden.
- Weitere eingebaute Apps (z. B. Etherpad, Whiteboard) passen ohne Modelländerung als neue Einbindung.
