// Verhalten über data-Attribute (CSP ohne Inline-Skripte, architektur.md „Sicherheit“).

// Barrierefreiheit (NFA-10): Eingabefelder ohne zugänglichen Namen bekommen ihn aus der sichtbaren Beschriftung.
// Radzen-Bausteine (Datum, Zahl, Auswahl) legen ihr inneres <input> selbst an; Attribute der Seite landen am äußeren Element.
// Reihenfolge: Beschriftung im selben Block (<label> vor dem Baustein) → aria-label des Bausteins → erste Zelle der Tabellenzeile → Platzhalter.
(function () {
    function hatNamen(e) {
        return e.getAttribute('aria-label') || e.getAttribute('aria-labelledby') || e.closest('label')
            || (e.id && document.querySelector('label[for="' + CSS.escape(e.id) + '"]'));
    }
    function nameFinden(e) {
        let knoten = e;
        for (let i = 0; i < 4 && knoten && knoten !== document.body; i++, knoten = knoten.parentElement) {
            const ober = knoten.parentElement;
            if (!ober) break;
            const label = [...ober.children].find(k => k.tagName === 'LABEL' && !k.contains(e) && !k.htmlFor);
            if (label && label.textContent.trim()) return label.textContent.trim();
            const eigen = knoten !== e && knoten.getAttribute && knoten.getAttribute('aria-label');
            if (eigen && eigen !== 'Leer') return eigen;
        }
        const zeile = e.closest('tr');
        if (zeile && zeile.cells.length > 1 && !zeile.cells[0].contains(e)) {
            const text = zeile.cells[0].textContent.trim();
            if (text) return text;
        }
        return e.getAttribute('placeholder') || e.getAttribute('title') || null;
    }
    function beschriften(wurzel) {
        for (const e of wurzel.querySelectorAll('input:not([type=hidden]),select,textarea')) {
            if (hatNamen(e)) continue;
            const name = nameFinden(e);
            if (name) e.setAttribute('aria-label', name);
        }
    }
    function starten() {
        beschriften(document);
        new MutationObserver(() => beschriften(document)).observe(document.body, { childList: true, subtree: true });
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', starten); else starten();
})();

// Alles-Suche (FA-3231): Strg+K bzw. „/“ springt in das Suchfeld der Kopfzeile, außer beim Schreiben in einem anderen Feld.
document.addEventListener('keydown', e => {
  const feld = document.getElementById('alles-suche');
  if (!feld) return;
  const schreibt = ['INPUT', 'TEXTAREA', 'SELECT'].includes(document.activeElement?.tagName) || document.activeElement?.isContentEditable;
  if (((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') || (e.key === '/' && !schreibt)) {
    e.preventDefault();
    feld.focus();
    feld.select();
  }
});

// Schnellauswahl (FK-16): F8 öffnet sie überall in der Verwaltung (Sekretariat und Schulleitung).
document.addEventListener('keydown', e => {
  if (e.key === 'F8') {
    const knopf = document.getElementById('schnell-knopf');
    if (knopf) { e.preventDefault(); knopf.click(); }
  }
});
