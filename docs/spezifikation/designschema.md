# SchulPerfekt – Designschema

Stand: 22.11.2026 · Entwurf 1 · Ansprechpartner: Klaus

<img src="../../src/SchulPerfekt.Web/wwwroot/design/logo.svg" alt="SchulPerfekt" height="56">

Farben, Schrift, Raster und Logo für alle Oberflächen von SchulPerfekt: Verwaltung (Blazor Server), App für Eltern und Lehrkräfte (PWA unter `/app`),
Monitore, Geräte-App (Android) und Dokumentation. **Einzige Quelle der Werte** ist
[`src/SchulPerfekt.Web/wwwroot/design/schulperfekt.css`](../../src/SchulPerfekt.Web/wwwroot/design/schulperfekt.css); die Stylesheets der
Oberflächen enthalten nur Aliase darauf, keine eigenen Farbwerte. Die Logo-Dateien liegen im selben Ordner und werden von der
Verwaltung, der PWA und dieser Dokumentation unmittelbar genutzt.

## Grundsätze

| Grundsatz | Bedeutung für die Gestaltung |
| --- | --- |
| Ruhig statt bunt | Viel Fläche, wenige Farben. Farbe trägt Bedeutung (Marke, Zustand, Kontext), nicht Dekoration. |
| Lesbar für alle | Text mindestens 4,5:1 Kontrast (WCAG 2.2 AA), Zustände nie nur über Farbe – immer mit Text oder Symbol (NFA Barrierefreiheit). |
| Große Flächen, klare Wege | Klickflächen mindestens 40 px in der Verwaltung, 48 px in der PWA; ein Hauptknopf je Bereich (FK-11 „Was als Nächstes?“). |
| Gesperrt heißt erklärt | Gesperrte Aktionen bleiben sichtbar, abgeblendet, mit Begründung (Tooltip bzw. Text) – nie einfach ausgeblendet. |
| Kontext sichtbar | Übung und Trockenlauf haben eine eigene Farbe (Violett) und ein Band oben; KI-Vorschläge sind als solche markiert. |
| Offline und datensparsam | Nur Systemschriften, keine Webfonts, keine Drittanbieter-Ressourcen. |
| Die Schule steht vorn | Briefe, Bescheinigungen und PDFs tragen den Briefkopf der Schule, nicht das SchulPerfekt-Logo. SchulPerfekt erscheint in der Software, nicht im Schriftverkehr der Schule. |

## Logo

| Datei | Verwendung |
| --- | --- |
| [`logo-marke.svg`](../../src/SchulPerfekt.Web/wwwroot/design/logo-marke.svg) <img src="../../src/SchulPerfekt.Web/wwwroot/design/logo-marke.svg" alt="" height="32"> | Bildmarke: Favicon, App-Symbol (PWA, Android), Seitenleiste, Kopf der PWA |
| [`logo.svg`](../../src/SchulPerfekt.Web/wwwroot/design/logo.svg) | Bild- und Wortmarke auf hellem Grund: Anmeldeseite, Dokumentation |
| [`logo-hell.svg`](../../src/SchulPerfekt.Web/wwwroot/design/logo-hell.svg) | Bild- und Wortmarke auf dunklem Grund (Monitore, Präsentationen) |

**Idee:** Ein Dach über vier Bausteinen – das Schulhaus, gebaut aus Teilen, die zusammenpassen („Craft“). Die vier Bausteine sind
zugleich ein Stück Stundenplan; ein Fenster leuchtet in Sonnengelb: Hier ist gerade jemand, hier passiert etwas.

**Regeln:**

- Schutzraum rundum mindestens ein Viertel der Markenhöhe; Mindestgröße 16 px (Favicon), Wortmarke ab 24 px Höhe.
- Wortmarke „School“ in Tinte (Gewicht 600), „Craft“ in Tanne (800); auf dunklem Grund weiß und Sonnengelb. In HTML wird die Wortmarke als
  Text gesetzt (`Schul<em>Perfekt</em>`), damit sie sich mit der Systemschrift verträgt.
- Nicht verzerren, nicht drehen, keine Schatten, keine anderen Farben; das gelbe Fenster bleibt oben rechts.

## Farben

![Farbtafel](../../src/SchulPerfekt.Web/wwwroot/design/farbtafel.svg)

Die Tafel wird aus `schulperfekt.css` erzeugt (`python werkzeuge/farbtafel.py`) und zeigt den jeweils besseren Kontrast zu Weiß bzw. Tinte.

