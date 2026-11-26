# Spezifikation

**Die Dateien hier sind die maßgebliche Fassung** der Spezifikation von SchulPerfekt. Änderungen an Anforderungen, Architektur und
Fahrplan werden direkt in diesen Dateien gemacht und zusammen mit dem Code committet. UC-, FA- und NFA-Nummern werden nie neu vergeben.

| Datei | Inhalt | Stand |
|---|---|---|
| [anforderungen/](anforderungen/README.md) | Einzeldateien: Ziel, Rollen, 34 Moduldateien (je Modul Anwendungsfälle und funktionale Anforderungen), nichtfunktionale Anforderungen, Wirkungsketten, Schnittstellen, Phasenplan, Entscheidungen | Entwurf 9, 22.11.2026 |
| [fachkonzepte/](fachkonzepte/README.md) | Fachkonzepte FK-00 bis FK-12 für Phase 0 und 1: Begriffe, fachliches Datenmodell, Abläufe, Regeln, Rechte, Ereignisse | Entwurf 1, 22.11.2026 |
| [architektur.md](architektur.md) | Architektur: Tech-Stack, Datenbank PostgreSQL, Struktur, Geräteverwaltung Android, Signatur und Zertifikate, Betrieb, Tests | Entwurf 2, 22.11.2026 |
| [designschema.md](designschema.md) | Designschema: Logo, Farben, Schrift, Raster, Bausteine; Werte in `src/SchulPerfekt.Web/wwwroot/design/schulperfekt.css` | Entwurf 1, 22.11.2026 |
| [prototyp/](prototyp/index.html) | Klickbarer Mock des Endausbaus: alle 34 Module, Eltern- und Lehrkräfte-App, Lagebild, Trägerportal; erfundene Daten. Bilder: `node werkzeuge/mock-bilder.cjs` | Entwurf 1, 22.11.2026 |
| [datenmodell.md](datenmodell.md) | Datenmodell: Grundregeln, Zeitlichkeiten, alle Tabellen mit Spalten und Verweisen je Bereich (Tabellenteil erzeugt mit `python werkzeuge/datenmodell.py`) | Entwurf 1, 22.11.2026 |
| [fahrplan.md](fahrplan.md) | Fahrplan: Iterationen I0–I4 (umgesetzt), I5 Abnahme und Härtung, I6 Testsystem, I7–I9 Phase 2, Ausblick | Entwurf 1, 22.11.2026 |

Rechtliche Angaben, die noch gegen die geltende Fassung zu prüfen sind, tragen die Markierung „⚑ prüfen“.
