#!/usr/bin/env python3
"""Baut die SchulPerfekt-Präsentationen als PowerPoint-Datei (.pptx) aus docs/praesentation/<name>/folien.json.

Aufruf aus dem Repo-Wurzelverzeichnis:  python werkzeuge/praesentation.py [name …]
Ohne Namen werden alle Ordner unter docs/praesentation/ mit einer folien.json gebaut.
Ergebnis: docs/praesentation/<name>/<name>.pptx (16:9, bearbeitbar, Sprechernotizen aus „notiz“).
Farben aus dem Designschema (docs/spezifikation/designschema.md), Schrift Calibri (liegt jedem Office bei).
Braucht python-pptx und Pillow.
"""
import json
import sys
from pathlib import Path

from PIL import Image, ImageFont
from pptx import Presentation
from pptx.dml.color import RGBColor
from pptx.enum.shapes import MSO_SHAPE
from pptx.enum.text import MSO_ANCHOR, PP_ALIGN
from pptx.util import Emu, Pt

WURZEL = Path(__file__).resolve().parent.parent
PX = 914400 / 144  # 1920 × 1080 px auf 13,333 × 7,5 Zoll
SCHRIFT = 'Calibri'


def farbe(h): return RGBColor.from_string(h)


TANNE, TANNE_TIEF, MINZE, SONNE = '1F5F45', '163F30', 'DDEFE6', 'F2B33D'
TINTE, NEBEL, GRAU, LINIE = '17241E', 'F5F7F4', '3E4F46', 'C3D3CA'
HINTERGRUND = {'hell': NEBEL, 'minze': MINZE, 'dunkel': TANNE, 'tief': TANNE_TIEF}


class Stil:
    def __init__(self, hg):
        self.dunkel = hg in ('dunkel', 'tief')
        self.grund = HINTERGRUND.get(hg, NEBEL)
        self.titel = NEBEL if self.dunkel else TANNE
        self.text = 'D7E8DE' if self.dunkel else GRAU
        self.stark = NEBEL if self.dunkel else TINTE
        self.marke = SONNE if self.dunkel else TANNE
        self.fuss = 'B7D3C4' if self.dunkel else '5F7268'
        self.karte = '2A6B52' if hg == 'dunkel' else ('24513F' if hg == 'tief' else ('FFFFFF' if hg != 'minze' else NEBEL))
        self.feld = '2A6B52' if self.dunkel else ('FFFFFF' if hg == 'minze' else MINZE)


def e(px): return Emu(int(px * PX))


def rechteck(folie, x, y, b, h, fuell, rund=True, linie=None, name=None):
    form = folie.shapes.add_shape(MSO_SHAPE.ROUNDED_RECTANGLE if rund else MSO_SHAPE.RECTANGLE, e(x), e(y), e(b), e(h))
    form.fill.solid()
    form.fill.fore_color.rgb = farbe(fuell)
    if linie:
        form.line.color.rgb = farbe(linie)
        form.line.width = Pt(0.75)
    else:
        form.line.fill.background()
    if rund:
        form.adjustments[0] = min(0.5, 20 / max(1, min(b, h)))
    form.shadow.inherit = False
    if name:
        form.name = name
    return form


def text(folie, x, y, b, h, inhalt, groesse, farbe_, fett=False, oben=True, abstand=1.15, name=None, mitte=False, sperrung=None):
    """inhalt: str oder Liste von Läufen {text, fett, gelb}; Absätze mit '\n'."""
    feld = folie.shapes.add_textbox(e(x), e(y), e(b), e(h))
    if name:
        feld.name = name
    tf = feld.text_frame
    tf.word_wrap = True
    tf.margin_left = tf.margin_right = tf.margin_top = tf.margin_bottom = 0
    tf.vertical_anchor = MSO_ANCHOR.TOP if oben else MSO_ANCHOR.MIDDLE
    laeufe = [{'text': inhalt}] if isinstance(inhalt, str) else inhalt
    p = tf.paragraphs[0]
    p.line_spacing = abstand
    if mitte:
        p.alignment = PP_ALIGN.CENTER
    for lauf in laeufe:
        r = p.add_run()
        r.text = lauf['text']
        r.font.name = SCHRIFT
        r.font.size = Pt(groesse)
        r.font.bold = fett or lauf.get('fett', False)
        r.font.color.rgb = farbe(SONNE if lauf.get('gelb') else (lauf.get('farbe') or farbe_))
        if sperrung:
            r.font._element.set('spc', str(sperrung))
    return feld


_MASS = {}
_SCHRIFTDATEIEN = ['C:/Windows/Fonts/calibrib.ttf', '/usr/share/fonts/truetype/crosextra/Carlito-Bold.ttf',
                   '/Library/Fonts/Calibri Bold.ttf']


def _mass(pt):
    """Schrift zum Ausmessen (Calibri bzw. das maßgleiche Carlito, fett = sichere Seite); None, wenn keine da ist."""
    if pt not in _MASS:
        _MASS[pt] = None
        for datei in _SCHRIFTDATEIEN:
            if Path(datei).exists():
                _MASS[pt] = ImageFont.truetype(datei, int(pt * 2))
                break
    return _MASS[pt]


def zeilen(t, breite_px, pt):
    """Zeilenzahl beim Umbruch auf breite_px; misst mit Calibri/Carlito, sonst Schätzung (Zeichenbreite 0,5 × Größe)."""
    schrift = _mass(pt)
    breite = (lambda w: schrift.getlength(w)) if schrift else (lambda w: len(w) * pt)
    n, zeile = 1, ''
    for wort in t.split():
        probe = (zeile + ' ' + wort).strip()
        if zeile and breite(probe) > breite_px:
            n, zeile = n + 1, wort
        else:
            zeile = probe
    return n


