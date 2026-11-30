#!/usr/bin/env python3
"""Baut aus einer designneutralen inhalt.json ein Foliendeck im Design von VhsPerfekt.

Aufruf aus dem Repo-Wurzelverzeichnis:
  python werkzeuge/praesentation_vhsperfekt.py <inhalt.json> <vorlage.pptx> <ziel.pptx>
z. B.
  python werkzeuge/praesentation_vhsperfekt.py docs/praesentation/sicherheit-datenschutz-betrieb/inhalt.json \
      ../vhsperfekt/docs/praesentation/VhsPerfekt-Praesentation.pptx %TEMP%/sicherheit-datenschutz-betrieb-vhsperfekt.pptx

Die Vorlage wird nur gelesen. Vorgehen: Titelfolie und eine Inhaltsfolie der Vorlage werden kopiert, Texte ersetzt; die Bausteine
(Karten, Drei-Karten, Spalten, Stationen, Rollen-Pillen, Grundsatz-Balken) werden als Formen aus den Vorlagefolien geklont,
neu angeordnet und befüllt; Höhen werden mit Segoe UI ausgemessen. Elemente ohne Gegenstück in der Vorlage (Diagramme
„standort“, „anbindung“, „protokollkette“) werden auf Spalten, Karten bzw. einen Grundsatz-Balken abgebildet. Symbole: symbole.py neben der inhalt.json,
weiß gerendert wie die Symbole der Vorlage. Braucht python-pptx, Pillow, resvg-py.
"""
import copy
import importlib.util
import io
import json
import re
import sys
from pathlib import Path

from lxml import etree
from PIL import ImageFont
from pptx import Presentation
from pptx.opc.constants import RELATIONSHIP_TYPE as RT
from pptx.oxml.ns import qn

PT = 12700
X0, BREITE = 43.2, 873.36           # Inhaltsbereich (wie Grundsatz-Balken der Vorlage)
OBEN, UNTEN, ABSTAND = 115.2, 482.0, 14.0

# Vorlagefolien und Musterformen werden über die Formnamen gefunden (wortmarke, kk-…, karte-…, spalte-…, station-1, rolle-…),
# damit die Vorlage umsortiert werden darf.
TEILE = ('-kreis', '-icon', '-titel', '-text', '-liste', '-nr')

_FONTS = {}


def schrift(gr, art='normal'):
    datei = {'normal': 'segoeui.ttf', 'fett': 'segoeuib.ttf', 'halbfett': 'seguisb.ttf'}[art]
    schluessel = (gr, art)
    if schluessel not in _FONTS:
        for ordner in ('C:/Windows/Fonts/', '/usr/share/fonts/truetype/msttcorefonts/', '/Library/Fonts/'):
            if Path(ordner + datei).exists():
                _FONTS[schluessel] = ImageFont.truetype(ordner + datei, int(gr * 4))
                break
        else:
            _FONTS[schluessel] = None
    return _FONTS[schluessel]


def zeilen(t, breite, gr, art='normal'):
    f = schrift(gr, art)
    laenge = (lambda s: f.getlength(s) / 4) if f else (lambda s: len(s) * gr * 0.55)
    n, zeile = 1, ''
    for wort in t.split():
        probe = (zeile + ' ' + wort).strip()
        if zeile and laenge(probe) > breite * 0.98:
            n, zeile = n + 1, wort
        else:
            zeile = probe
    return n


def hoehe(t, breite, gr, art='normal', zeilenhoehe=1.36):
    return zeilen(t, breite, gr, art) * gr * zeilenhoehe


def passend(t, breite, gr, art='fett'):
    """Schriftgröße, bei der das längste Wort in die Breite passt (lange Komposita nicht mitten im Wort trennen)."""
    laengstes = max((textbreite(w, gr, art) for w in t.split()), default=0)
    return gr if laengstes <= breite * 0.97 else max(8.0, int(gr * breite * 0.97 / laengstes * 2) / 2)


def groesse_setzen(el, gr, absatz=None):
    for i, p in enumerate(el.findall('.//' + qn('a:p'))):
        if absatz is None or i == absatz:
            for r in p.iter(qn('a:rPr'), qn('a:endParaRPr')):
                r.set('sz', str(int(gr * 100)))


