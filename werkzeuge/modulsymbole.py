#!/usr/bin/env python3
"""Erzeugt die Modulsymbole von SchulPerfekt (34 Module, je ein Symbol und ein Kurzname).

Quelle ist die Tabelle MODULE unten. Ausgaben (immer mit LF):
  src/SchulPerfekt.Web/wwwroot/design/modulsymbole.svg          Sprite (<symbol id="m01"> …), Farbe currentColor
  src/SchulPerfekt.Web/wwwroot/design/modulsymbole/mNN.svg      Einzeldateien in Tanne (für Doku, Folien)
  src/SchulPerfekt.Web/wwwroot/design/modulsymbole-tafel.svg    Übersichtstafel mit Namen
  docs/spezifikation/prototyp/modulsymbole.js                  für den klickbaren Mock (läuft auch per file://)

Aufruf aus dem Repo-Wurzelverzeichnis:  python werkzeuge/modulsymbole.py
Gestaltung: 24×24, Linie 1,75, runde Enden, keine Füllung (Designschema, Abschnitt Modulsymbole).
"""
from pathlib import Path
import json

TANNE = '#1f5f45'
STRICH = 'fill="none" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"'

# Nr, Kurzname, Modul (lang), SVG-Inhalt
MODULE = [
    ('01', 'Konten & Rechte', 'Identität, Konten und Rechte',
     '<circle cx="8" cy="15" r="4"/><path d="M11 12l9-9M17 6l3 3M14.5 8.5l2 2"/>'),
    ('02', 'Schülerakte', 'Stammdaten und Schullaufbahn',
     '<rect x="3" y="5" width="18" height="14" rx="2"/><circle cx="9" cy="10.5" r="2.2"/><path d="M5.5 16.5c.8-1.8 2.1-2.6 3.5-2.6s2.7.8 3.5 2.6M14.5 10h4M14.5 13.5h4"/>'),
    ('03', 'Stundenplan', 'Schuljahr und Unterrichtsorganisation',
     '<rect x="3" y="4" width="18" height="17" rx="2"/><path d="M3 9h18M8 2v4M16 2v4M9 9v12M15 9v12M3 15h18"/>'),
    ('04', 'Vertretung', 'Vertretungsplanung',
     '<path d="M4 8h13M14 5l3 3-3 3M20 16H7M10 13l-3 3 3 3"/>'),
    ('05', 'Klassenbuch', 'Digitales Klassenbuch und Anwesenheit',
     '<path d="M5 17V6a2 2 0 0 1 2-2h12v13H8a3 3 0 0 0-3 3 3 3 0 0 0 3 3h11v-3"/><path d="M9.5 9.5l1.8 1.8 3.7-3.7"/>'),
    ('06', 'Zeugnisse', 'Leistung, Prüfungen und Zeugnisse',
     '<rect x="4" y="3" width="16" height="12" rx="2"/><path d="M8 7h8M8 10h4"/><circle cx="15.5" cy="16" r="3"/><path d="M14 18.6 13.5 22l2-1 2 1-.5-3.4"/>'),
    ('07', 'Förderung', 'Förderung und pädagogische Begleitung',
     '<path d="M12 21v-9M12 12C12 8 9 6 5 6c0 4 3 6 7 6zM12 14.5c0-3.5 2.5-5.5 7-5.5 0 3.5-2.5 5.5-7 5.5zM7.5 21h9"/>'),
    ('08', 'Eltern & Nachrichten', 'Kommunikation und Portale',
     '<rect x="3" y="5" width="18" height="14" rx="2"/><path d="M3.5 7l8.5 6 8.5-6"/>'),
    ('09', 'Termine & Fahrten', 'Termine, Veranstaltungen und Fahrten',
     '<rect x="3" y="5" width="18" height="16" rx="2"/><path d="M3 10h18M8 3v4M16 3v4M10 19v-6l5 1.6-5 1.6"/>'),
    ('10', 'Räume & Ausleihe', 'Räume, Ressourcen und Ausleihe',
     '<path d="M3 21h18M6 21V4a1 1 0 0 1 1-1h8l3 2v16"/><circle cx="13.5" cy="12" r="1"/>'),
    ('11', 'Haustechnik', 'Gebäude und Technik',
     '<path d="M3 11l9-7 9 7M5 9.5V20h14V9.5"/><path d="M12.8 10.5l-2.3 4h3l-2.3 4"/>'),
    ('12', 'Notfall & Gesundheit', 'Sicherheit, Gesundheit und Notfall',
     '<path d="M12 3l8 3v6c0 4.5-3.4 8-8 9-4.6-1-8-4.5-8-9V6z"/><path d="M12 9v6M9 12h6"/>'),
    ('13', 'Personal & Aufsichten', 'Personal, Arbeitszeit und Aufsichten',
     '<circle cx="9" cy="8" r="3"/><path d="M3 20c.6-3.4 3-5.5 6-5.5s5.4 2.1 6 5.5"/><circle cx="17" cy="9" r="2.5"/><path d="M16.5 14.5c2.5.2 4 2 4.5 5"/>'),
    ('14', 'Lernraum', 'Lernen, Dateien, Zusammenarbeit und Unterrichts-Apps',
     '<path d="M12 6.5C10 5 7 4.5 3 5v14c4-.5 7 0 9 1.5 2-1.5 5-2 9-1.5V5c-4-.5-7 0-9 1.5zM12 6.5v14"/>'),
    ('15', 'Geräte', 'Geräte und Netz (Android, iOS, Windows)',
     '<rect x="2.5" y="4" width="12" height="16" rx="2"/><rect x="16" y="8" width="6" height="12" rx="1.5"/><path d="M7.5 17h2M18.5 17h1"/>'),
    ('16', 'Schulkasse', 'Schulfinanzen',
     '<circle cx="12" cy="12" r="9"/><path d="M15.5 8.6a4.5 4.5 0 1 0 0 6.8M7 10.8h6M7 13.2h6"/>'),
    ('17', 'Kennzahlen', 'Statistik, Berichte und Dashboards',
     '<path d="M4 20h16M7 20v-6M12 20V8M17 20v-9"/>'),
    ('18', 'Trägerportal', 'Schulträger',
     '<path d="M3 21h18M12 3l8 5H4zM5 8.5v9.5M9.7 8.5v9.5M14.3 8.5v9.5M19 8.5v9.5M4 18h16"/>'),
    ('19', 'Schulaufsicht', 'Schulaufsicht',
     '<path d="M13 18H6a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h7a2 2 0 0 1 2 2v4M7 7h5M7 10h3"/><circle cx="15" cy="15" r="3.5"/><path d="M17.5 17.5 21 21"/>'),
    ('20', 'Aufgaben', 'Aufgaben, Abläufe und Automatisierung',
     '<path d="M4 6l1.5 1.5L8 5M4 12l1.5 1.5L8 11M4 18l1.5 1.5L8 17M11 6.5h9M11 12.5h9M11 18.5h9"/>'),
    ('21', 'Akte & Archiv', 'Dokumente, Akte und Archiv',
     '<rect x="3" y="4" width="18" height="5" rx="1"/><path d="M5 9v10a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1V9M10 13h4"/>'),
    ('22', 'KI-Assistenz', 'KI-Assistenz (Querschnitt)',
     '<path d="M11 3l1.8 5.2L18 10l-5.2 1.8L11 17l-1.8-5.2L4 10l5.2-1.8zM18.5 15.5l.7 1.8 1.8.7-1.8.7-.7 1.8-.7-1.8-1.8-.7 1.8-.7z"/>'),
    ('23', 'Gemeinschaft', 'Gemeinschaft, Gremien und Förderverein',
     '<path d="M12 20s-7.5-4.4-7.5-10A4 4 0 0 1 12 7.6 4 4 0 0 1 19.5 10c0 5.6-7.5 10-7.5 10z"/>'),
    ('24', 'Wohlbefinden', 'Wohlbefinden, Prävention und Beteiligung',
     '<circle cx="12" cy="12" r="9"/><path d="M8.5 14.5c1 1.3 2.2 2 3.5 2s2.5-.7 3.5-2M9 9.5v.5M15 9.5v.5"/>'),
    ('25', 'Campus & Mensa', 'Campus, Zutritt und Versorgung',
     '<path d="M7 3v18M5 3v5a2 2 0 0 0 4 0V3M17 21V3c-2.2 1.5-3.5 4-3.5 8H17"/>'),
    ('26', 'Portfolio', 'Lernwege, Portfolio und Talente',
     '<path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/><path d="M12 10l1.1 2.2 2.4.3-1.8 1.6.5 2.4-2.2-1.2-2.2 1.2.5-2.4-1.8-1.6 2.4-.3z"/>'),
    ('27', 'Schulsport', 'Sport und Schulsport',
     '<circle cx="12" cy="12" r="9"/><path d="M12 3v18M3 12h18M5.6 5.6c3.4 3 3.4 9.8 0 12.8M18.4 5.6c-3.4 3-3.4 9.8 0 12.8"/>'),
    ('28', 'Personalentwicklung', 'Personalentwicklung, Arbeitsschutz und Ausbildung',
     '<path d="M2 9l10-5 10 5-10 5zM6 11v5c2 1.7 4 2.5 6 2.5s4-.8 6-2.5v-5M22 9v5"/>'),
    ('29', 'Schulprogramm', 'Qualitätsentwicklung und Schulprogramm',
     '<circle cx="12" cy="12" r="9"/><circle cx="12" cy="12" r="5"/><path d="M12 12l7-7M16 5h3v3"/>'),
    ('30', 'Öffentlichkeit', 'Öffentlichkeit und Außendarstellung',
     '<path d="M3 10v4a1 1 0 0 0 1 1h3l8 4V5L7 9H4a1 1 0 0 0-1 1zM7 15l1.5 5H11l-1.3-4.4M18.5 9a4 4 0 0 1 0 6"/>'),
    ('31', 'Telefon', 'Telefonie und Sprachagent',
     '<path d="M5 4h3.5l1.5 4-2 1.5a11 11 0 0 0 6.5 6.5l1.5-2 4 1.5V19a1.5 1.5 0 0 1-1.6 1.5C10.5 20 4 13.5 3.5 5.6A1.5 1.5 0 0 1 5 4zM15 3.5a6 6 0 0 1 5.5 5.5M15 7a3 3 0 0 1 2 2"/>'),
    ('32', 'Hilfe & Einarbeitung', 'Bedienhilfen und integriertes Lernprogramm',
     '<circle cx="12" cy="12" r="9"/><circle cx="12" cy="12" r="3.5"/><path d="M5.6 5.6l3.9 3.9M14.5 14.5l3.9 3.9M18.4 5.6l-3.9 3.9M9.5 14.5l-3.9 3.9"/>'),
    ('33', 'Mitwirkung & Wahlen', 'Mitwirkung, Gremien und Wahlen',
     '<path d="M4 12h16v8H4zM8 12V4h8v8M10.3 8l1.3 1.3 2.4-2.6"/>'),
    ('34', 'Schulanmeldung', 'Schulanmeldung und Aufnahmeverfahren',
     '<path d="M4.5 8h15L12 21.5zM6 8c.6-2.6 3-4.5 6-4.5s5.4 1.9 6 4.5M7.6 12h8.8M9.4 15.5h5.2"/>'),
]


