#!/usr/bin/env python3
"""Bildschirmfotos (PNG aus werkzeuge/app-bilder.mjs) für die Folien aufbereiten: Verwaltung ohne Seitenleiste und Kopfzeile, leere Fläche unten
abschneiden, JPEG 2400 Pixel breit; Handyansichten und Monitore (Bildschirm 1920 × 1080) bleiben unbeschnitten.

Aufruf:  py -3 docs/praesentation/schulwoche/bilder.py <ordner mit png> [name …]
"""
import sys
from pathlib import Path

from PIL import Image, ImageStat

ZIEL = Path(__file__).resolve().parent / 'bilder'
# Seiten ohne Seitenleiste der Verwaltung (Werkzeuge im Vollbild) bleiben unbeschnitten
VOLLBILD = {'d-zeichenflaeche'}


def aufbereiten(quelle: Path):
    im = Image.open(quelle).convert('RGB')
    verwaltung = im.width > im.height and im.width >= 3000 and quelle.stem not in VOLLBILD  # 1600 CSS-Pixel bei doppelter Dichte
    if verwaltung:
        s = im.width / 1600
        im = im.crop((int(240 * s), int(72 * s), im.width, im.height))
        g = im.convert('L')
        w, h = g.size
        unten = h
        while unten > w // 2 and ImageStat.Stat(g.crop((0, unten - 8, w, unten))).stddev[0] <= 3:
            unten -= 8
        im = im.crop((0, 0, w, min(h, unten + int(24 * s))))
    if im.width > im.height:
        im = im.resize((2400, int(im.height * 2400 / im.width)), Image.LANCZOS)
    im.save(ZIEL / (quelle.stem + '.jpg'), quality=86, optimize=True)


if __name__ == '__main__':
    ordner = Path(sys.argv[1])
    namen = set(sys.argv[2:])
    for f in sorted(ordner.glob('*.png')):
        if not namen or f.stem in namen:
            aufbereiten(f)
            print('ok', f.stem)