def textbreite(t, gr, art='fett'):
    f = schrift(gr, art)
    return f.getlength(t) / 4 if f else len(t) * gr * 0.6


# ------------------------------------------------------------------------------------------------------------------ XML-Hilfen
def pos(el):
    off = el.find('.//' + qn('a:off'))
    ext = el.find('.//' + qn('a:ext'))
    return int(off.get('x')) / PT, int(off.get('y')) / PT, int(ext.get('cx')) / PT, int(ext.get('cy')) / PT


def setze_pos(el, x=None, y=None, b=None, h=None):
    off = el.find('.//' + qn('a:off'))
    ext = el.find('.//' + qn('a:ext'))
    if x is not None:
        off.set('x', str(int(x * PT)))
    if y is not None:
        off.set('y', str(int(y * PT)))
    if b is not None:
        ext.set('cx', str(int(b * PT)))
    if h is not None:
        ext.set('cy', str(int(h * PT)))


def name(el):
    c = el.find('.//' + qn('p:cNvPr'))
    return c.get('name') if c is not None else ''


def setze_text(el, absaetze):
    """Ersetzt den Text; Absatz i übernimmt Format von Vorlageabsatz min(i, n-1) (pPr, erstes rPr, endParaRPr)."""
    body = el.find(qn('p:txBody'))
    alte = body.findall(qn('a:p'))
    for p in alte:
        body.remove(p)
    for i, t in enumerate(absaetze):
        vor = alte[min(i, len(alte) - 1)]
        p = etree.SubElement(body, qn('a:p'))
        if vor.find(qn('a:pPr')) is not None:
            p.append(copy.deepcopy(vor.find(qn('a:pPr'))))
        r0 = vor.find(qn('a:r'))
        r = etree.SubElement(p, qn('a:r'))
        if r0 is not None and r0.find(qn('a:rPr')) is not None:
            rpr = copy.deepcopy(r0.find(qn('a:rPr')))
            rpr.attrib.pop('err', None)
            rpr.set('lang', 'de-DE')
            r.append(rpr)
        etree.SubElement(r, qn('a:t')).text = t
        if vor.find(qn('a:endParaRPr')) is not None:
            p.append(copy.deepcopy(vor.find(qn('a:endParaRPr'))))


def textgroesse(el, absatz=0):
    ps = el.findall('.//' + qn('a:p'))
    r = ps[min(absatz, len(ps) - 1)].find('.//' + qn('a:rPr'))
    return int(r.get('sz', '1800')) / 100 if r is not None else 18


# --------------------------------------------------------------------------------------------------------------- Folienkopie
def folie_kopieren(praes, quelle):
    neu = praes.slides.add_slide(quelle.slide_layout)
    baum = neu.shapes._spTree
    for el in list(baum)[2:]:
        baum.remove(el)
    zuordnung = {}
    for rid, rel in quelle.part.rels.items():
        if rel.reltype == RT.IMAGE:
            zuordnung[rid] = neu.part.relate_to(rel.target_part, RT.IMAGE)
    for el in list(quelle.shapes._spTree)[2:]:
        kopie = copy.deepcopy(el)
        for blip in kopie.iter(qn('a:blip')):
            alt = blip.get(qn('r:embed'))
            if alt in zuordnung:
                blip.set(qn('r:embed'), zuordnung[alt])
        baum.append(kopie)
    return neu


def ids_neu(folie):
    for i, c in enumerate(folie.shapes._spTree.iter(qn('p:cNvPr')), 2):
        c.set('id', str(i))