| Rolle | Token | Wert | Verwendung |
| --- | --- | --- | --- |
| Primär | `--sc-tanne` | #1f5f45 | Hauptknöpfe, Links, aktive Navigation, Kopf der PWA; Weiß darauf 7,6:1 |
| Primär dunkel | `--sc-tanne-dunkel` | #164532 | gedrückt, Text auf Minze |
| Primär hell | `--sc-tanne-hell` | #3c7d61 | Hover (Weiß darauf 4,9:1) |
| Auswahl | `--sc-minze` | #ddefe6 | aktive Auswahl, Erfolgsmeldung, ruhige Hervorhebung |
| Akzent | `--sc-sonne` | #f2b33d | sparsam: Logo-Fenster, Zähler in der Navigation, Tour-Markierung; nur mit Tinte als Textfarbe (8,6:1) |
| Text | `--sc-tinte` | #17241e | Fließtext, Überschriften (16:1 auf Weiß) |
| Nebentext | `--sc-schiefer` | #56665d | Erläuterungen, Beschriftungen (6,1:1) |
| Hintergrund | `--sc-nebel` | #f5f7f4 | Seitenhintergrund |
| Fläche | `--sc-weiss` / `--sc-salbei` | #ffffff / #ebf1ec | Karten / Hover, zweite Fläche |
| Linie | `--sc-linie` | #d5ded8 | Rahmen, Tabellenlinien |
| Zustand gut | `--sc-gut` (+ `-hell`) | #2c7a4c | erledigt, in Ordnung |
| Zustand Warnung | `--sc-warn` (+ `-hell`) | #8f5400 | Hinweis, Frist naht, Abweichung |
| Zustand kritisch | `--sc-krit` (+ `-hell`) | #b3261e | Fehler, gesperrt, Entfall, Fernlöschen |
| Information | `--sc-info` (+ `-hell`) | #1f5a8a | neutrale Information |
| Übung/Trockenlauf | `--sc-uebung` (+ `-hell`) | #6b3f8f | Band und Primärfarbe im Übungsmodus (FK-11) |
| KI-Vorschlag | `--sc-ki` (+ `-hell`) | #3b3f9e | Kennzeichnung „Vorschlag (KI)“ (FK-10) |
| Monitor | `--sc-nacht*` | #0f1a13 … | dunkle Anzeige im Lehrerzimmer, mit eigener Entfall-/Vertretungsfarbe |

Im Übungsmodus wird `--sc-akzent` auf Violett umgestellt (`.sc-uebung`), damit niemand Übung und Echtbetrieb verwechselt.

## Schrift

Systemschrift (`--sc-schrift`: system-ui, Segoe UI, Noto Sans, Liberation Sans), Zahlen und Codes in `--sc-schrift-mono`. PDFs nutzen die
eingebettete Liberation Sans.

| Stufe | Verwaltung | PWA |
| --- | --- | --- |
| Titel (`--sc-text-titel`) | 28 px | 28 px |
| H1 | 22 px | 22 px |
| H2 | 16 px | 17 px |
| Text | 14 px | 16 px |
| Klein | 12 px | 13–14 px |

Zeilenhöhe 1,45; Überschriften leicht enger gesetzt (−0,01 em). Keine Versalien außer für Gruppenüberschriften der Navigation.

## Raster, Ecken, Schatten

| Token | Wert | Verwendung |
| --- | --- | --- |
| `--sc-abstand-1` … `-6` | 4, 8, 12, 16, 24, 32 px | alle Abstände im 4-px-Raster |
| `--sc-ecke-klein` | 6 px | Knöpfe, Eingabefelder, Navigation |
| `--sc-ecke` | 10 px | Karten der Verwaltung, Hinweise |
| `--sc-ecke-gross` | 14 px | große Knöpfe und Karten der PWA, App-Symbol |
| `--sc-schatten` | sehr leicht | Karten der PWA; die Verwaltung arbeitet mit Linien statt Schatten |
| `--sc-fokus` | 2 px Tanne, 2 px Abstand | Tastaturfokus überall sichtbar (`:focus-visible`) |

## Bausteine

| Baustein | Gestaltung |
| --- | --- |
| Hauptknopf | Tanne, weiße Schrift; einer je Bereich |
| Nebenknopf | weiß bzw. Salbei mit Tanne-Schrift |
| Gefährliche Aktion | Kritisch-Rot (z. B. Fernlöschen), immer mit Bestätigung bzw. Freigabe |
| Gesperrter Knopf | abgeblendet, Begründung als Tooltip/Text (Baustein `BegruendeterButton`) |
| Pille | kleine Zustandsmarke: neutral, `gut`, `warn`, `krit`, `ki` – immer mit Wort |
| Karte | weiße Fläche, Linie, Ecke 10 px (Verwaltung) bzw. 14 px mit Schatten (PWA) |
| Band | volle Breite oben: Übung (Violett), Trockenlauf, Wartung |
| Monitor | dunkle Fläche (`--sc-nacht`), große Schrift, Entfall rot, Vertretung gelb |
| Aufzählungswerte | nie interne Namen („Schulgeraet“, „InBearbeitung“); Anzeigetext über `Anzeigetext()` bzw. `Anzeige.Liste<T>()` für Auswahllisten – mehrwortige Werte tragen `[Description]`, ein Architekturtest prüft das |

## Modulsymbole