def hoehe(t, breite_px, pt, abstand=1.15): return zeilen(t, breite_px, pt) * pt * 2 * abstand * 1.08


def kopf(folie, f, s, x=128, b=1664, h2pt=36):
    y = 128
    if f.get('eyebrow'):
        hh = hoehe(f['eyebrow'].upper(), b * 0.6, 12)
        text(folie, x, y, b, hh, f['eyebrow'].upper(), 12, s.marke, fett=True, sperrung=300, name='Dachzeile')
        y += hh + 24
    if f.get('h2'):
        hh = hoehe(f['h2'], b, h2pt, 1.0)
        text(folie, x, y, b, hh, f['h2'], h2pt, s.titel, fett=True, abstand=1.0, name='Titel')
        y += hh + 8
    return y


def fuss(folie, f, s, nr):
    if f.get('fuss'):
        text(folie, 128, 1000, 1300, 30, f['fuss'], 11, s.fuss, name='Fußzeile')
    text(folie, 1392, 1000, 400, 30, f.get('fuss_rechts') or str(nr), 11, s.fuss, name='Seitenzahl').text_frame.paragraphs[0].alignment = PP_ALIGN.RIGHT


def bild(folie, pfad, x, y, b, max_h, rahmen):
    with Image.open(pfad) as im:
        w, h = im.size
    hb = b * h / w
    if hb > max_h:
        hb, b = max_h, max_h * w / h
    if rahmen:
        rechteck(folie, x - 1, y - 1, b + 2, hb + 2, LINIE, rund=False, name='Bildrahmen')
    folie.shapes.add_picture(str(pfad), e(x), e(y), e(b), e(hb))


def laeufe_text(laeufe): return ''.join(l['text'] for l in laeufe)


def ablauf(folie, f, s, ordner):
    links = 520 if not f.get('bildrahmen') else 600
    y = kopf(folie, f, s, b=links, h2pt=28)
    y += 24
    schritte, g = f.get('schritte', []), f.get('gewinn')
    # Schrift so wählen, dass Schritte und Nutzen-Kasten über der Fußzeile enden (bis 12 bzw. 15 pt)
    for gs, gg in ((14, 18), (13, 17), (12, 16), (12, 15)):
        unten = y + sum(max(48, hoehe(laeufe_text(sch), links - 60, gs) + 22) for sch in schritte)
        if g:
            unten += 16 + hoehe(g['satz'], links - 56, gg, 1.1) + 72
        if unten <= 965:
            break
    for i, schritt in enumerate(schritte):
        kreis = folie.shapes.add_shape(MSO_SHAPE.OVAL, e(128), e(y), e(40), e(40))
        kreis.fill.solid()
        kreis.fill.fore_color.rgb = farbe(SONNE if s.dunkel else TANNE)
        kreis.line.fill.background()
        kreis.shadow.inherit = False
        tf = kreis.text_frame
        tf.margin_left = tf.margin_right = tf.margin_top = tf.margin_bottom = 0
        r = tf.paragraphs[0].add_run()
        r.text = str(i + 1)
        r.font.name, r.font.size, r.font.bold = SCHRIFT, Pt(11), True
        r.font.color.rgb = farbe(TINTE if s.dunkel else NEBEL)
        tf.paragraphs[0].alignment = PP_ALIGN.CENTER
        tf.vertical_anchor = MSO_ANCHOR.MIDDLE
        laeufe = [dict(l, farbe=s.stark if l.get('fett') else None) for l in schritt]
        hh = hoehe(laeufe_text(schritt), links - 60, gs)
        text(folie, 188, y + 4, links - 60, hh, laeufe, gs, s.text, name=f'Schritt {i + 1}')
        y += max(48, hh + 22)
    if g:
        hh = hoehe(g['satz'], links - 56, gg, 1.1)
        gy = max(y + 16, 930 - hh - 60)
        rechteck(folie, 128, gy, links, hh + 72, s.feld, name='Für die Kinder')
        text(folie, 156, gy + 16, links - 56, 24, g['marke'].upper(), 10, s.marke, fett=True, sperrung=200)
        text(folie, 156, gy + 42, links - 56, hh, g['satz'], gg, s.stark, fett=True, abstand=1.1)
    if f.get('bild'):
        x = 128 + links + 64
        bild(folie, ordner / f['bild'], x, 128, 1792 - x, 792, f.get('bildrahmen'))


def karten(folie, f, s):
    y = kopf(folie, f, s) + 48
    k = f['karten']
    gap = 32
    b = (1664 - gap * (len(k) - 1)) / len(k)
    ch = 0
    for kk in k:
        h = 40 + (76 if kk.get('zahl') else 0) + (30 if kk.get('marke') else 0) + hoehe(kk.get('titel') or '', b - 64, 20, 1.05) + 14 + hoehe(kk.get('text') or '', b - 64, 14) + 40
        ch = max(ch, h)
    for i, kk in enumerate(k):
        x = 128 + i * (b + gap)
        rechteck(folie, x, y, b, ch, s.karte, linie=None if s.dunkel else 'E3EAE5', name=f'Karte {i + 1}')
        yy = y + 36
        if kk.get('zahl'):
            text(folie, x + 32, yy, b - 64, 56, kk['zahl'], 30, s.marke, fett=True)
            yy += 76
        if kk.get('marke'):
            text(folie, x + 32, yy, b - 64, 24, kk['marke'], 11, s.marke, fett=True)
            yy += 30
        if kk.get('titel'):
            hh = hoehe(kk['titel'], b - 64, 20, 1.05)
            text(folie, x + 32, yy, b - 64, hh, kk['titel'], 20, s.stark, fett=True, abstand=1.05)
            yy += hh + 14
        if kk.get('text'):
            text(folie, x + 32, yy, b - 64, hoehe(kk['text'], b - 64, 14), kk['text'], 14, s.text)
    if f.get('lead'):
        text(folie, 128, y + ch + 40, 1500, 80, f['lead'], 16, s.text)


