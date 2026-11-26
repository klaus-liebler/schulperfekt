// Monitor (FA-412 ff.): spielt den Ablauf (Plan-Seiten und Folien) in Schleife ab, fragt alle 30 Sekunden den Stand ab und lädt neu,
// wenn er sich geändert hat. Ohne Verbindung bleibt der letzte Stand stehen, mit Hinweis „Keine Verbindung – Stand hh:mm“. Ohne Anmeldung.
(function () {
    const el = document.querySelector('[data-monitor-token]');
    if (!el) { return; }
    const token = el.dataset.monitorToken;
    const stand = el.dataset.monitorStand;
    const ablauf = JSON.parse(el.dataset.monitorAblauf || '[]');
    const schritte = [...el.querySelectorAll('.sc-monitor-schritt')];
    const hinweis = el.querySelector('.sc-monitor-stand');
    let nr = 0;

    function zeigen() {
        if (ablauf.length === 0) { return; }
        const s = ablauf[nr % ablauf.length];
        for (const x of schritte) { x.classList.toggle('aktiv', x.dataset.art === s.a && Number(x.dataset.index) === s.i); }
        nr++;
        setTimeout(zeigen, s.s * 1000);
    }

    async function pruefen() {
        try {
            const r = await fetch(`m/${token}/stand`, { cache: 'no-store' });
            if (r.status === 404) { location.reload(); return; } // gesperrt: Seite zeigt den Hinweis
            if (!r.ok) { throw new Error(r.status); }
            const neu = await r.text();
            hinweis.hidden = true;
            if (neu !== stand) { location.reload(); }
        } catch {
            hinweis.hidden = false;
        }
    }

    zeigen();
    setInterval(pruefen, 30000);
    // um Mitternacht und stündlich neu laden (Datum, „morgen“ ab der eingestellten Uhrzeit)
    setTimeout(() => location.reload(), 3600000);
})();
