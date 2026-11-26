// PWA: Service Worker und Offline-Speicher (FA-503). Tagesplan, Lerngruppenlisten und Erklärungen des Tages liegen in IndexedDB;
// Erfassungen ohne Netz kommen in eine Warteschlange und werden mit Gerätezeit übertragen, sobald Netz da ist (FK-07 R4).
if ('serviceWorker' in navigator) { navigator.serviceWorker.register('service-worker.js'); }
window.scOffline = (function () {
    const DB = 'schulperfekt-app';
    function oeffnen() {
        return new Promise((ok, fehler) => {
            const r = indexedDB.open(DB, 1);
            r.onupgradeneeded = () => { r.result.createObjectStore('tage'); r.result.createObjectStore('warteschlange'); };
            r.onsuccess = () => ok(r.result);
            r.onerror = () => fehler(r.error);
        });
    }
    async function mit(store, modus, f) {
        const db = await oeffnen();
        return new Promise((ok, fehler) => {
            const t = db.transaction(store, modus);
            const r = f(t.objectStore(store));
            t.oncomplete = () => ok(r && 'result' in r ? r.result : undefined);
            t.onerror = () => fehler(t.error);
        });
    }
    return {
        online: () => navigator.onLine,
        tagSpeichern: (datum, json) => mit('tage', 'readwrite', s => s.put(json, datum)),
        tagLaden: (datum) => mit('tage', 'readonly', s => s.get(datum)),
        erfassungMerken: (id, json) => mit('warteschlange', 'readwrite', s => s.put(json, id)),
        warteschlange: () => mit('warteschlange', 'readonly', s => s.getAll()),
        entfernen: (id) => mit('warteschlange', 'readwrite', s => s.delete(id)),
        beiNetz: (dotnet) => window.addEventListener('online', () => dotnet.invokeMethodAsync('NetzWiederDa')),
    };
})();

// Web-Push (Fahrplan I6): Abo über den Service Worker; der Server bekommt nur Endpunkt und öffentliche Schlüssel des Browsers.
window.scPush = (function () {
    const b64 = buf => btoa(String.fromCharCode(...new Uint8Array(buf))).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
    const roh = s => Uint8Array.from(atob(s.replace(/-/g, '+').replace(/_/g, '/') + '='.repeat((4 - s.length % 4) % 4)), c => c.charCodeAt(0));
    const registrierung = () => navigator.serviceWorker.ready;
    return {
        unterstuetzt: () => 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window,
        endpunkt: async () => (await (await registrierung()).pushManager.getSubscription())?.endpoint ?? null,
        abonnieren: async (schluessel) => {
            if (await Notification.requestPermission() !== 'granted') return null;
            const abo = await (await registrierung()).pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: roh(schluessel) });
            return { endpunkt: abo.endpoint, p256dh: b64(abo.getKey('p256dh')), auth: b64(abo.getKey('auth')) };
        },
        abmelden: async () => {
            const abo = await (await registrierung()).pushManager.getSubscription();
            if (!abo) return null;
            await abo.unsubscribe();
            return abo.endpoint;
        },
    };
})();