def pillen(folie, liste, x, y, s):
    for p in liste:
        b = len(p) * 12 * 0.95 + 44
        if x + b > 1792:
            x, y = 128, y + 64
        form = rechteck(folie, x, y, b, 48, SONNE if p == liste[-1] else s.feld, name='Pille')
        form.adjustments[0] = 0.5
        tf = form.text_frame
        tf.margin_left = tf.margin_right = tf.margin_top = tf.margin_bottom = 0
        r = tf.paragraphs[0].add_run()
        r.text, r.font.name, r.font.size, r.font.bold = p, SCHRIFT, Pt(12), True
        r.font.color.rgb = farbe(TINTE if p == liste[-1] else (NEBEL if s.dunkel else TANNE))
        tf.paragraphs[0].alignment = PP_ALIGN.CENTER
        x += b + 16


def modulnamen():
    """Kurznamen der 34 Module aus werkzeuge/modulsymbole.py (eine Quelle)."""
    import ast
    quelle = (WURZEL / 'werkzeuge/modulsymbole.py').read_text(encoding='utf-8')
    knoten = next(n for n in ast.parse(quelle).body if isinstance(n, ast.Assign) and getattr(n.targets[0], 'id', '') == 'MODULE')
    return {e.elts[0].value: e.elts[1].value for e in knoten.value.elts}


def modulzeile(folie, nummern, x, y, s, ordner, breite):
    """Modulsymbole (PNG aus bilder/symbole) mit Kurznamen, umbrechend."""
    namen = modulnamen()
    xx = x
    for nr in nummern:
        name = namen.get(nr, nr)
        mass = _mass(13)
        b = 52 + (mass.getlength(name) if mass else len(name) * 15) + 24
        if xx + b > x + breite:
            xx, y = x, y + 56
        symbol = ordner / 'bilder/symbole' / f'm{nr}.png'
        rechteck(folie, xx, y, b, 48, s.feld, name=f'Modul {nr}').adjustments[0] = 0.5
        if symbol.exists():
            folie.shapes.add_picture(str(symbol), e(xx + 10), e(y + 6), e(36), e(36))
        text(folie, xx + 52, y + 12, b - 60, 26, name, 13, s.marke, fett=True)
        xx += b + 12
    return y + 56


def szene(folie, f, s, ordner):
    """Eine Szene der Geschichte: links Zeit, Titel, Text, Module, Nutzen; rechts ein echtes Bildschirmfoto (Verwaltung oder Handy)."""
    links = 500
    y = kopf(folie, f, s, b=links, h2pt=26)
    y += 12
    if f.get('text'):
        hh = hoehe(f['text'], links, 14)
        text(folie, 128, y, links, hh, f['text'], 14, s.text, name='Text')
        y += hh + 28
    if f.get('module'):
        y = modulzeile(folie, f['module'], 128, y, s, ordner, links) + 12
    g = f.get('gewinn')
    if g:
        hh = hoehe(g['satz'], links - 56, 16, 1.1)
        gy = max(y + 8, 930 - hh - 60)
        rechteck(folie, 128, gy, links, hh + 72, s.feld, name='Nutzen')
        text(folie, 156, gy + 16, links - 56, 24, g['marke'].upper(), 10, s.marke, fett=True, sperrung=200)
        text(folie, 156, gy + 42, links - 56, hh, g['satz'], 16, s.stark, fett=True, abstand=1.1)
    bilder = [f['bild']] + ([f['bild2']] if f.get('bild2') else [])
    x0 = 128 + links + 64
    breite = 1792 - x0
    with Image.open(ordner / bilder[0]) as im:
        hoch = im.height > im.width
    if hoch:
        # Handyansicht: bis zu zwei Geräte nebeneinander, mittig
        hb = 820
        bb = [hb * Image.open(ordner / b).width / Image.open(ordner / b).height for b in bilder]
        gesamt = sum(bb) + 64 * (len(bb) - 1)
        x = x0 + (breite - gesamt) / 2
        for b, w in zip(bilder, bb):
            rechteck(folie, x - 14, 114, w + 28, hb + 28, TINTE, name='Gerät')
            folie.shapes.add_picture(str(ordner / b), e(x), e(128), e(w), e(hb))
            x += w + 64
    else:
        bild(folie, ordner / bilder[0], x0, 128, breite, 820, True)