class Vorlage:
    def __init__(self, praes):
        self.praes = praes
        self.folien = list(praes.slides)
        namen = [[name(el) for el in list(f.shapes._spTree)[2:]] for f in self.folien]

        def folie(bedingung, was):
            for i, ns in enumerate(namen, 1):
                if bedingung(ns):
                    return i
            raise SystemExit(f'Vorlage: keine Folie mit {was} gefunden')

        def basis(nr, praefix):
            return [n for n in namen[nr - 1] if n.startswith(praefix) and not n.endswith(TEILE)]
        self.titel = folie(lambda ns: 'wortmarke' in ns, '„wortmarke“')
        self.acht = folie(lambda ns: 'grundsatz' in ns and any(n.startswith('kk-') for n in ns), 'kk-Karten und Grundsatz')
        self.drei = folie(lambda ns: 'rollen-titel' in ns and any(n.startswith('karte-') for n in ns), 'karte-… und rollen-titel')
        self.stationen = folie(lambda ns: 'station-1' in ns, 'station-1')
        self.spalten = folie(lambda ns: any(n.startswith('spalte-') for n in ns), 'spalte-…')
        self.kk = basis(self.acht, 'kk-')[0]
        self.karte = basis(self.drei, 'karte-')[0]
        self.rolle = basis(self.drei, 'rolle-')[0]
        spalten = basis(self.spalten, 'spalte-')
        def fuellung(n):
            f = self.form(self.spalten, n).find('.//' + qn('p:spPr') + '/' + qn('a:solidFill') + '/' + qn('a:schemeClr'))
            return f.get('val') if f is not None else ''
        self.spalte_hell = next((n for n in spalten if fuellung(n) == 'bg1'), spalten[0])
        self.spalte_dunkel = next((n for n in spalten if fuellung(n) != 'bg1'), self.spalte_hell)

    def formen(self, nr, praefix):
        """Musterformen einer Vorlagefolie, deren Name mit praefix beginnt (als XML, nicht verändert)."""
        return [el for el in list(self.folien[nr - 1].shapes._spTree)[2:] if name(el).startswith(praefix)]

    def form(self, nr, n):
        return next(el for el in list(self.folien[nr - 1].shapes._spTree)[2:] if name(el) == n)


class Bauer:
    def __init__(self, vorlage, symbole, ziel_folie):
        self.v, self.sym, self.folie = vorlage, symbole, ziel_folie
        self.baum = ziel_folie.shapes._spTree
        self._bilder = {}

    def klon(self, el):
        k = copy.deepcopy(el)
        self.baum.append(k)
        return k

    def symbol_setzen(self, el, symbolname):
        if symbolname not in self._bilder:
            png = self.sym.png(symbolname, '#FFFFFF', 256)
            _, rid = self.folie.part.get_or_add_image_part(io.BytesIO(png))
            self._bilder[symbolname] = rid
        el.find('.//' + qn('a:blip')).set(qn('r:embed'), self._bilder[symbolname])
        c = el.find('.//' + qn('p:cNvPr'))
        c.set('descr', symbolname)

    def gruppe(self, muster, karte, x, y, b, h, hoehen=None, texte=None, symbol=None):
        """Klont eine Gruppe von Musterformen (karte = Hintergrund) an x/y mit Breite b, Höhe h.
        Teile behalten ihren Abstand zur Karte; Teile, die bis an den rechten Kartenrand reichen, wachsen mit der Breite."""
        kx, ky, kb, kh = pos(karte)
        neu = {}
        for el in muster:
            k = self.klon(el)
            ex, ey, eb, eh = pos(el)
            nn = name(el)
            if el is karte:
                setze_pos(k, x, y, b, h)
            else:
                rechts = kx + kb - (ex + eb)
                neue_b = eb + (b - kb) if rechts < kb * 0.3 and eb > kb * 0.3 else eb
                setze_pos(k, x + ex - kx, y + ey - ky, neue_b, eh)
            neu[nn] = k
        return neu


# ------------------------------------------------------------------------------------------------------------------ Bausteine
def endung(neu, suffix):
    return next((el for n, el in neu.items() if n.endswith(suffix)), None)


