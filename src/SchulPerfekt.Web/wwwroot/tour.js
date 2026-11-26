// Touren an der echten Oberfläche (FK-11): Ziel über sichtbaren Text, Sprechblase, Weiter; Zustand übersteht Seitenwechsel.
// Tastaturbedienbar (Enter/Escape), ohne Zeitlimit, Bildschirmleser-Text über role="dialog".
(function () {
    const SPEICHER = 'schulperfekt-tour';
    function zustand() { try { return JSON.parse(localStorage.getItem(SPEICHER)); } catch { return null; } }
    function speichern(z) { z ? localStorage.setItem(SPEICHER, JSON.stringify(z)) : localStorage.removeItem(SPEICHER); }
    function melden(tour, status) {
        fetch('api/lernstand', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ tourId: tour, status: status }) }).catch(() => { });
    }
    function finden(text) {
        const kandidaten = document.querySelectorAll('h1,h2,h3,button,a,label,span,summary,th');
        for (const el of kandidaten) {
            if (el.offsetParent !== null && (el.innerText || '').trim().startsWith(text)) { return el; }
        }
        return null;
    }
    let blase = null, markiert = null;
    function aufraeumen() { blase?.remove(); blase = null; markiert?.classList.remove('sc-tour-ziel'); markiert = null; }
    async function zeigen() {
        aufraeumen();
        const z = zustand();
        if (!z) { return; }
        const tour = await (await fetch(`touren/${z.id}.json`, { cache: 'no-store' })).json();
        const schritt = tour.schritte[z.schritt];
        if (!schritt) { melden(z.id, 'Abgeschlossen'); speichern(null); return; }
        const ziel = finden(schritt.ziel);
        blase = document.createElement('div');
        blase.className = 'sc-tour-blase';
        blase.setAttribute('role', 'dialog');
        blase.setAttribute('aria-live', 'polite');
        blase.innerHTML = `<b></b><p></p><button class="sc-knopf" data-weiter>Weiter <kbd>Enter</kbd></button><button class="sc-knopf leicht" data-ende>Beenden <kbd>Esc</kbd></button>`;
        blase.querySelector('b').textContent = `${tour.titel} – Schritt ${z.schritt + 1} von ${tour.schritte.length}`;
        blase.querySelector('p').textContent = ziel ? schritt.text : `${schritt.text} (Das Ziel „${schritt.ziel}“ ist auf dieser Seite nicht sichtbar.)`;
        document.body.appendChild(blase);
        if (ziel) {
            markiert = ziel;
            ziel.classList.add('sc-tour-ziel');
            ziel.scrollIntoView({ block: 'center' });
            const r = ziel.getBoundingClientRect();
            blase.style.top = Math.min(window.innerHeight - 180, r.bottom + 10) + 'px';
            blase.style.left = Math.max(10, Math.min(window.innerWidth - 360, r.left)) + 'px';
        } else {
            blase.style.top = '80px'; blase.style.right = '20px';
        }
        blase.querySelector('[data-weiter]').onclick = () => { speichern({ id: z.id, schritt: z.schritt + 1 }); zeigen(); };
        blase.querySelector('[data-ende]').onclick = () => { melden(z.id, 'Uebersprungen'); speichern(null); aufraeumen(); };
        blase.querySelector('[data-weiter]').focus();
    }
    document.addEventListener('keydown', e => {
        if (!blase) { return; }
        if (e.key === 'Escape') { blase.querySelector('[data-ende]').click(); }
    });
    const p = new URLSearchParams(location.search).get('tour');
    if (p) { speichern({ id: p, schritt: 0 }); melden(p, 'Begonnen'); }
    // Blazor rendert interaktiv nach: kurz warten, dann bei jeder Navigation neu zeigen
    setTimeout(zeigen, 900);
    window.addEventListener('popstate', () => setTimeout(zeigen, 600));
    window.scTour = { zeigen };
})();
