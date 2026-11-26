// Bildschirmübertragung im Browser der Lehrkraft (FA-1526): Kacheln der Schülerbildschirme auffrischen und den eigenen Bildschirm
// als JPEG-Bilder an die Geräte der Klasse senden. Bilder gehen nur durch den Arbeitsspeicher des Servers (ohne Aufzeichnung).
window.scBildschirm = {
    _kacheln: null,
    _strom: null,
    _zeit: null,

    kachelnStarten() {
        if (this._kacheln) return;
        this._kacheln = setInterval(() => {
            document.querySelectorAll('img[data-bild]').forEach(i => {
                const neu = new Image();
                neu.onload = () => { i.src = neu.src; i.classList.remove('sc-bild-leer'); };
                neu.src = i.dataset.bild + '?t=' + Date.now();
            });
        }, 800);
    },

    kachelnStoppen() {
        clearInterval(this._kacheln);
        this._kacheln = null;
    },

    async teilen(id) {
        let strom;
        try {
            strom = await navigator.mediaDevices.getDisplayMedia({ video: { frameRate: 5 }, audio: false });
        } catch {
            return false; // abgelehnt oder nicht unterstützt
        }
        const video = document.createElement('video');
        video.srcObject = strom;
        video.muted = true;
        await video.play();
        const leinwand = document.createElement('canvas');
        this._strom = strom;
        const senden = async () => {
            if (!this._strom) return;
            const breite = Math.min(1280, video.videoWidth || 1280);
            const hoehe = Math.round((video.videoHeight || 720) * breite / (video.videoWidth || 1280));
            leinwand.width = breite;
            leinwand.height = hoehe;
            leinwand.getContext('2d').drawImage(video, 0, 0, breite, hoehe);
            const bild = await new Promise(r => leinwand.toBlob(r, 'image/jpeg', 0.6));
            try {
                const antwort = await fetch(`api/bildschirm/${id}/bild`, { method: 'POST', body: bild, headers: { 'Content-Type': 'image/jpeg' } });
                if (antwort.status === 410) { this.beenden(); return; }
            } catch { /* kurz kein Netz: weiter versuchen */ }
            this._zeit = setTimeout(senden, 700);
        };
        strom.getVideoTracks()[0].addEventListener('ended', () => this.beenden());
        senden();
        return true;
    },

    teiltGerade() {
        return this._strom !== null;
    },

    beenden() {
        clearTimeout(this._zeit);
        this._strom?.getTracks().forEach(t => t.stop());
        this._strom = null;
    },
};
