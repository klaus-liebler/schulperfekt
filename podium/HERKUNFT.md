# Herkunft: Podium

Leinwand (three.js-Welten, Figuren, Musik), Handy-Ansicht und Spielablauf (SignalR) stammen aus **Podium** von Klaus Liebler
(`klaus-liebler/podium`, MIT-Lizenz, Copyright (c) Klaus Liebler). Übernommen am 23.11.2026 aus dem Stand `86c156d`,
nachgezogen am 24.11.2026 auf den Stand `bec9f00` (Fragetypen Schätzfrage und Reihenfolge, Erklärung und Notizen, Markdown mit Bildern,
Fernbedienung, Fragenauswahl und Überspringen; FA-1435 bis FA-1438). Nicht übernommen, weil Podium-eigen: Papierkorb, Kurs-PIN, Teilen per
Link, Musik und 3D-Welt je Quiz, Direktfragen-Vorlagen, KI-Vorschläge, Auswertungsseite (SchulPerfekt hat eigene unter `/quiz/runde/…`).

| Teil | Quelle in Podium | in SchulPerfekt | Anpassungen |
| --- | --- | --- | --- |
| Spielablauf, Punkte, Direktfragen | `Game/Game.cs`, `GameManager.cs`, `GameHub.cs`, `Views.cs` | `src/SchulPerfekt.Web/Podium/` | Runde aus dem Quizdienst, Beitritt mit Konto (`KontoJoin`), fehlende Kinder auf der Leinwand, Speichern über den Quizdienst statt SQLite, Direktfragen anonym als Blitzfragen |
| Leinwand und Handy | `web/src` ohne Dozentenbereich, Editor, Anmeldung, Musikmanager | `podium/web/src` → gebaut nach `src/SchulPerfekt.Web/wwwroot/podium` | Route `#/konto/<pin>`, Anmeldung über SchulPerfekt, keine Google Fonts, Rückkehr nach `/quiz` |
| Fernbedienung | `web/src/views/remote-view.ts`, Endpunkt `games/{pin}/remote` | `podium/web/src/views/remote-view.ts`, `PodiumApi.cs` | Schlüssel nur für die Lehrkraft, die die Runde gestartet hat (`StarterPersonId`), Anmeldung über SchulPerfekt |
| Bilder in Fragen | `Teaching/TeachingApi.cs` (`api/media`) | `QuizDienst.BildAblegenAsync/BildAsync`, `PodiumApi.cs` | Inhalt in `Dateiinhalt` (Schuldatenbank), Tabelle `Quizbild`, Upload im Blazor-Editor |
| 3D-Modelle | `web/public/models` (Kenney, CC0) | `src/SchulPerfekt.Web/wwwroot/podium/models` | unverändert |
| Musik | `web/public/music` | `src/SchulPerfekt.Web/wwwroot/podium/music` | nur fünf gemeinfreie Stücke (CC0), keine Suno-Lieder |
| Quizformat | Export `podium-*.json` | `QuizDienst.AusPodium/ExportierenAsync` | Import und Export kompatibel |

Quizze, Fragen und Ergebnisse liegen normalisiert in der SchulPerfekt-Datenbank (`Domain/Podium`), nicht in Podiums SQLite.
Bauen der Oberfläche: `cd podium/web && npm ci && npm run build` (das Ergebnis unter `wwwroot/podium` ist eingecheckt, damit
`dotnet build` ohne Node auskommt).

MIT-Lizenztext von Podium:

MIT License

Copyright (c) 2026 Klaus Liebler

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

---------------------------------------------------------------------------------
Mitgelieferte Medien (web/public/music, web/public/models) stehen unter eigenen,
freien Lizenzen (CC0 bzw. gemeinfrei) – Nachweise in web/public/music/CREDITS.md
und web/public/models/KENNEY-LICENSE.txt.