def b_kk(bau, karten, y):
    """Karten im Stil der Acht-Karten-Folie (Symbol links, Titel daneben, Text darunter)."""
    v = bau.v
    karte = v.form(v.acht, v.kk)
    muster = [el for el in v.formen(v.acht, v.kk) if name(el) == v.kk or name(el)[len(v.kk):] in TEILE]
    kx, ky, kb, kh = pos(karte)
    tx, ty, tb, th = pos(v.form(v.acht, v.kk + '-text'))
    titel = v.form(v.acht, v.kk + '-titel')
    n = len(karten)
    sp = 4 if n in (4, 7, 8) else (3 if n > 2 else n)
    gap = 16.56
    b = (BREITE - gap * (sp - 1)) / sp
    textb = tb + (b - kb)
    gr_t, gr = textgroesse(titel), textgroesse(v.form(v.acht, v.kk + '-text'))
    titelb = pos(titel)[2] + (b - kb)
    reihen = [karten[i:i + sp] for i in range(0, n, sp)]
    for reihe in reihen:
        tg = {id(k): passend(k['titel'], titelb, gr_t) for k in reihe}
        hs = [(ty - ky) + max(0, hoehe(k['titel'], titelb, tg[id(k)], 'fett') - 37.44) + hoehe(k.get('text', ''), textb, gr) + 14 for k in reihe]
        h = max(hs + [96])
        for i, k in enumerate(reihe):
            x = X0 + i * (b + gap)
            neu = bau.gruppe(muster, karte, x, y, b, h)
            th_ = max(37.44, hoehe(k['titel'], titelb, tg[id(k)], 'fett'))
            el = endung(neu, '-titel')
            setze_pos(el, h=th_)
            setze_text(el, [k['titel']])
            groesse_setzen(el, tg[id(k)])
            el = endung(neu, '-text')
            setze_pos(el, y=y + (ty - ky) + th_ - 37.44, h=hoehe(k.get('text', ''), textb, gr) + 4)
            setze_text(el, [k.get('text', '')])
            bau.symbol_setzen(endung(neu, '-icon'), k['symbol'])
        y += h + gap
    return y - gap


def b_drei(bau, karten, y):
    """Bis drei große Karten (Symbol oben, Titel und Text) wie auf der Folie „drei Zugänge“."""
    v = bau.v
    karte = v.form(v.drei, v.karte)
    muster = [el for el in v.formen(v.drei, v.karte) if name(el) == v.karte or name(el)[len(v.karte):] in TEILE]
    kx, ky, kb, kh = pos(karte)
    text = v.form(v.drei, v.karte + '-text')
    tx, ty, tb, th = pos(text)
    gap = 21.6
    n = len(karten)
    b = (BREITE - gap * (n - 1)) / n
    textb = tb + (b - kb)
    gr1, gr2 = textgroesse(text, 0), textgroesse(text, 1)
    g1 = min(passend(k['titel'], textb, gr1) for k in karten)
    hs = [hoehe(k['titel'], textb, g1, 'fett') + 4 + hoehe(k.get('text', ''), textb, gr2) for k in karten]
    h = (ty - ky) + max(hs) + 20
    for i, k in enumerate(karten):
        neu = bau.gruppe(muster, karte, X0 + i * (b + gap), y, b, h)
        el = endung(neu, '-text')
        setze_pos(el, h=max(hs) + 4)
        setze_text(el, [k['titel'], k.get('text', '')])
        groesse_setzen(el, g1, 0)
        bau.symbol_setzen(endung(neu, '-icon'), k['symbol'])
    return y + h


