# Klickbarer Mock (Endausbau)

Zeigt, wie SchulPerfekt im Endausbau aussieht: alle 34 Module mit Symbol und Kurzname, die Eltern- und die Lehrkräfte-App,
das Lagebild im Notfall, das Trägerportal und die Sicht der Schulaufsicht. Grundlage für Präsentationen und Gespräche,
**kein** Programmcode der Anwendung. Alle Namen, Zahlen und Orte sind erfunden (Grundschule am Lindenhof, Lindenbrück, NRW).

- Öffnen: `index.html` im Browser (läuft auch direkt von der Platte). Navigation links, Knöpfe mit Folgezustand sind klickbar,
  z. B. Vertretung → „Alle freigeben“, Elternbrief → „Senden“, Geräte → „Bildschirme der Stunde“, Anmeldung → „Losverfahren“.
- Gestaltung kommt aus `src/SchulPerfekt.Web/wwwroot/design/schulperfekt.css` (Designschema), Layout aus `mock.css`.
- Modulsymbole: `modulsymbole.js` wird von `werkzeuge/modulsymbole.py` erzeugt, nicht von Hand ändern.
- Bildschirmfotos für Folien: `node werkzeuge/mock-bilder.cjs [ordner] [seite …]` (1600 × 1000, doppelte Pixeldichte),
  Standardordner `docs/spezifikation/prototyp/bilder/`.

| Datei | Inhalt |
| --- | --- |
| `mock.js` | Rahmen, Navigation, Hash-Routing (`#/m04`, `#/m04/frei`), Bausteine |
| `seiten-alltag.js` | Mein Schultag, Aufgaben, Elternbriefe, Termine/Fahrten, Telefon, Notfall, Lagebild, Wohlbefinden, Mensa, Mitwirkung, Gemeinschaft, Öffentlichkeit |
| `seiten-unterricht.js` | Stundenplan, Vertretung, Klassenbuch, Zeugnisse, Förderung, Lernraum, Portfolio, Sport, Schülerakte, Personal, Personalentwicklung, Rechte |
| `seiten-organisation.js` | Räume, Haustechnik, Geräte (Android, iPadOS, Windows, Bildschirmübertragung), Schulkasse, Akte, Schulanmeldung, Kennzahlen, Schulprogramm, KI, Hilfe |
| `seiten-sichten.js` | Eltern-App, Lehrkräfte-App, Trägerportal, Schulaufsicht |
