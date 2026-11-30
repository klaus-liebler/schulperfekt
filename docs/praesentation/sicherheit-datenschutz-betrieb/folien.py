#!/usr/bin/env python3
"""Erzeugt folien.json (SchulPerfekt-Design) aus der designneutralen Quelle inhalt.json.

Aufruf aus dem Repo-Wurzelverzeichnis:
  python docs/praesentation/sicherheit-datenschutz-betrieb/symbole.py     (Symbole, nur nach Änderungen)
  python docs/praesentation/sicherheit-datenschutz-betrieb/folien.py
  python werkzeuge/praesentation.py sicherheit-datenschutz-betrieb
Dieselbe inhalt.json baut werkzeuge/praesentation_vhsperfekt.py im Design von VhsPerfekt.
"""
import json
from pathlib import Path

ORDNER = Path(__file__).resolve().parent


def main() -> None:
    inhalt = json.loads((ORDNER / 'inhalt.json').read_text(encoding='utf-8'))
    folien = []
    for f in inhalt['folien']:
        if f['typ'] == 'titel':
            folien.append({'id': f['id'], 'hintergrund': 'tief', 'eyebrow': f['dachzeile'], 'h1': f['titel'], 'lead': f.get('unterzeile'),
                           'logo': 'bilder/logo-hell.png', 'fuss': f.get('fuss') or inhalt['fuss'], 'fuss_rechts': f.get('fuss_rechts'),
                           'notiz': f.get('notiz')})
        else:
            folien.append({'id': f['id'], 'hintergrund': 'tief' if f.get('betonung') == 'dunkel' else 'hell', 'eyebrow': f['dachzeile'],
                           'h2': f['titel'], 'bloecke': f['elemente'], 'fuss': inhalt['fuss'], 'notiz': f.get('notiz')})
    daten = {'titel': inhalt['titel'], 'quelle': 'erzeugt aus inhalt.json von folien.py, nicht von Hand ändern', 'folien': folien}
    with open(ORDNER / 'folien.json', 'w', encoding='utf-8', newline='\n') as datei:
        json.dump(daten, datei, ensure_ascii=False, indent=1)
        datei.write('\n')
    print(f'folien.json: {len(folien)} Folien')


if __name__ == '__main__':
    main()
