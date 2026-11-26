// Entwicklung: kein Zwischenspeicher, damit Änderungen sofort sichtbar sind.
self.addEventListener('fetch', () => { });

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
