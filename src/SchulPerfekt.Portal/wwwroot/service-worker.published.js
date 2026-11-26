// Offline-Betrieb (FA-503): App-Dateien beim Installieren zwischenspeichern; API-Aufrufe gehen immer ans Netz
// (Offline-Daten liegen in IndexedDB, siehe js/portal.js).
self.importScripts('./service-worker-assets.js');
self.addEventListener('install', event => event.waitUntil(onInstall(event)));
self.addEventListener('activate', event => event.waitUntil(onActivate(event)));
self.addEventListener('fetch', event => event.respondWith(onFetch(event)));

const cacheNamePrefix = 'schulperfekt-';
const cacheName = `${cacheNamePrefix}${self.assetsManifest.version}`;
const offlineAssetsInclude = [/\.dll$/, /\.pdb$/, /\.wasm/, /\.html/, /\.js$/, /\.json$/, /\.css$/, /\.woff$/, /\.png$/, /\.svg$/, /\.webmanifest$/];

async function onInstall() {
    const assetsRequests = self.assetsManifest.assets
        .filter(asset => offlineAssetsInclude.some(pattern => pattern.test(asset.url)))
        .map(asset => new Request(asset.url, { integrity: asset.hash, cache: 'no-cache' }));
    await caches.open(cacheName).then(cache => cache.addAll(assetsRequests));
}

async function onActivate() {
    const cacheKeys = await caches.keys();
    await Promise.all(cacheKeys.filter(key => key.startsWith(cacheNamePrefix) && key !== cacheName).map(key => caches.delete(key)));
}

async function onFetch(event) {
    if (event.request.method !== 'GET' || event.request.url.includes('/api/')) {
        return fetch(event.request);
    }
    const shouldServeIndexHtml = event.request.mode === 'navigate';
    const request = shouldServeIndexHtml ? 'index.html' : event.request;
    const cache = await caches.open(cacheName);
    return (await cache.match(request)) || fetch(event.request);
}

// Web-Push (Fahrplan I6): nur Schule und „Neue Mitteilung“ anzeigen, Inhalte stehen in der App
self.addEventListener('push', event => {
    const d = event.data ? event.data.json() : { titel: 'SchulPerfekt', text: 'Neue Mitteilung', ziel: '/app/' };
    event.waitUntil(self.registration.showNotification(d.titel, { body: d.text, data: { ziel: d.ziel }, lang: 'de' }));
});
self.addEventListener('notificationclick', event => {
    event.notification.close();
    const ziel = new URL(event.notification.data?.ziel ?? '/app/', self.location.origin).href;
    event.waitUntil(clients.matchAll({ type: 'window', includeUncontrolled: true }).then(fenster => {
        const offen = fenster.find(f => f.url.startsWith(ziel));
        return offen ? offen.focus() : clients.openWindow(ziel);
    }));
});
