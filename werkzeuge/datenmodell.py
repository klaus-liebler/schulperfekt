"""Erzeugt den Tabellenteil von docs/spezifikation/datenmodell.md aus src/SchulPerfekt.Domain.

Aufruf (im Repo-Wurzelordner):  python werkzeuge/datenmodell.py
Ersetzt nur den Bereich zwischen <!-- generiert:anfang --> und <!-- generiert:ende -->; der Text davor und danach ist handgeschrieben.
Fremdschlüssel werden nach denselben Regeln wie in src/SchulPerfekt.Application/Daten/Datenbank.cs (Fremdschluessel) abgeleitet;
Synonyme, Ausnahmen und polymorphe Spalten werden dort ausgelesen, damit beides nicht auseinanderläuft.
"""
import pathlib, re, sys

WURZEL = pathlib.Path(__file__).resolve().parent.parent
DOMAIN = WURZEL / "src" / "SchulPerfekt.Domain"
DB = WURZEL / "src" / "SchulPerfekt.Application" / "Daten" / "Datenbank.cs"
ZIEL = WURZEL / "docs" / "spezifikation" / "datenmodell.md"

BEREICHE = {  # Ordner -> (Überschrift, Fachkonzept)
    "Mandanten": ("Mandanten und Schulen", "FK-00"), "Gemeinsam": ("Vorgang und Zeitachse", "FK-00"),
    "Querschnitt": ("Querschnitt (KI-Aufrufe, Lernstand, Rückmeldungen, Übung, Kalender)", "FK-10, FK-11"), "Identitaet": ("Identität und Rechte", "FK-01"),
    "Personen": ("Personen und Familie", "FK-02"), "Schuljahreswechsel": ("Schuljahreswechsel", "FK-03"),
    "Stundenplan": ("Schuljahr und Stundenplan", "FK-04"), "Planung": ("Planungsmodell und Optimierer", "FK-05"),
    "Vertretung": ("Vertretungsplanung", "FK-06"), "Klassenbuch": ("Klassenbuch und Anwesenheit", "FK-07"),
    "Kommunikation": ("Krankmeldung und Elternkommunikation", "FK-08"), "Aufgaben": ("Aufgaben", "FK-09"),
    "Dokumente": ("Dokumente und Signatur", "FK-09"), "Aufnahme": ("Schulanmeldung und Aufnahme", "FK-12"),
    "Geraete": ("Geräteverwaltung", "Modul 15"), "Betrieb": ("Betrieb (Postausgang, Ereignisse, Protokoll)", "FK-00"),
}
REIHENFOLGE = list(BEREICHE)
ZEITLICH = {"Stammsatz": "Stammsatz", "Bitemporal": "bitemporal", "Ereignis": "Ereignis", "Planstand": "Planstand", "Eingefroren": "eingefroren"}

def dict_aus(name, text):
    block = re.search(name + r"[^{]*\{(.*?)\n\s*\};", text, re.S).group(1)
    return block

def lade_regeln():
    t = DB.read_text(encoding="utf-8")
    poly = set(re.findall(r'"(\w+)"', dict_aus("Polymorph", t)))
    syn = dict(re.findall(r'\["(\w+)"\]\s*=\s*"(\w+)"', dict_aus("Synonyme", t)))
    aus = {(a, b): c for a, b, c in re.findall(r'\[\("(\w+)",\s*"(\w+)"\)\]\s*=\s*"(\w+)"', dict_aus("Ausnahmen", t))}
    return poly, syn, aus

def summary(lines):
    s = " ".join(re.sub(r"^\s*///\s?", "", l) for l in lines)
    s = re.sub(r"</?summary>|<para>|</para>|<list[^>]*>|</list>|<item>|</item>", " ", s)
    s = re.sub(r'<see cref="([^"]+)"\s*/>', lambda m: "`" + m.group(1).split(".")[-1] + "`", s)
    s = re.sub(r"<c>(.*?)</c>", r"`\1`", s)
    s = re.sub(r"</?b>", "**", s)
    s = re.sub(r"<[^>]+>", "", s)
    return re.sub(r"\s+", " ", s).replace("|", "\\|").strip()

