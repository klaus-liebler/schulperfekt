# Erzeugt die Farbtafel der Dokumentation aus den Werten in schulperfekt.css (einzige Quelle).
import pathlib
import re

ORDNER = pathlib.Path(__file__).resolve().parent.parent / "src" / "SchulPerfekt.Web" / "wwwroot" / "design"
css = open(ORDNER / 'schulperfekt.css', encoding='utf-8').read()
werte = dict(re.findall(r'--(sc-[a-z-]+):\s*(#[0-9a-f]{6})', css))

gruppen = [
    ('Marke', ['sc-tanne', 'sc-tanne-dunkel', 'sc-tanne-hell', 'sc-minze', 'sc-sonne', 'sc-sonne-hell']),
    ('Neutral', ['sc-tinte', 'sc-schiefer', 'sc-linie', 'sc-salbei', 'sc-nebel', 'sc-weiss']),
    ('Zustände', ['sc-gut', 'sc-warn', 'sc-krit', 'sc-info', 'sc-uebung', 'sc-ki']),
]


def hell(h):
    r, g, b = (int(h[i:i + 2], 16) / 255 for i in (1, 3, 5))
    f = lambda c: c / 12.92 if c <= 0.03928 else ((c + 0.055) / 1.055) ** 2.4
    return 0.2126 * f(r) + 0.7152 * f(g) + 0.0722 * f(b)


def kontrast(a, b):
    x, y = sorted((hell(a), hell(b)), reverse=True)
    return (x + 0.05) / (y + 0.05)


b, h, abst = 120, 96, 12
breite = 6 * (b + abst) + 24
teile = []
y = 20
for titel, namen in gruppen:
    teile.append(f'<text x="12" y="{y + 4}" font-size="14" font-weight="700" fill="#17241e">{titel}</text>')
    y += 14
    for i, n in enumerate(namen):
        x = 12 + i * (b + abst)
        c = werte[n]
        textfarbe = '#ffffff' if kontrast(c, '#ffffff') >= kontrast(c, '#17241e') else '#17241e'
        k = max(kontrast(c, '#ffffff'), kontrast(c, '#17241e'))
        teile.append(f'<rect x="{x}" y="{y}" width="{b}" height="{h}" rx="10" fill="{c}" stroke="#d5ded8"/>')
        teile.append(f'<text x="{x + 10}" y="{y + 24}" font-size="13" font-weight="700" fill="{textfarbe}">{n[3:]}</text>')
        teile.append(f'<text x="{x + 10}" y="{y + 44}" font-size="12" fill="{textfarbe}" font-family="ui-monospace, monospace">{c}</text>')
        teile.append(f'<text x="{x + 10}" y="{y + 84}" font-size="11" fill="{textfarbe}">Kontrast {k:.1f}:1</text>')
    y += h + 30

svg = (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {breite} {y}" font-family="system-ui, \'Segoe UI\', \'Noto Sans\', sans-serif">'
       f'<title>SchulPerfekt-Farbtafel (aus schulperfekt.css erzeugt)</title><rect width="{breite}" height="{y}" fill="#f5f7f4"/>'
       + ''.join(teile) + '</svg>\n')
open(ORDNER / 'farbtafel.svg', 'w', encoding='utf-8', newline='\n').write(svg)  # LF auf allen Systemen
for n, c in werte.items():
    print(n, c, f'weiß {kontrast(c, "#ffffff"):.2f}', f'tinte {kontrast(c, "#17241e"):.2f}')
