# Präsentationen

| Ordner | Für wen | Dateien |
| --- | --- | --- |
| `schulleitung/` | Schulleitungen | `schulleitung.pptx` (bearbeitbar, mit Sprechernotizen), `schulleitung.pdf` |
| `schultraeger/` | Stadtverwaltung als Schulträger | `schultraeger.pptx`, `schultraeger.pdf` |
| `schulwoche/` | alle (Vortrag, Messe, Kollegium) | `schulwoche.pptx`, `schulwoche.pdf` – „Eine turbulente Schulwoche in der Lindenhofschule“, 93 Folien mit **echten Bildschirmfotos** |

Beide zeigen den **Endausbau** an exemplarischen Abläufen aus dem Schulalltag. Leitbild: „Der ganze Schulalltag. Digital und in
einer Hand.“ Botschaft: „Egal, was los ist: SchulPerfekt hilft, den Fokus auf das Wesentliche zu legen. Auf die Kinder.“
Alle Bilder stammen aus dem klickbaren Mock (`docs/spezifikation/prototyp/`) und zeigen **erfundene Daten**.
Platzhalter in eckigen Klammern (Termin, Kontakt, Kosten) vor dem Vortrag füllen.

Pflege:

- Inhalt je Präsentation in `folien.json` (Texte, Schritte, Bild, Sprechernotiz), Bilder in `bilder/`.
- Bauen: `python werkzeuge/praesentation.py` (python-pptx, Pillow) schreibt die `.pptx` neu; die PDF entsteht daraus mit
  PowerPoint („Speichern unter → PDF“) oder `soffice --headless --convert-to pdf <datei>.pptx`.
- Neue Bildschirmfotos: `node werkzeuge/mock-bilder.cjs`, dann ohne Seitenleiste zuschneiden und nach `bilder/` legen.
- Die Online-Fassung (Claude-Folien) ist privat und wird separat gepflegt.

## „Eine turbulente Schulwoche“ (echte Bildschirmfotos)

Die Geschichte (Prolog, Montag bis Freitag, je ein Kapiteltrenner zum Überspringen) steht in `schulwoche/szenen.py`; daraus entstehen
`folien.json` und `drehbuch.md`. Die Ereignisse der Woche erzeugt die laufende Anwendung selbst über die echten Dienste
(`src/SchulPerfekt.Web/Startdaten/Schulwoche.cs`, nur Entwicklung mit verschobener Uhr). Neu fotografieren:

1. Server mit leerer Datenbank im Entwicklungsmodus starten, z. B.
   `dotnet run --project src/SchulPerfekt.Web --launch-profile http -- --Entwicklung:Zeitpunkt=2026-11-23T06:45:00+01:00 --Video:Adresse=https://meet.lindenbrueck.example --Video:AppId=schulperfekt --Video:Geheimnis=<beliebig> --Netz:Maildomaene=lindenhof.example`
2. `node werkzeuge/app-bilder.mjs docs/praesentation/schulwoche/aufnahmen.json <ordner>` – stellt die Uhr Tag für Tag, lässt die Szenen laufen und
   fotografiert (Verwaltung 1600 × 1000, Handy 390 × 844, jeweils doppelte Pixeldichte).
3. `py -3 docs/praesentation/schulwoche/bilder.py <ordner>` legt die Bilder ohne Seitenleiste als JPEG nach `schulwoche/bilder/`, dann
   `py -3 docs/praesentation/schulwoche/szenen.py` und `python werkzeuge/praesentation.py schulwoche`; PDF mit PowerPoint.

Die Module 23 bis 31 haben inzwischen eine erste Oberfläche; in der Schulwoche stehen sie noch auf der Ausblick-Folie (ohne Bild), im Foliensatz für Schulleitungen mit eigenen Folien (Beratung und Kinderschutz, Konferenzen, Empfang und Mensa, Schulleben).

## „Sicherheit, Datenschutz und Betrieb“

Gemeinsam für alle Anwendungen auf Basis von coreperfect, gepflegt im coreperfect-Repository
([PDF](https://github.com/klaus-liebler/coreperfect/blob/main/docs/praesentation/sicherheit-datenschutz-betrieb/sicherheit-datenschutz-betrieb.pdf)).
Was davon in SchulPerfekt gilt: [sicherheit-und-betrieb.md](../sicherheit-und-betrieb.md).