def schreiben(pfad: Path, text: str) -> None:
    pfad.parent.mkdir(parents=True, exist_ok=True)
    with open(pfad, 'w', encoding='utf-8', newline='\n') as f:
        f.write(text)


def main() -> None:
    wurzel = Path(__file__).resolve().parent.parent
    design = wurzel / 'src/SchulPerfekt.Web/wwwroot/design'

    symbole = ''.join(
        f'  <symbol id="m{nr}" viewBox="0 0 24 24"><title>{kurz}</title><g {STRICH} stroke="currentColor">{svg}</g></symbol>\n'
        for nr, kurz, _, svg in MODULE)
    schreiben(design / 'modulsymbole.svg',
              '<svg xmlns="http://www.w3.org/2000/svg" style="display:none">\n'
              '  <!-- erzeugt von werkzeuge/modulsymbole.py, nicht von Hand ändern -->\n' + symbole + '</svg>\n')

    for nr, kurz, _, svg in MODULE:
        schreiben(design / 'modulsymbole' / f'm{nr}.svg',
                  f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" width="48" height="48"><title>{kurz}</title>'
                  f'<g {STRICH} stroke="{TANNE}">{svg}</g></svg>\n')

    # Übersichtstafel 6 Spalten
    spalten, zb, zh = 6, 220, 150
    zeilen = (len(MODULE) + spalten - 1) // spalten
    teile = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {spalten * zb} {zeilen * zh + 34}" font-family="system-ui, Segoe UI, sans-serif">',
             f'<rect width="100%" height="100%" fill="#f5f7f4"/>']
    for i, (nr, kurz, _, svg) in enumerate(MODULE):
        x, y = (i % spalten) * zb, (i // spalten) * zh + 24
        teile.append(f'<g transform="translate({x + zb / 2 - 28},{y + 16})"><rect x="-10" y="-10" width="76" height="76" rx="18" fill="#ddefe6"/>'
                     f'<g transform="scale(2.333)" {STRICH} stroke="{TANNE}">{svg}</g></g>')
        teile.append(f'<text x="{x + zb / 2}" y="{y + 112}" text-anchor="middle" font-size="15" font-weight="600" fill="#17241e">{kurz.replace("&", "&amp;")}</text>')
        teile.append(f'<text x="{x + zb / 2}" y="{y + 130}" text-anchor="middle" font-size="12" fill="#56665d">Modul {nr}</text>')
    teile.append('</svg>\n')
    schreiben(design / 'modulsymbole-tafel.svg', '\n'.join(teile))

    daten = {f'm{nr}': {'nr': nr, 'name': kurz, 'modul': lang, 'svg': svg} for nr, kurz, lang, svg in MODULE}
    schreiben(wurzel / 'docs/spezifikation/prototyp/modulsymbole.js',
              '/* erzeugt von werkzeuge/modulsymbole.py, nicht von Hand ändern */\n'
              f'window.MODULSYMBOLE = {json.dumps(daten, ensure_ascii=False, indent=1)};\n')
    print(f'{len(MODULE)} Modulsymbole geschrieben')


if __name__ == '__main__':
    main()