Jedes der 34 Module hat ein eigenes Symbol und einen Kurznamen (Klaus, 22.11.2026). Die Kurznamen stehen in Navigation, Kacheln und
Präsentationen; der lange Modulname bleibt in der Spezifikation. Gestaltung: 24 × 24, Linie 1,75, runde Enden, keine Füllung, Farbe
`currentColor` (Tanne auf hell, Minze auf Tanne). Quelle und Erzeugung: `python werkzeuge/modulsymbole.py` schreibt das Sprite
`wwwroot/design/modulsymbole.svg` (`<use href="…#m04">`), Einzeldateien `wwwroot/design/modulsymbole/mNN.svg`, die Tafel
`wwwroot/design/modulsymbole-tafel.svg` und die Daten für den klickbaren Mock.

![Modulsymbole](../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole-tafel.svg)

| Nr. | Symbol | Kurzname | Modul |
| --- | --- | --- | --- |
| 01 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m01.svg" width="24" alt=""> | Konten & Rechte | Identität, Konten und Rechte |
| 02 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m02.svg" width="24" alt=""> | Schülerakte | Stammdaten und Schullaufbahn |
| 03 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m03.svg" width="24" alt=""> | Stundenplan | Schuljahr und Unterrichtsorganisation |
| 04 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m04.svg" width="24" alt=""> | Vertretung | Vertretungsplanung |
| 05 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m05.svg" width="24" alt=""> | Klassenbuch | Digitales Klassenbuch und Anwesenheit |
| 06 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m06.svg" width="24" alt=""> | Zeugnisse | Leistung, Prüfungen und Zeugnisse |
| 07 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m07.svg" width="24" alt=""> | Förderung | Förderung und pädagogische Begleitung |
| 08 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m08.svg" width="24" alt=""> | Eltern & Nachrichten | Kommunikation und Portale |
| 09 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m09.svg" width="24" alt=""> | Termine & Fahrten | Termine, Veranstaltungen und Fahrten |
| 10 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m10.svg" width="24" alt=""> | Räume & Ausleihe | Räume, Ressourcen und Ausleihe |
| 11 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m11.svg" width="24" alt=""> | Haustechnik | Gebäude und Technik |
| 12 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m12.svg" width="24" alt=""> | Notfall & Gesundheit | Sicherheit, Gesundheit und Notfall |
| 13 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m13.svg" width="24" alt=""> | Personal & Aufsichten | Personal, Arbeitszeit und Aufsichten |
| 14 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m14.svg" width="24" alt=""> | Lernraum | Lernen, Dateien, Zusammenarbeit und Unterrichts-Apps |
| 15 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m15.svg" width="24" alt=""> | Geräte | Geräte und Netz (Android, iOS, Windows) |
| 16 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m16.svg" width="24" alt=""> | Schulkasse | Schulfinanzen |
| 17 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m17.svg" width="24" alt=""> | Kennzahlen | Statistik, Berichte und Dashboards |
| 18 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m18.svg" width="24" alt=""> | Trägerportal | Schulträger |
| 19 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m19.svg" width="24" alt=""> | Schulaufsicht | Schulaufsicht |
| 20 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m20.svg" width="24" alt=""> | Aufgaben | Aufgaben, Abläufe und Automatisierung |
| 21 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m21.svg" width="24" alt=""> | Akte & Archiv | Dokumente, Akte und Archiv |
| 22 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m22.svg" width="24" alt=""> | KI-Assistenz | KI-Assistenz (Querschnitt) |
| 23 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m23.svg" width="24" alt=""> | Gemeinschaft | Gemeinschaft, Gremien und Förderverein |
| 24 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m24.svg" width="24" alt=""> | Wohlbefinden | Wohlbefinden, Prävention und Beteiligung |
| 25 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m25.svg" width="24" alt=""> | Campus & Mensa | Campus, Zutritt und Versorgung |
| 26 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m26.svg" width="24" alt=""> | Portfolio | Lernwege, Portfolio und Talente |
| 27 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m27.svg" width="24" alt=""> | Schulsport | Sport und Schulsport |
| 28 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m28.svg" width="24" alt=""> | Personalentwicklung | Personalentwicklung, Arbeitsschutz und Ausbildung |
| 29 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m29.svg" width="24" alt=""> | Schulprogramm | Qualitätsentwicklung und Schulprogramm |
| 30 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m30.svg" width="24" alt=""> | Öffentlichkeit | Öffentlichkeit und Außendarstellung |
| 31 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m31.svg" width="24" alt=""> | Telefon | Telefonie und Sprachagent |
| 32 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m32.svg" width="24" alt=""> | Hilfe & Einarbeitung | Bedienhilfen und integriertes Lernprogramm |
| 33 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m33.svg" width="24" alt=""> | Mitwirkung & Wahlen | Mitwirkung, Gremien und Wahlen |
| 34 | <img src="../../src/SchulPerfekt.Web/wwwroot/design/modulsymbole/m34.svg" width="24" alt=""> | Schulanmeldung | Schulanmeldung und Aufnahmeverfahren |

## Geräte-App (Android)

App-Symbol als Vektor aus der Bildmarke (`android/geraete-app/app/src/main/res/drawable/logo_marke.xml`), Kopf des Sperrbildschirms in
Kritisch-Rot, Prüfungsmodus in Tanne – dieselben Werte wie oben.