def kapitel(folie, f, s):
    y = 200
    text(folie, 128, y, 1600, 30, f['eyebrow'].upper(), 14, s.marke, fett=True, sperrung=300)
    y += 50
    hh = hoehe(f['kapitel'], 1600, 64, 0.95)
    text(folie, 128, y, 1600, hh, f['kapitel'], 64, s.titel, fett=True, abstand=0.95, name='Titel')
    y += hh + 30
    if f.get('lead'):
        hh = hoehe(f['lead'], 1500, 20)
        text(folie, 128, y, 1500, hh, f['lead'], 20, s.text)
        y += hh + 48
    szenen = f.get('szenen', [])
    # zwei Spalten; reicht der Platz über der Fußzeile nicht, drei Spalten und kleinere Schrift
    spalten, zeile, gr, breite = 2, 40, 16, 820
    if y + ((len(szenen) + 1) // 2) * zeile > 965:
        spalten, zeile, gr, breite = 3, 36, 15, 552
    reihen = (len(szenen) + spalten - 1) // spalten
    for i, z in enumerate(szenen):
        sp = 128 + (i // reihen) * breite
        text(folie, sp, y + (i % reihen) * zeile, breite - 20, zeile - 4, '›  ' + z, gr, s.stark)


def bereiche(zahlen):
    """[4, 5, 6, 9] → „4–6, 9“."""
    teile, z = [], sorted(set(zahlen))
    i = 0
    while i < len(z):
        j = i
        while j + 1 < len(z) and z[j + 1] == z[j] + 1:
            j += 1
        teile.append(str(z[i]) if j == i else f'{z[i]}–{z[j]}')
        i = j + 1
    return ', '.join(teile)


def uebersicht(folie, f, s, ordner):
    """Welche Folie zeigt welches Modul (zwei Spalten, 17 Zeilen)."""
    y0 = kopf(folie, f, s) + 24
    namen = modulnamen()
    for i, nr in enumerate(sorted(namen)):
        x = 128 + (i // 17) * 832
        y = y0 + (i % 17) * 39
        symbol = ordner / 'bilder/symbole' / f'm{nr}.png'
        if symbol.exists():
            folie.shapes.add_picture(str(symbol), e(x), e(y), e(34), e(34))
        text(folie, x + 48, y + 5, 330, 30, f'{nr}  {namen[nr]}', 13, s.stark, fett=True)
        folien = f['zuordnung'].get(nr)
        text(folie, x + 360, y + 5, 470, 30, ('Folie ' + bereiche(folien)) if folien else 'Ausblick (noch ohne Bildschirm)', 11,
             s.text if folien else s.fuss)


# ---------------------------------------------------------------------------------------------------------------------------
# Bausteine („bloecke“): designneutrale Elemente aus einer inhalt.json (z. B. sicherheit-datenschutz-betrieb), untereinander gestapelt.
# Symbole als PNG in <ordner>/bilder/symbole/<name>.png (Tanne) und <name>-hell.png (Sonne).
# ---------------------------------------------------------------------------------------------------------------------------
UNTEN = 960  # unterste Kante für Inhalt (Fußzeile ab 1000)


def symbol(folie, ordner, name, x, y, groesse, hell=False):
    pfad = ordner / 'bilder/symbole' / f'{name}{"-hell" if hell else ""}.png'
    if pfad.exists():
        folie.shapes.add_picture(str(pfad), e(x), e(y), e(groesse), e(groesse))


def symbolfeld(folie, ordner, name, x, y, groesse, s, fuell=None):
    """Symbol in einem runden Feld (wie die Kreise der Abläufe)."""
    kreis = folie.shapes.add_shape(MSO_SHAPE.OVAL, e(x), e(y), e(groesse), e(groesse))
    kreis.fill.solid()
    kreis.fill.fore_color.rgb = farbe(fuell or s.feld)
    kreis.line.fill.background()
    kreis.shadow.inherit = False
    rand = groesse * 0.2
    symbol(folie, ordner, name, x + rand, y + rand, groesse - 2 * rand, hell=s.dunkel or fuell == TANNE)


def pfeil(folie, x1, y1, x2, y2, f, breite=2.25):
    from pptx.enum.shapes import MSO_CONNECTOR
    from pptx.oxml.ns import qn
    from lxml import etree
    linie = folie.shapes.add_connector(MSO_CONNECTOR.STRAIGHT, e(x1), e(y1), e(x2), e(y2))
    linie.line.color.rgb = farbe(f)
    linie.line.width = Pt(breite)
    ende = etree.SubElement(linie.line._get_or_add_ln(), qn('a:tailEnd'))
    ende.set('type', 'triangle')
    ende.set('w', 'med')
    ende.set('len', 'med')
    return linie


def absaetze(folie, x, y, b, h, punkte, groesse, farbe_, zeichen='•', abstand_nach=6):
    feld = folie.shapes.add_textbox(e(x), e(y), e(b), e(h))
    tf = feld.text_frame
    tf.word_wrap = True
    tf.margin_left = tf.margin_right = tf.margin_top = tf.margin_bottom = 0
    for i, punkt in enumerate(punkte):
        p = tf.paragraphs[0] if i == 0 else tf.add_paragraph()
        p.line_spacing = 1.15
        p.space_after = Pt(abstand_nach)
        r = p.add_run()
        r.text = f'{zeichen}  {punkt}' if zeichen else punkt
        r.font.name, r.font.size = SCHRIFT, Pt(groesse)
        r.font.color.rgb = farbe(farbe_)
    return feld


def absaetze_hoehe(punkte, b, groesse, zeichen='•', abstand_nach=6):
    return sum(hoehe_n(f'{zeichen}  {p}', b, groesse) + abstand_nach * 2 for p in punkte)


def marke_zeile(folie, x, y, t, s):
    text(folie, x, y, 1600, 24, t.upper(), 11, s.marke, fett=True, sperrung=300, name='Marke')
    return y + 38


def linienfarbe(s): return '5E8C76' if s.dunkel else 'A9C2B5'


def spaltenzahl(n): return n if n <= 4 else (3 if n in (5, 6, 9) else 4)


_MASS_N = {}


def hoehe_n(t, breite_px, pt, abstand=1.15):
    """Wie hoehe(), aber für normale (nicht fette) Schrift gemessen – knapper, damit Karten nicht unnötig hoch werden."""
    if pt not in _MASS_N:
        _MASS_N[pt] = None
        for datei in ['C:/Windows/Fonts/calibri.ttf', '/usr/share/fonts/truetype/crosextra/Carlito-Regular.ttf', '/Library/Fonts/Calibri.ttf']:
            if Path(datei).exists():
                _MASS_N[pt] = ImageFont.truetype(datei, int(pt * 2))
                break
    schrift = _MASS_N[pt]
    if not schrift:
        return hoehe(t, breite_px, pt, abstand)
    n, zeile = 1, ''
    for wort in t.split():
        probe = (zeile + ' ' + wort).strip()
        if zeile and schrift.getlength(probe) > breite_px * 0.97:
            n, zeile = n + 1, wort
        else:
            zeile = probe
    return n * pt * 2 * abstand * 1.08


def b_karten(folie, blk, s, ordner, y):
    """Karten mit Symbol; bis drei Spalten Titel neben dem Symbol, ab vier Spalten darunter."""
    k = blk['karten']
    sp = blk.get('spalten') or spaltenzahl(len(k))
    gap, pad = 28, 24
    b = (1664 - gap * (sp - 1)) / sp
    breit = sp <= 3
    sym = 64 if breit else 60
    tg, gr = (20, 16 if len(k) <= sp else 15) if breit else (19, 15)
    tb = b - 2 * pad - sym - 18 if breit else b - 2 * pad

    def kopfh(kk):
        th = hoehe(kk['titel'], tb, tg, 1.05)
        return max(sym, th) if breit else sym + 14 + th

    def h(kk): return pad + kopfh(kk) + 14 + (hoehe_n(kk['text'], b - 2 * pad, gr) if kk.get('text') else 0) + pad

    reihen = [k[i:i + sp] for i in range(0, len(k), sp)]
    for r, reihe in enumerate(reihen):
        ch = max(h(kk) for kk in reihe)
        for i, kk in enumerate(reihe):
            x = 128 + i * (b + gap)
            rechteck(folie, x, y, b, ch, s.karte, linie=None if s.dunkel else 'E3EAE5', name=kk['titel'])
            symbolfeld(folie, ordner, kk['symbol'], x + pad, y + pad, sym, s)
            th = hoehe(kk['titel'], tb, tg, 1.05)
            if breit:
                text(folie, x + pad + sym + 18, y + pad + max(0, (sym - th) / 2), tb, th, kk['titel'], tg, s.stark, fett=True, abstand=1.05)
            else:
                text(folie, x + pad, y + pad + sym + 14, tb, th, kk['titel'], tg, s.stark, fett=True, abstand=1.05)
            if kk.get('text'):
                text(folie, x + pad, y + pad + kopfh(kk) + 14, b - 2 * pad, hoehe_n(kk['text'], b - 2 * pad, gr), kk['text'], gr, s.text)
        y += ch + (gap if r < len(reihen) - 1 else 0)
    return y


def b_spalten(folie, blk, s, ordner, y):
    k = blk['spalten']
    gap, pad, sym = 28, 32, 68
    b = (1664 - gap * (len(k) - 1)) / len(k)
    tb = b - 2 * pad - sym - 18
    ch = max(pad + max(sym, hoehe(kk['titel'], tb, 21, 1.05)) + 22 + absaetze_hoehe(kk['punkte'], b - 2 * pad, 16) + pad for kk in k)
    for i, kk in enumerate(k):
        x = 128 + i * (b + gap)
        rechteck(folie, x, y, b, ch, s.karte, linie=None if s.dunkel else 'E3EAE5', name=kk['titel'])
        symbolfeld(folie, ordner, kk['symbol'], x + pad, y + pad, sym, s)
        th = hoehe(kk['titel'], tb, 21, 1.05)
        text(folie, x + pad + sym + 18, y + pad + max(0, (sym - th) / 2), tb, th, kk['titel'], 21, s.stark, fett=True, abstand=1.05)
        yy = y + pad + max(sym, th) + 22
        absaetze(folie, x + pad, yy, b - 2 * pad, absaetze_hoehe(kk['punkte'], b - 2 * pad, 16), kk['punkte'], 16, s.text)
    return y + ch


def b_schritte(folie, blk, s, ordner, y):
    if blk.get('marke'):
        y = marke_zeile(folie, 128, y, blk['marke'], s)
    k = blk['schritte']
    n = len(k)
    w = 1664 / n
    d = 112 if n <= 4 else 76
    tg = 20 if n <= 4 else 16
    for i, kk in enumerate(k):
        cx = 128 + w * i + w / 2
        symbolfeld(folie, ordner, kk['symbol'], cx - d / 2, y, d, s, fuell=None if s.dunkel else TANNE)
        if i < n - 1:
            pfeil(folie, cx + d / 2 + 20, y + d / 2, cx + w - d / 2 - 20, y + d / 2, linienfarbe(s))
    hmax = 0
    for i, kk in enumerate(k):
        x = 128 + w * i + 16
        th = hoehe(kk['titel'], w - 32, tg, 1.05)
        text(folie, x, y + d + 22, w - 32, th, kk['titel'], tg, s.stark, fett=True, abstand=1.05, mitte=True)
        hh = th
        if kk.get('text'):
            ht = hoehe_n(kk['text'], w - 48, 16)
            text(folie, x + 8, y + d + 22 + th + 8, w - 48, ht, kk['text'], 16, s.text, mitte=True)
            hh += 8 + ht
        hmax = max(hmax, hh)
    return y + d + 22 + hmax


def b_begriffe(folie, blk, s, ordner, y):
    mass = _mass(15)
    x0 = 128
    if blk.get('marke'):
        m11 = _mass(11)
        mb = (m11.getlength(blk['marke'].upper()) if m11 else len(blk['marke']) * 12) + 7 * len(blk['marke']) + 28
        text(folie, 128, y + 14, mb, 24, blk['marke'].upper(), 11, s.marke, fett=True, sperrung=300, name='Marke')
        x0 = 128 + mb
    x = x0
    for t in blk['begriffe']:
        b = (mass.getlength(t) if mass else len(t) * 16) + 52
        if x + b > 1792:
            x, y = x0, y + 62
        pille(folie, x, y, b, t, s)
        x += b + 14
    return y + 50


def pille(folie, x, y, b, t, s, fuell=None):
    form = rechteck(folie, x, y, b, 50, fuell or s.feld, name=t)
    form.adjustments[0] = 0.5
    tf = form.text_frame
    tf.margin_left = tf.margin_right = tf.margin_top = tf.margin_bottom = 0
    tf.vertical_anchor = MSO_ANCHOR.MIDDLE
    r = tf.paragraphs[0].add_run()
    r.text, r.font.name, r.font.size, r.font.bold = t, SCHRIFT, Pt(15), True
    r.font.color.rgb = farbe(NEBEL if s.dunkel else TANNE)
    tf.paragraphs[0].alignment = PP_ALIGN.CENTER


def b_grundsatz(folie, blk, s, ordner, y):
    links = 128 + 32 + (68 if blk.get('symbol') else 0)
    tb = 1792 - 32 - links
    th = hoehe(blk['text'], tb, 21, 1.1)
    mh = 26 if blk.get('marke') else 0
    h = max(24 + mh + th + 24, 100 if blk.get('symbol') else 0)
    rechteck(folie, 128, y, 1664, h, s.feld, name='Grundsatz')
    if blk.get('symbol'):
        symbol(folie, ordner, blk['symbol'], 128 + 32, y + (h - 48) / 2, 48, hell=s.dunkel)
    yy = y + (h - mh - th) / 2
    if blk.get('marke'):
        text(folie, links, yy, tb, 22, blk['marke'].upper(), 11, s.marke, fett=True, sperrung=200)
        yy += mh
    text(folie, links, yy, tb, th, blk['text'], 21, s.stark, fett=True, abstand=1.1)
    return y + h


def knoten(folie, ordner, kk, x, y, b, h, s, sym=76):
    """Karte mit Symbol oben mittig, Titel und Text darunter (Diagramme)."""
    rechteck(folie, x, y, b, h, s.karte, linie=None if s.dunkel else 'E3EAE5', name=kk['titel'])
    symbolfeld(folie, ordner, kk['symbol'], x + (b - sym) / 2, y + 28, sym, s)
    th = hoehe(kk['titel'], b - 32, 21, 1.05)
    text(folie, x + 16, y + 28 + sym + 18, b - 32, th, kk['titel'], 21, s.stark, fett=True, abstand=1.05, mitte=True)
    if kk.get('text'):
        text(folie, x + 16, y + 28 + sym + 18 + th + 6, b - 32, hoehe_n(kk['text'], b - 32, 16), kk['text'], 16, s.text, mitte=True)


def b_standort(folie, blk, s, ordner, y):
    """Wo die Daten liegen: Nutzer → [Rechenzentrum: Proxy → Anwendung → Datenbank, Mandanten] | was es nicht gibt."""
    fx, fb = 300, 1068            # Rahmen Rechenzentrum
    nx, nb = 1396, 396            # Spalte „gibt es nicht“
    kb, kh, kgap = 304, 270, 48   # Stationen
    m = blk['mandanten']
    mass = _mass(15)
    breiten = [(mass.getlength(t) if mass else len(t) * 16) + 48 for t in m['schulen']]
    gesamtb = 3 * kb + 2 * kgap
    tw = gesamtb - 92 - 28 - sum(breiten) - 12 * (len(breiten) - 1) - 24
    th1, th2 = hoehe(m['titel'], tw, 17), hoehe_n(m['text'], tw, 16)
    mh = max(100, th1 + th2 + 2 + 40)
    rh = 92 + kh + 30 + mh + 26
    rechteck(folie, fx, y, fb, rh, MINZE if not s.dunkel else '24513F', name='Rechenzentrum')
    symbol(folie, ordner, blk['ort']['symbol'], fx + 32, y + 26, 44, hell=s.dunkel)
    text(folie, fx + 92, y + 34, fb - 124, 30, blk['ort']['titel'], 18, s.stark, fett=True)
    ky = y + 92
    kx0 = fx + (fb - 3 * kb - 2 * kgap) / 2
    pf = TANNE if not s.dunkel else SONNE
    for i, kk in enumerate(blk['stationen']):
        kx = kx0 + i * (kb + kgap)
        knoten(folie, ordner, kk, kx, ky, kb, kh, s)
        if i:
            pfeil(folie, kx - kgap + 8, ky + kh / 2, kx - 8, ky + kh / 2, pf)
    # Nutzer links außen
    nu = blk['nutzer']
    cy = ky + kh / 2
    symbolfeld(folie, ordner, nu['symbol'], 128 + (140 - 80) / 2, cy - 40, 80, s, fuell=None if s.dunkel else TANNE)
    text(folie, 120, cy + 52, 156, 60, nu['titel'], 15, s.stark, fett=True, mitte=True)
    pfeil(folie, 128 + 140 - 22, cy, kx0 - 8, cy, pf)
    # Mandanten: Erklärung links, Schulen rechts
    my = ky + kh + 30
    rechteck(folie, kx0, my, gesamtb, mh, 'FFFFFF' if not s.dunkel else '2A6B52', linie=None if s.dunkel else 'E3EAE5', name='Mandanten')
    symbol(folie, ordner, m['symbol'], kx0 + 28, my + (mh - 44) / 2, 44, hell=s.dunkel)
    xr = kx0 + gesamtb - 28 - sum(breiten) - 12 * (len(breiten) - 1)
    tx = kx0 + 92
    ty = my + (mh - th1 - th2 - 2) / 2
    text(folie, tx, ty, tw, th1, m['titel'], 17, s.stark, fett=True)
    text(folie, tx, ty + th1 + 2, tw, th2, m['text'], 16, s.text)
    for t, b in zip(m['schulen'], breiten):
        pille(folie, xr, my + (mh - 50) / 2, b, t, s)
        xr += b + 12
    # Gibt es nicht
    ni = blk['nicht']
    rechteck(folie, nx, y, nb, rh, s.karte, linie=None if s.dunkel else 'E3EAE5', name='Gibt es nicht')
    marke_zeile(folie, nx + 32, y + 34, ni['marke'], s)
    zy = y + 84
    zh = (rh - 84 - 20) / len(ni['punkte'])
    for p in ni['punkte']:
        symbolfeld(folie, ordner, p['symbol'], nx + 28, zy + (zh - 60) / 2, 60, s)
        symbol(folie, ordner, 'nein', nx + 28 + 38, zy + (zh - 60) / 2 + 38, 26)
        th = hoehe(p['titel'], nb - 140, 18)
        text(folie, nx + 108, zy + (zh - th) / 2, nb - 136, th, p['titel'], 18, s.stark, fett=True)
        zy += zh
    return y + rh


def b_anbindung(folie, blk, s, ordner, y):
    """Nabe: die Anwendung in der Mitte links, Anschlüsse rechts."""
    arme = blk['arme']
    rh, gap = 128, 24
    gesamt = len(arme) * rh + (len(arme) - 1) * gap
    mb, mh = 420, 320
    my = y + (gesamt - mh) / 2
    mi = blk['mitte']
    rechteck(folie, 128, my, mb, mh, TANNE if not s.dunkel else '2A6B52', name=mi['titel'])
    symbol(folie, ordner, mi['symbol'], 128 + (mb - 96) / 2, my + 44, 96, hell=True)
    text(folie, 128, my + 160, mb, 66, mi['titel'], 32, NEBEL, fett=True, mitte=True, abstand=1.0)
    text(folie, 128, my + 238, mb, 36, mi.get('text', ''), 17, 'D7E8DE', mitte=True)
    ax, ab = 760, 1032
    for i, a in enumerate(arme):
        ay = y + i * (rh + gap)
        pfeil(folie, 128 + mb + 16, my + mh / 2, ax - 12, ay + rh / 2, linienfarbe(s))
        rechteck(folie, ax, ay, ab, rh, s.karte, linie=None if s.dunkel else 'E3EAE5', name=a['titel'])
        symbolfeld(folie, ordner, a['symbol'], ax + 28, ay + (rh - 72) / 2, 72, s)
        text(folie, ax + 124, ay + 26, ab - 150, 34, a['titel'], 20, s.stark, fett=True)
        text(folie, ax + 124, ay + 68, ab - 150, 36, a['text'], 17, s.text)
    return y + gesamt


def b_protokollkette(folie, blk, s, ordner, y):
    """Hash-verkettetes Protokoll: Erklärungszeile, darunter die verketteten Einträge."""
    symbol(folie, ordner, blk['symbol'], 128, y + 2, 36, hell=s.dunkel)
    text(folie, 180, y + 4, 1600, 36, [{'text': blk['titel'] + '  ', 'fett': True, 'farbe': s.stark}, {'text': blk['text']}], 20, s.text)
    y += 66
    gl = blk['glieder']
    kgap = 60
    kb = (1664 - kgap * (len(gl) - 1)) / len(gl)
    kh = 18 + 24 + max(hoehe(g, kb - 48, 17) for g in gl) + 16
    for i, g in enumerate(gl):
        x = 128 + i * (kb + kgap)
        rechteck(folie, x, y, kb, kh, s.karte, linie=None if s.dunkel else 'E3EAE5', name=f'Eintrag {i + 1}')
        text(folie, x + 24, y + 16, kb - 48, 22, f'EINTRAG {i + 1}' + (f'  ·  HASH VON {i}' if i else ''), 10, s.marke, fett=True, sperrung=150)
        text(folie, x + 24, y + 42, kb - 48, hoehe(g, kb - 48, 17), g, 17, s.stark, fett=True)
        if i:
            symbol(folie, ordner, 'kette', x - kgap + 10, y + kh / 2 - 20, 40, hell=s.dunkel)
    return y + kh


BAUSTEINE = {'karten': b_karten, 'spalten': b_spalten, 'schritte': b_schritte, 'begriffe': b_begriffe, 'grundsatz': b_grundsatz,
             'standort': b_standort, 'anbindung': b_anbindung, 'protokollkette': b_protokollkette}


def stapeln(folie, f, s, ordner, y):
    for i, blk in enumerate(f['bloecke']):
        y = BAUSTEINE[blk['art']](folie, blk, s, ordner, y + (36 if i else 0))
    return y


def bloecke(folie, f, s, ordner, nr):
    """Bausteine untereinander; ein Probelauf auf einer Wegwerffolie misst die Höhe, freier Platz rückt den Inhalt etwas nach unten."""
    y = kopf(folie, f, s) + 40
    probe = Presentation()
    ende = stapeln(probe.slides.add_slide(probe.slide_layouts[6]), f, s, ordner, y)
    if ende > UNTEN:
        print(f'  Warnung: Folie {nr} ({f.get("id")}) reicht bis {ende:.0f} px (Grenze {UNTEN})')
    stapeln(folie, f, s, ordner, y + max(0, (UNTEN - ende) * 0.3))


def folie_bauen(praes, f, nr, ordner):
    folie = praes.slides.add_slide(praes.slide_layouts[6])
    s = Stil(f.get('hintergrund', 'hell'))
    hg = folie.background.fill
    hg.solid()
    hg.fore_color.rgb = farbe(s.grund)
    if f.get('bloecke'):
        bloecke(folie, f, s, ordner, nr)
    elif f.get('zeitleiste'):
        y = kopf(folie, f, s) + 80
        n = len(f['zeitleiste'])
        b = (1664 - 24 * (n - 1)) / n
        for i, z in enumerate(f['zeitleiste']):
            x = 128 + i * (b + 24)
            rechteck(folie, x, y, b, 6, SONNE, rund=False, name=f'Schritt {i + 1}')
            text(folie, x, y + 28, b, 50, z['zeit'], 28, SONNE, fett=True)
            text(folie, x, y + 90, b, 40, z['titel'], 18, s.stark, fett=True)
            text(folie, x, y + 130, b, 120, z['text'], 14, s.text)
    elif f.get('kapitel'):
        kapitel(folie, f, s)
    elif f.get('zuordnung'):
        uebersicht(folie, f, s, ordner)
    elif f.get('bild') and not f.get('schritte'):
        szene(folie, f, s, ordner)
    elif f.get('schritte') and f.get('bild'):
        ablauf(folie, f, s, ordner)
    elif f.get('h1'):
        if f.get('logo'):
            folie.shapes.add_picture(str(ordner / f['logo']), e(128), e(128), height=e(128))
        text(folie, 128, 560, 1600, 30, f['eyebrow'].upper(), 12, s.marke, fett=True, sperrung=300)
        text(folie, 128, 610, 1600, 240, f['h1'], 54, s.titel, fett=True, abstand=0.95, name='Titel')
        if f.get('lead'):
            text(folie, 128, 860, 1500, 80, f['lead'], 18, s.text)
    elif f.get('aussage'):
        oben = 128
        if f.get('logo'):
            folie.shapes.add_picture(str(ordner / f['logo']), e(128), e(128), height=e(96))
            oben = 470
        else:
            oben = 300
        text(folie, 128, oben, 1600, 30, f['eyebrow'].upper(), 12, s.marke, fett=True, sperrung=300)
        gross = 40 if not f.get('karten') else 34
        inhalt = [dict(l, text=' '.join(l['text'].split()) + (' ' if l['text'].endswith(' ') or not l.get('gelb') else '')) for l in f['aussage']]
        hh = hoehe(laeufe_text(inhalt), 1600, gross, 1.05)
        text(folie, 128, oben + 48, 1600, hh, inhalt, gross, s.titel, fett=True, abstand=1.05, name='Aussage')
        y = oben + 48 + hh + 48
        if f.get('pillen'):
            pillen(folie, f['pillen'], 128, y, s)
        if f.get('karten'):
            b = (1664 - 64) / 3
            for i, kk in enumerate(f['karten']):
                x = 128 + i * (b + 32)
                rechteck(folie, x, y, b, 130, s.karte, name=f'Karte {i + 1}')
                text(folie, x + 32, y + 28, b - 64, 24, kk.get('marke') or '', 12, s.marke, fett=True)
                text(folie, x + 32, y + 62, b - 64, 50, kk.get('text') or '', 14, s.text)
    elif f.get('karten'):
        karten(folie, f, s)
    fuss(folie, f, s, nr)
    if f.get('notiz'):
        folie.notes_slide.notes_text_frame.text = f['notiz']


def bauen(name):
    ordner = WURZEL / 'docs/praesentation' / name
    daten = json.loads((ordner / 'folien.json').read_text(encoding='utf-8'))
    praes = Presentation()
    praes.slide_width, praes.slide_height = e(1920), e(1080)
    praes.core_properties.title = daten['titel']
    praes.core_properties.author = 'SchulPerfekt'
    for nr, f in enumerate(daten['folien'], 1):
        folie_bauen(praes, f, nr, ordner)
    ziel = ordner / f'{name}.pptx'
    praes.save(ziel)
    print(f'{ziel.relative_to(WURZEL)}: {len(daten["folien"])} Folien')


if __name__ == '__main__':
    namen = sys.argv[1:] or sorted(p.parent.name for p in (WURZEL / 'docs/praesentation').glob('*/folien.json'))
    for n in namen:
        bauen(n)