def b_spalten(bau, spalten, y):
    v = bau.v
    hell, dunkel = v.spalte_hell, v.spalte_dunkel
    gap = 20.16
    n = len(spalten)
    proto = v.form(v.spalten, hell)
    kx, ky, kb, kh = pos(proto)
    liste = v.form(v.spalten, hell + '-liste')
    titel = v.form(v.spalten, hell + '-titel')
    lx, ly, lb, lh = pos(liste)
    b = (BREITE - gap * (n - 1)) / n
    listb, titelb = lb + (b - kb), pos(titel)[2] + (b - kb)
    gr, gr_t = textgroesse(liste), textgroesse(titel)

    def listenh(punkte): return sum(hoehe(p, listb - 14, gr) + 8 for p in punkte)

    gt = min(passend(s['titel'], titelb, gr_t) for s in spalten)

    def titelh(t): return max(50.4, hoehe(t, titelb, gt, 'fett'))
    h = max((ly - ky) + titelh(s['titel']) - 50.4 + listenh(s['punkte']) + 18 for s in spalten)
    for i, s in enumerate(spalten):
        wahl = dunkel if (n == 3 and i == 1) else hell
        karte = v.form(v.spalten, wahl)
        neu = bau.gruppe([el for el in v.formen(v.spalten, wahl) if name(el) == wahl or name(el)[len(wahl):] in TEILE], karte, X0 + i * (b + gap), y, b, h)
        el = endung(neu, '-titel')
        setze_pos(el, h=titelh(s['titel']))
        setze_text(el, [s['titel']])
        groesse_setzen(el, gt)
        el = endung(neu, '-liste')
        setze_pos(el, y=y + (ly - ky) + titelh(s['titel']) - 50.4, h=listenh(s['punkte']))
        setze_text(el, s['punkte'])
        bau.symbol_setzen(endung(neu, '-icon'), s['symbol'])
    return y + h


def b_stationen(bau, blk, y):
    """Schritte als nummerierte Stationen (Agenda-Folie der Vorlage)."""
    v = bau.v
    karte = v.form(v.stationen, 'station-1')
    muster = [el for el in v.formen(v.stationen, 'station-1') if name(el) == 'station-1' or name(el)[9:] in TEILE]
    kx, ky, kb, kh = pos(karte)
    nr = v.form(v.stationen, 'station-1-nr')
    text = v.form(v.stationen, 'station-1-text')
    tx, ty, tb, th = pos(text)
    if blk.get('marke'):
        y = b_marke(bau, blk['marke'], y)
    schritte = blk['schritte']
    n = len(schritte)
    gap = 11.0
    b = (BREITE - gap * (n - 1)) / n
    textb = tb + (b - kb)
    gr1, gr2 = textgroesse(text, 0), textgroesse(text, 1)
    nr_h = 56.0
    ty_neu = (pos(nr)[1] - ky) + nr_h + 8
    g1 = min(passend(s['titel'], textb, gr1) for s in schritte)
    hs = [hoehe(s['titel'], textb, g1, 'fett') + (6 + hoehe(s['text'], textb, gr2) if s.get('text') else 0) for s in schritte]
    h = ty_neu + max(hs) + 16
    for i, s in enumerate(schritte):
        neu = bau.gruppe(muster, karte, X0 + i * (b + gap), y, b, h)
        el = endung(neu, '-nr')
        setze_pos(el, h=nr_h)
        setze_text(el, [f'{i + 1:02d}'])
        el = endung(neu, '-text')
        setze_pos(el, y=y + ty_neu, h=max(hs) + 4)
        setze_text(el, [s['titel']] + ([s['text']] if s.get('text') else []))
        groesse_setzen(el, g1, 0)
    return y + h


def b_marke(bau, t, y):
    el = bau.klon(bau.v.form(bau.v.drei, 'rollen-titel'))
    setze_pos(el, X0, y, BREITE, 22)
    setze_text(el, [t])
    return y + 28


def b_pillen(bau, blk, y):
    v = bau.v
    if blk.get('marke'):
        y = b_marke(bau, blk['marke'], y)
    form, text = v.form(v.drei, v.rolle), v.form(v.drei, v.rolle + '-text')
    gr = textgroesse(text)
    x = X0
    for t in blk['begriffe']:
        b = textbreite(t, gr) + 28
        if x + b > X0 + BREITE:
            x, y = X0, y + 39
        for muster in (form, text):
            el = bau.klon(muster)
            setze_pos(el, x, y, b, 30.24)
        setze_text(el, [t])
        x += b + 11
    return y + 30.24


def b_grundsatz(bau, blk, y):
    v = bau.v
    form, text = v.form(v.acht, 'grundsatz'), v.form(v.acht, 'grundsatz-text')
    fx, fy, fb, fh = pos(form)
    tx, ty, tb, th = pos(text)
    t = (blk['marke'] + ': ' if blk.get('marke') else '') + blk['text']
    gr = textgroesse(text)
    h = max(fh, hoehe(t, tb, gr, 'fett') + 22)
    el = bau.klon(form)
    setze_pos(el, X0, y, BREITE, h)
    el = bau.klon(text)
    setze_pos(el, X0 + (tx - fx), y, tb, h)
    setze_text(el, [t])
    return y + h


