#!/usr/bin/env python3
"""Symbole für den Foliensatz „Sicherheit, Datenschutz und Betrieb“ (neutrale Namen, Strichstil wie die Modulsymbole).

Aufruf aus dem Repo-Wurzelverzeichnis:  python docs/praesentation/sicherheit-datenschutz-betrieb/symbole.py
Schreibt bilder/symbole/<name>.png (Tanne, für helle Folien) und <name>-hell.png (Sonne, für dunkle Flächen), je 192 × 192.
Andere Renderer (z. B. werkzeuge/praesentation_vhsperfekt.py) holen sich die SVG über svg(name, farbe).
Braucht resvg-py (pip install resvg-py).
Gestaltung: 24×24, Linie 1,75, runde Enden, keine Füllung (Designschema, Abschnitt Modulsymbole).
"""
from pathlib import Path

STRICH = 'fill="none" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"'
SCHILD = 'M12 3l8 3v6c0 4.5-3.4 8-8 9-4.6-1-8-4.5-8-9V6z'
SCHLUESSEL = '<circle cx="8" cy="15" r="4"/><path d="M11 12l9-9M17 6l3 3M14.5 8.5l2 2"/>'

SYMBOLE = {
    'personen': '<circle cx="9" cy="8" r="3"/><path d="M3 20c.6-3.4 3-5.5 6-5.5s5.4 2.1 6 5.5"/><circle cx="17" cy="9" r="2.5"/>'
                '<path d="M16.5 14.5c2.5.2 4 2 4.5 5"/>',
    'schild': f'<path d="{SCHILD}"/>',
    'schild-haken': f'<path d="{SCHILD}"/><path d="M8.5 12l2.5 2.5 4.5-5"/>',
    'schalter': '<rect x="2" y="7" width="20" height="10" rx="5"/><circle cx="16" cy="12" r="3"/>',
    'waage': '<path d="M12 4v16M8 20h8M4 7h16M4 7l-2.5 6h5zM20 7l-2.5 6h5zM1.5 13a2.5 2.5 0 0 0 5 0M17.5 13a2.5 2.5 0 0 0 5 0"/>',
    'anwendung-schild': '<rect x="3" y="4" width="18" height="16" rx="2"/><path d="M3 8h18M12 10.5l3.5 1.3v2.5c0 1.9-1.5 3.2-3.5 3.7-2-.5-3.5-1.8-3.5-3.7v-2.5z"/>',
    'kein-schluessel': SCHLUESSEL + '<path d="M3 3l18 18"/>',
    'schluessel': SCHLUESSEL,
    'code': '<path d="M8 7l-5 5 5 5M16 7l5 5-5 5M14 4l-4 16"/>',
    'schichten': '<path d="M12 3l9 4.5-9 4.5-9-4.5zM3 12l9 4.5 9-4.5M3 16.5l9 4.5 9-4.5"/>',
    'konto': '<circle cx="12" cy="8" r="4"/><path d="M4 21c.8-4 4-6.5 8-6.5s7.2 2.5 8 6.5"/>',
    'anmelden': '<path d="M14 3h5a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2h-5M3 12h12M11 8l4 4-4 4"/>',
    'chip': '<rect x="6" y="6" width="12" height="12" rx="1.5"/><path d="M9 2.5v3.5M15 2.5v3.5M9 18v3.5M15 18v3.5M2.5 9h3.5M2.5 15h3.5'
            'M18 9h3.5M18 15h3.5M9.5 12l1.8 1.8 3.2-3.3"/>',
    'datenbank': '<ellipse cx="12" cy="5.5" rx="7.5" ry="2.5"/><path d="M4.5 5.5v13c0 1.4 3.4 2.5 7.5 2.5s7.5-1.1 7.5-2.5v-13'
                 'M4.5 12c0 1.4 3.4 2.5 7.5 2.5s7.5-1.1 7.5-2.5"/>',
    'server': '<rect x="3" y="4" width="18" height="7" rx="1.5"/><rect x="3" y="13" width="18" height="7" rx="1.5"/>'
              '<path d="M7 7.5h.01M7 16.5h.01M11 7.5h6M11 16.5h6"/>',
    'weiche': '<path d="M3 12h6l4-6h8M9 12l4 6h8M18 3l3 3-3 3M18 15l3 3-3 3"/>',
    'gebaeude': '<path d="M3 21h18M12 3l8 5H4zM5 8.5v9.5M9.7 8.5v9.5M14.3 8.5v9.5M19 8.5v9.5M4 18h16"/>',
    'wolke-aus': '<path d="M7 18a4.5 4.5 0 0 1-.5-9 6 6 0 0 1 11.5 1.5 3.8 3.8 0 0 1-.5 7.5z"/><path d="M3 3l18 18"/>',
    'schloss': '<rect x="4.5" y="10.5" width="15" height="10.5" rx="2"/><path d="M8 10.5V7a4 4 0 0 1 8 0v3.5M12 14.5v3"/>',
    'fingerabdruck': '<path d="M12 11v4c0 2.5-.7 4.5-2 6M8.5 9.5A4 4 0 0 1 16 11v2.5c0 2.5-.4 4.7-1.3 6.8M5.5 8a7 7 0 0 1 13.4 3v1.5'
                     'M5 11.5V13c0 2.5-.5 4.4-1.5 5.8M19 16.5c-.2 1.3-.5 2.6-1 3.8"/>',
    'handy': '<rect x="6.5" y="2.5" width="11" height="19" rx="2.5"/><path d="M10.5 18.5h3"/>',
    'zertifikat': '<rect x="4" y="3" width="16" height="12" rx="2"/><path d="M8 7h8M8 10h4"/><circle cx="15.5" cy="16" r="3"/>'
                  '<path d="M14 18.6 13.5 22l2-1 2 1-.5-3.4"/>',
    'abmelden': '<path d="M10 3H5a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h5M21 12H9M17 8l4 4-4 4"/>',
    'auge': '<path d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/>',
    'vier-augen': '<path d="M1.5 12s1.8-3.5 5-3.5 5 3.5 5 3.5-1.8 3.5-5 3.5-5-3.5-5-3.5zM12.5 12s1.8-3.5 5-3.5 5 3.5 5 3.5-1.8 3.5-5 3.5'
                  '-5-3.5-5-3.5z"/><circle cx="6.5" cy="12" r="1.3"/><circle cx="17.5" cy="12" r="1.3"/>',
    'tafel': '<rect x="3" y="4" width="18" height="12" rx="1.5"/><path d="M8 20l2-4M16 20l-2-4M7 8h6M7 11h9"/>',
    'familie': '<circle cx="8" cy="6.5" r="2.5"/><circle cx="16" cy="6.5" r="2.5"/><circle cx="12" cy="13" r="2"/>'
               '<path d="M3.5 21v-5.5A3.5 3.5 0 0 1 7 12h2M20.5 21v-5.5A3.5 3.5 0 0 0 17 12h-2M9 21v-2.5a3 3 0 0 1 6 0V21"/>',
    'warnung': '<path d="M12 3.5L22 20H2z"/><path d="M12 10v4.5M12 17.5h.01"/>',
    'puls': '<path d="M3 12h4l2-5 4 10 2-5h6"/>',
    'gesundheit': f'<path d="{SCHILD}"/><path d="M12 9v6M9 12h6"/>',
    'geheimtext': '<rect x="3" y="5" width="18" height="14" rx="2"/><path d="M6.5 10h2M10.5 10h4M16.5 10h1M6.5 14h5M13.5 14h4"/>',
    'schluesselbaum': '<circle cx="12" cy="5" r="2.5"/><circle cx="5" cy="19" r="2.5"/><circle cx="12" cy="19" r="2.5"/>'
                      '<circle cx="19" cy="19" r="2.5"/><path d="M12 7.5v9M12 11H6.5A1.5 1.5 0 0 0 5 12.5v4M12 11h5.5a1.5 1.5 0 0 1 1.5 1.5v4"/>',
    'tresor': '<rect x="3" y="4" width="18" height="15" rx="2"/><circle cx="12" cy="11.5" r="3.5"/>'
              '<path d="M12 8v1.5M12 13.5V15M8.5 11.5H10M14 11.5h1.5M6 19v2M18 19v2"/>',
    'rotation': '<path d="M20 12a8 8 0 0 1-14.3 4.9M4 12A8 8 0 0 1 18.3 7.1M18.5 3v4.3h-4.3M5.5 21v-4.3h4.3"/>',
    'kalender': '<rect x="3" y="5" width="18" height="16" rx="2"/><path d="M3 10h18M8 3v4M16 3v4M8.5 15l2 2 4-4"/>',
    'ausser-haus': '<path d="M3 11l8-7 8 7M5 9.5V20h7M15 17h7M19 14l3 3-3 3"/>',
    'pruefsumme': '<path d="M9.5 3 7.5 21M16.5 3l-2 18M4 8.5h16M3.5 15.5h16"/>',
    'wiederherstellen': '<path d="M3.5 12a8.5 8.5 0 1 0 2.5-6M3 3v5h5M12 8v4l3 2"/>',
    'laufwerk': '<rect x="3" y="13" width="18" height="7" rx="1.5"/><path d="M5 13l2.5-8h9L19 13M7 16.5h.01M11 16.5h6"/>',
    'dokument': '<path d="M14 3H6a1.5 1.5 0 0 0-1.5 1.5v15A1.5 1.5 0 0 0 6 21h12a1.5 1.5 0 0 0 1.5-1.5V8.5zM14 3v5.5h5.5M8 13h8M8 16.5h5"/>',
    'export': '<path d="M12 3v12M7.5 10.5 12 15l4.5-4.5M4 15v4a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-4"/>',
    'loeschen': '<path d="M4 6.5h16M9.5 6.5V4h5v2.5M6 6.5l1 13.5h10l1-13.5M10 10.5v6M14 10.5v6"/>',
    'stift': '<path d="M4 20l1-4.5L15.5 5a2.1 2.1 0 0 1 3 3L8 18.5zM13.5 7l3 3"/>',
    'maske': '<path d="M3 8c3-1 6-1 9 .5C15 7 18 7 21 8c0 6-2.5 9-5 9-1.8 0-2.7-1.6-4-1.6S9.8 17 8 17c-2.5 0-5-3-5-9z"/>'
             '<path d="M7 11.5c.8-.6 1.7-.6 2.5 0M14.5 11.5c.8-.6 1.7-.6 2.5 0"/>',
    'globus': '<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3c2.5 2.5 3.8 5.5 3.8 9s-1.3 6.5-3.8 9c-2.5-2.5-3.8-5.5-3.8-9S9.5 5.5 12 3z"/>',
    'netz': '<rect x="9" y="3" width="6" height="5" rx="1"/><rect x="3" y="16" width="6" height="5" rx="1"/>'
            '<rect x="15" y="16" width="6" height="5" rx="1"/><path d="M12 8v4M6 16v-4h12v4"/>',
    'aktualisieren': '<path d="M20 12a8 8 0 1 1-2.3-5.7M20 4v4.5h-4.5M12 16V9M9 11.5 12 8.5l3 3"/>',
    'liste': '<path d="M4 6l1.5 1.5L8 5M4 12l1.5 1.5L8 11M4 18l1.5 1.5L8 17M11 6.5h9M11 12.5h9M11 18.5h9"/>',
    'protokoll': '<path d="M5 3h14v18H5zM8.5 7.5h7M8.5 11h7M8.5 14.5h7M8.5 18h4"/>',
    'diagramm': '<path d="M4 20h16M7 20v-6M12 20V8M17 20v-9"/>',
    'kette': '<path d="M10 13.5a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1M14 10.5a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1"/>',
    'lupe': '<circle cx="10.5" cy="10.5" r="6.5"/><path d="M15.5 15.5 21 21"/>',
    'konto-uhr': '<circle cx="9" cy="8" r="3.5"/><path d="M2.5 20c.6-3.4 3.2-5.5 6.5-5.5 1 0 1.9.2 2.7.5"/><circle cx="17.5" cy="16.5" r="4.5"/>'
                 '<path d="M17.5 14.3v2.2l1.5 1"/>',
    'test': '<path d="M9.5 3h5M10.5 3v6L4.8 18.6A1.6 1.6 0 0 0 6.2 21h11.6a1.6 1.6 0 0 0 1.4-2.4L13.5 9V3M7.5 14.5h9"/>',
    'ordner': '<path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/>',
    'megafon': '<path d="M3 10v4a1 1 0 0 0 1 1h3l8 4V5L7 9H4a1 1 0 0 0-1 1zM7 15l1.5 5H11l-1.3-4.4M18.5 9a4 4 0 0 1 0 6"/>',
    'tacho': '<path d="M4.5 18a9 9 0 1 1 15 0"/><path d="M12 13l4-4"/><circle cx="12" cy="13" r="1"/>',
    'container': '<rect x="3" y="9" width="18" height="11" rx="1.5"/><path d="M7.5 9v11M12 9v11M16.5 9v11M8 9V5h8v4"/>',
    'nein': '<circle cx="12" cy="12" r="9"/><path d="M9 9l6 6M15 9l-6 6"/>',
    'ja': '<circle cx="12" cy="12" r="9"/><path d="M8 12.5l2.7 2.7L16 9.5"/>',
    'fabrik': '<path d="M3 21V10l5 3V10l5 3V10l5 3V4h3v17zM7 17h2M12 17h2"/>',
    'antenne': '<path d="M12 12v9M9 21h6M8.5 8.5a5 5 0 0 0 0 7M15.5 8.5a5 5 0 0 1 0 7M5.5 5.5a9 9 0 0 0 0 13M18.5 5.5a9 9 0 0 1 0 13"/>'
               '<circle cx="12" cy="12" r="1"/>',
    'trennung': '<rect x="3" y="4" width="5" height="16" rx="1"/><rect x="9.5" y="4" width="5" height="16" rx="1"/>'
                '<rect x="16" y="4" width="5" height="16" rx="1"/>',
}


def svg(name: str, farbe: str = '#1f5f45', groesse: int = 48) -> str:
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" width="{groesse}" height="{groesse}">'
            f'<g {STRICH} stroke="{farbe}">{SYMBOLE[name]}</g></svg>')


def png(name: str, farbe: str, groesse: int = 192) -> bytes:
    import resvg_py
    return bytes(resvg_py.svg_to_bytes(svg_string=svg(name, farbe, groesse), width=groesse, height=groesse))


def main() -> None:
    ziel = Path(__file__).resolve().parent / 'bilder/symbole'
    ziel.mkdir(parents=True, exist_ok=True)
    for name in SYMBOLE:
        (ziel / f'{name}.png').write_bytes(png(name, '#1f5f45'))
        (ziel / f'{name}-hell.png').write_bytes(png(name, '#f2b33d'))
    print(f'{len(SYMBOLE)} Symbole nach {ziel}')


if __name__ == '__main__':
    main()