def parse():
    klassen = []
    for datei in sorted(DOMAIN.rglob("*.cs")):
        bereich = datei.parent.name
        zeilen = datei.read_text(encoding="utf-8").split("\n")
        doc, attr, aktuell, tiefe = [], [], None, 0
        for z in zeilen:
            s = z.strip()
            if aktuell is None:
                if s.startswith("///"): doc.append(s); continue
                if s.startswith("[") and not s.startswith("[]"): attr.append(s); continue
                m = re.match(r"public (?:sealed |abstract )?class (\w+)(?:\s*:\s*([\w, ]+))?", s)
                if m and any(a.startswith("[Zeitlichkeit") for a in attr):
                    za = next(a for a in attr if a.startswith("[Zeitlichkeit"))
                    art = re.search(r"Zeitlichkeitsart\.(\w+)", za).group(1)
                    schl = re.findall(r"nameof\((\w+)\)", za)
                    stufe = next((re.search(r"Schutzstufe\.(\w+)", a).group(1) for a in attr if a.startswith("[Schutzstufe")), None)
                    aktuell = dict(name=m.group(1), basis=(m.group(2) or "").strip(), bereich=bereich, art=art, schluessel=schl,
                                   stufe=stufe, text=summary(doc), spalten=[])
                    klassen.append(aktuell); tiefe = 0
                doc, attr = ([], []) if (s and not s.startswith("///") and not s.startswith("[")) else (doc, attr)
                if aktuell is None: continue
            tiefe += z.count("{") - z.count("}")
            if s.startswith("///"): doc.append(s); continue
            if s.startswith("[Schutzstufe"): attr.append(s); continue
            m = re.match(r"public ([\w<>?,\[\] ]+?) (\w+) \{ get; (?:set|init); \}", s)
            if m:
                typ, name = m.group(1), m.group(2)
                stufe = next((re.search(r"Schutzstufe\.(\w+)", a).group(1) for a in attr if a.startswith("[Schutzstufe")), None)
                aktuell["spalten"].append(dict(typ=typ, name=name, text=summary(doc), stufe=stufe))
            if s and not s.startswith("///") and not s.startswith("["): doc, attr = [], []
            if tiefe <= 0 and "}" in z and aktuell is not None and s == "}":
                aktuell = None; doc, attr = [], []
    return klassen

def main():
    poly, syn, aus = lade_regeln()
    klassen = parse()
    namen = {k["name"] for k in klassen}
    def ziel(k, spalte):
        if spalte in poly: return "polymorph"
        if (k["name"], spalte) in aus: return aus[(k["name"], spalte)]
        n = spalte[:-2]; n = syn.get(n, n)
        return n if n in namen else None
    out = []
    zaehl = {}
    for k in klassen: zaehl[k["art"]] = zaehl.get(k["art"], 0) + 1
    out.append(f"Stand: erzeugt aus `src/SchulPerfekt.Domain` · {len(klassen)} Tabellen (" +
               ", ".join(f"{ZEITLICH[a]} {n}" for a, n in sorted(zaehl.items(), key=lambda x: -x[1])) + ")\n")
    out.append("| Bereich | Tabellen |\n| --- | --- |")
    for b in REIHENFOLGE:
        ks = [k for k in klassen if k["bereich"] == b]
        if ks: out.append(f"| [{BEREICHE[b][0]}](#{anker(BEREICHE[b][0])}) | " + ", ".join(k["name"] for k in ks) + " |")
    for b in REIHENFOLGE:
        ks = [k for k in klassen if k["bereich"] == b]
        if not ks: continue
        out.append(f"\n## {BEREICHE[b][0]}\n\nFachkonzept: {BEREICHE[b][1]} · Code: `src/SchulPerfekt.Domain/{b}/`\n")
        kanten = []
        for k in ks:
            for s in k["spalten"]:
                if s["name"].endswith("Id") and s["name"] != "Id" and s["typ"].startswith("Guid"):
                    z = ziel(k, s["name"])
                    if z and z != "polymorph" and z not in ("Vorgang",): kanten.append((k["name"], z, s["name"], s["typ"].endswith("?")))
        if kanten:
            out.append("```mermaid\nerDiagram")
            for a, z, sp, opt in kanten:
                out.append(f"    {z} {'|o' if opt else '||'}--o{{ {a} : {sp}")
            out.append("```\n")
        for k in ks:
            kopf = f"### {k['name']}\n\n**{ZEITLICH[k['art']]}**"
            if k["schluessel"]: kopf += f" · Gegenstand: {', '.join(k['schluessel'])} (keine überlappenden gültigen Versionen)"
            if k["stufe"]: kopf += f" · Schutzstufe {k['stufe']}"
            out.append(kopf + ("\n\n" + k["text"] if k["text"] else "") + "\n")
            out.append("| Spalte | Typ | Verweis | Bedeutung |\n| --- | --- | --- | --- |")
            for s in k["spalten"]:
                v = ""
                if s["name"].endswith("Id") and s["name"] != "Id" and s["typ"].startswith("Guid"):
                    z = ziel(k, s["name"]); v = "→ " + z if z and z != "polymorph" else ("polymorph" if z else "")
                if s["name"] == "Id": v = "Primärschlüssel (UUIDv7)"
                t = (s["text"] + (f" (Schutzstufe {s['stufe']})" if s["stufe"] else "")).strip()
                out.append(f"| {s['name']} | `{s['typ']}` | {v} | {t} |")
            if k["basis"] == "BitemporaleVersion":
                out.append("| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |")
            out.append("")
    erzeugt = "\n".join(out)
    text = ZIEL.read_text(encoding="utf-8")
    a, e = "<!-- generiert:anfang -->", "<!-- generiert:ende -->"
    neu = text[: text.index(a) + len(a)] + "\n" + erzeugt + "\n" + text[text.index(e):]
    ZIEL.write_text(neu, encoding="utf-8", newline="\n")  # LF auf allen Systemen (sonst CRLF unter Windows)
    print(f"{len(klassen)} Tabellen nach {ZIEL.relative_to(WURZEL)} geschrieben")

def anker(t):
    t = t.lower()
    t = re.sub(r"[^\w\- äöüß]", "", t)
    return t.replace(" ", "-")

if __name__ == "__main__":
    sys.exit(main())