def umformen(elemente):
    """Elemente ohne Gegenstück in der Vorlage auf Karten/Spalten abbilden; benachbarte Kartenlisten zusammenlegen."""
    aus = []
    for el in elemente:
        art = el['art']
        if art == 'standort':
            st, m, ni = el['stationen'], el['mandanten'], el['nicht']
            el = {'art': 'spalten', 'spalten': [
                {'symbol': el['ort']['symbol'], 'titel': el['ort']['titel'], 'punkte': [f"{s['titel']}: {s['text']}" for s in st]},
                {'symbol': m['symbol'], 'titel': m['titel'], 'punkte': [m['text']] + [', '.join(m['schulen'])]},
                {'symbol': 'nein', 'titel': ni['marke'], 'punkte': [p['titel'] for p in ni['punkte']]}]}
        elif art == 'anbindung':
            el = {'art': 'karten', 'karten': el['arme']}
        elif art == 'protokollkette':
            el = {'art': 'grundsatz', 'marke': el['titel'], 'text': el['text'] + ' Erfasst: ' + ', '.join(el['glieder']) + '.'}
        if el['art'] == 'karten' and aus and aus[-1]['art'] == 'karten':
            aus[-1] = {'art': 'karten', 'karten': aus[-1]['karten'] + el['karten']}
        else:
            aus.append(el)
    return aus


def b_element(bau, el, y):
    art = el['art']
    if art == 'karten':
        return (b_drei if len(el['karten']) <= 3 else b_kk)(bau, el['karten'], y)
    if art == 'spalten':
        return b_spalten(bau, el['spalten'], y)
    if art == 'schritte':
        return b_stationen(bau, el, y)
    if art == 'begriffe':
        return b_pillen(bau, el, y)
    if art == 'grundsatz':
        return b_grundsatz(bau, el, y)
    raise ValueError(f'unbekanntes Element {art}')


# ---------------------------------------------------------------------------------------------------------------------- Folien
def titelfolie(praes, v, f, inhalt):
    folie = folie_kopieren(praes, v.folien[v.titel - 1])
    baum = folie.shapes._spTree
    for el in list(baum)[2:]:
        if name(el).startswith('titel-screenshot'):
            baum.remove(el)
    produkt = inhalt.get('produkt', '')
    teile = re.match(r'^([A-Z][a-z]+)(.*)$', produkt)
    for el in list(baum)[2:]:
        n = name(el)
        if n == 'wortmarke':
            runs = el.findall('.//' + qn('a:r'))
            if teile and len(runs) >= 2 and teile.group(2):
                runs[0].find(qn('a:t')).text, runs[1].find(qn('a:t')).text = teile.group(1), teile.group(2)
                for r in runs[2:]:
                    r.getparent().remove(r)
            else:
                setze_text(el, [produkt])
        if n in ('wortmarke', 'untertitel', 'zweck', 'stand'):
            x, y_, b, h = pos(el)
            setze_pos(el, b=max(b, 600))
        if n == 'wortmarke':
            r0 = el.find('.//' + qn('a:rPr'))
            gr = int(r0.get('sz', '6000')) / 100 if r0 is not None else 60
            breite = textbreite(produkt, gr, 'halbfett') * 1.08
            if breite > 600:
                groesse_setzen(el, int(gr * 600 / breite))
        elif n == 'untertitel':
            titel = f['titel']
            if produkt and titel.startswith(produkt + ':'):
                titel = titel[len(produkt) + 1:].strip()
            setze_text(el, [titel])
        elif n == 'zweck':
            setze_text(el, [f.get('unterzeile', '')])
        elif n == 'stand':
            setze_text(el, [f['dachzeile'], f.get('fuss') or inhalt.get('fuss', '')])
    return folie


