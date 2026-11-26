// Signaturschlüssel im Browser (architektur.md „Signatur und Zertifikate“, FK-09 R12):
// ECDSA P-256, nicht exportierbar, Ablage des CryptoKey in IndexedDB. Der private Schlüssel verlässt den Rechner nie.
window.scSignatur = (function () {
    const DB = 'schulperfekt-signatur', STORE = 'schluessel';
    function oeffnen() {
        return new Promise((ok, fehler) => {
            const r = indexedDB.open(DB, 1);
            r.onupgradeneeded = () => r.result.createObjectStore(STORE);
            r.onsuccess = () => ok(r.result);
            r.onerror = () => fehler(r.error);
        });
    }
    async function lesen(id) {
        const db = await oeffnen();
        return new Promise((ok, fehler) => { const r = db.transaction(STORE).objectStore(STORE).get(id); r.onsuccess = () => ok(r.result); r.onerror = () => fehler(r.error); });
    }
    async function schreiben(id, wert) {
        const db = await oeffnen();
        return new Promise((ok, fehler) => { const t = db.transaction(STORE, 'readwrite'); t.objectStore(STORE).put(wert, id); t.oncomplete = () => ok(); t.onerror = () => fehler(t.error); });
    }
    const b64 = buf => btoa(String.fromCharCode(...new Uint8Array(buf)));
    const hexZuBytes = hex => new Uint8Array(hex.match(/.{2}/g).map(h => parseInt(h, 16)));
    return {
        async vorhanden(personId) { const e = await lesen(personId); return e && e.zertifikatId ? e.zertifikatId : null; },
        async erzeugen(personId, herausforderung) {
            const paar = await crypto.subtle.generateKey({ name: 'ECDSA', namedCurve: 'P-256' }, false, ['sign', 'verify']);
            const spki = await crypto.subtle.exportKey('spki', paar.publicKey);
            const nachweis = await crypto.subtle.sign({ name: 'ECDSA', hash: 'SHA-256' }, paar.privateKey, new TextEncoder().encode(herausforderung));
            await schreiben(personId, { paar: paar, zertifikatId: null });
            return { spki: b64(spki), nachweis: b64(nachweis) };
        },
        async zertifikatMerken(personId, zertifikatId) { const e = await lesen(personId); e.zertifikatId = zertifikatId; await schreiben(personId, e); },
        async signieren(personId, pruefwertHex) {
            const e = await lesen(personId);
            if (!e || !e.zertifikatId) { return null; }
            const sig = await crypto.subtle.sign({ name: 'ECDSA', hash: 'SHA-256' }, e.paar.privateKey, hexZuBytes(pruefwertHex));
            return { zertifikatId: e.zertifikatId, signatur: b64(sig) };
        },
        async vergessen(personId) { await schreiben(personId, null); }
    };
})();