def inhaltsfolie(praes, v, symbole, f, nr):
    folie = folie_kopieren(praes, v.folien[v.acht - 1])
    baum = folie.shapes._spTree
    for el in list(baum)[2:]:
        if el.find('.//' + qn('p:ph')) is None:
            baum.remove(el)
    ph = [el for el in list(baum)[2:] if el.find('.//' + qn('p:ph')) is not None and el.find('.//' + qn('p:ph')).get('type') in ('body', 'title')]
    for el in ph:
        typ = el.find('.//' + qn('p:ph')).get('type')
        setze_text(el, [f['dachzeile'].upper() if typ == 'body' else f['titel']])
    elemente = umformen(f['elemente'])
    # Probelauf zum Messen, dann mittig im freien Raum (leicht nach oben) setzen
    probe = Bauer(v, symbole, folie)
    vorher = len(baum)
    y = OBEN
    for i, el in enumerate(elemente):
        y = b_element(probe, el, y + (ABSTAND if i else 0))
    for el in list(baum)[vorher:]:
        baum.remove(el)
    if y > UNTEN:
        print(f'  Warnung: Folie {nr} ({f["id"]}) reicht bis {y:.0f} pt (Grenze {UNTEN:.0f})')
    start = OBEN + max(0, (UNTEN - y) * 0.35)
    bau = Bauer(v, symbole, folie)
    y = start
    for i, el in enumerate(elemente):
        y = b_element(bau, el, y + (ABSTAND if i else 0))
    return folie


def fusszeile_setzen(praes, text):
    for layout in praes.slide_layouts:
        for sh in layout.shapes:
            if sh.has_text_frame and sh.name == 'Text 0' and not sh.is_placeholder:
                setze_text(sh._element, [text])


def bauen(inhalt_pfad, vorlage_pfad, ziel):
    inhalt_pfad = Path(inhalt_pfad)
    inhalt = json.loads(inhalt_pfad.read_text(encoding='utf-8'))
    spec = importlib.util.spec_from_file_location('symbole', inhalt_pfad.parent / 'symbole.py')
    symbole = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(symbole)
    praes = Presentation(vorlage_pfad)
    v = Vorlage(praes)
    alt = list(praes.slides._sldIdLst)
    for nr, f in enumerate(inhalt['folien'], 1):
        folie = titelfolie(praes, v, f, inhalt) if f['typ'] == 'titel' else inhaltsfolie(praes, v, symbole, f, nr)
        ids_neu(folie)
        if f.get('notiz'):
            notizen = folie.notes_slide
            if notizen.notes_text_frame is not None:
                notizen.notes_text_frame.text = f['notiz']
            else:  # Notizenmaster der Vorlage ohne Textplatzhalter: Platzhalter mit eigener Lage einfügen
                sp = etree.fromstring(
                    '<p:sp xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main" '
                    'xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main"><p:nvSpPr><p:cNvPr id="90" name="Notizen"/>'
                    '<p:cNvSpPr><a:spLocks noGrp="1"/></p:cNvSpPr><p:nvPr><p:ph type="body" idx="1"/></p:nvPr></p:nvSpPr>'
                    f'<p:spPr><a:xfrm><a:off x="{PT * 40}" y="{PT * 380}"/><a:ext cx="{PT * 460}" cy="{PT * 300}"/></a:xfrm></p:spPr>'
                    '<p:txBody><a:bodyPr wrap="square"/><a:lstStyle/><a:p><a:r><a:rPr lang="de-DE" sz="1200"/><a:t/></a:r></a:p></p:txBody></p:sp>')
                sp.find('.//' + qn('a:t')).text = f['notiz']
                notizen.shapes._spTree.append(sp)
    for sld in alt:  # Vorlagefolien entfernen
        praes.part.drop_rel(sld.get(qn('r:id')))
        praes.slides._sldIdLst.remove(sld)
    fusszeile_setzen(praes, inhalt.get('fuss', ''))
    praes.core_properties.title = inhalt['titel']
    praes.save(ziel)
    print(f'{ziel}: {len(inhalt["folien"])} Folien (Design VhsPerfekt)')


if __name__ == '__main__':
    if len(sys.argv) != 4:
        sys.exit(__doc__)
    bauen(*sys.argv[1:])
