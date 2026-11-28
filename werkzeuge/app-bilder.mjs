// Bildschirmfotos der laufenden Anwendung für Präsentationen (echte Oberfläche, Demodaten der Grundschule am Lindenhof).
// Headless Chrome über das DevTools-Protokoll wie die Browserprüfung, ohne Zusatzpakete.
//
//   node werkzeuge/app-bilder.mjs <aufnahmen.json> <ausgabeordner> [tag] [http://localhost:5300]
//
// aufnahmen.json: Liste von { "datei", "konto" (Name auf der Anmeldeseite), "pfad", "tag" (optional, nur Aufnahmen dieses Tages),
//   vorher optional "uhr" (ISO-Zeit, stellt die Uhr des Entwicklungsservers) und "szenario" (Tag der Vorführung „Schulwoche“, läuft einmal);
//   Einträge nur mit "uhr"/"szenario" und ohne "datei" sind reine Schritte.
//   "app": true (Handyansicht 390 × 844), "klick": ["Text eines Knopfs", …] (nacheinander), "warte" (ms), "scroll": "Text einer Überschrift",
//   "hoehe" (Verwaltung, Vorgabe 1000) }.
// Verwaltung 1600 × hoehe, Gerätepixelverhältnis 2. Bricht ab, wenn ein Konto, ein Knopf oder eine Überschrift fehlt.
import { spawn } from 'node:child_process';
import { readFileSync, writeFileSync, mkdirSync, rmSync } from 'node:fs';
import { join } from 'node:path';
import { tmpdir } from 'node:os';

const [, , liste, ausgabe, nurTag, server = 'http://localhost:5300'] = process.argv;
// Seiten, die Daten nachladen, brauchen nach dem Laden etwas Zeit; Radzen-Listen öffnen sich per Klick
if (!liste || !ausgabe) { console.error('Aufruf: node werkzeuge/app-bilder.mjs <aufnahmen.json> <ausgabeordner> [tag] [server]'); process.exit(2); }
const aufnahmen = JSON.parse(readFileSync(liste, 'utf8')).filter(a => !nurTag || nurTag === '-' || a.tag === nurTag);
mkdirSync(ausgabe, { recursive: true });

const CHROME = process.env.CHROME ?? [
  'C:/Program Files/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
  '/usr/bin/chromium', '/usr/bin/google-chrome', '/opt/pw-browsers/chromium',
].find(p => { try { readFileSync(p); return true; } catch { return false; } });
const PORT = 9335;
const PROFIL = join(tmpdir(), 'sc-app-bilder');
const schlaf = ms => new Promise(r => setTimeout(r, ms));
rmSync(PROFIL, { recursive: true, force: true });
const chrome = spawn(CHROME, ['--headless=new', `--remote-debugging-port=${PORT}`, `--user-data-dir=${PROFIL}`, '--no-first-run', '--no-default-browser-check',
  '--lang=de-DE', '--hide-scrollbars', '--window-size=1600,1000', 'about:blank'], { stdio: 'ignore' });
let bereit = false;
for (let i = 0; i < 60 && !bereit; i++) { try { await (await fetch(`http://127.0.0.1:${PORT}/json/version`)).json(); bereit = true; } catch { await schlaf(200); } }
const tab = await (await fetch(`http://127.0.0.1:${PORT}/json/new?about:blank`, { method: 'PUT' })).json();
const ws = new WebSocket(tab.webSocketDebuggerUrl);
await new Promise(r => ws.addEventListener('open', r, { once: true }));
let nr = 0; const offen = new Map(); const warter = [];
ws.addEventListener('message', e => {
  const m = JSON.parse(e.data);
  if (m.id && offen.has(m.id)) { offen.get(m.id)(m); offen.delete(m.id); }
  if (m.method) for (const w of [...warter]) if (w.name === m.method) { warter.splice(warter.indexOf(w), 1); w.r(m.params); }
});
const cdp = (method, params = {}) => new Promise((r, f) => { const id = ++nr; offen.set(id, m => m.error ? f(new Error(`${method}: ${m.error.message}`)) : r(m.result)); ws.send(JSON.stringify({ id, method, params })); });
const ereignis = (name, ms = 20000) => new Promise(r => { const w = { name, r }; warter.push(w); setTimeout(() => r(null), ms); });
await cdp('Page.enable'); await cdp('Runtime.enable');
async function js(a) { const r = await cdp('Runtime.evaluate', { expression: a, awaitPromise: true, returnByValue: true }); if (r.exceptionDetails) throw new Error(r.exceptionDetails.text); return r.result.value; }
async function gehe(pfad, warte = 2500) { const g = ereignis('Page.loadEventFired'); await cdp('Page.navigate', { url: server + pfad }); await g; await schlaf(warte); }
async function groesse(app, hoehe, breite = 1600, dichte = 2) {
  await cdp('Emulation.setDeviceMetricsOverride', app ? { width: 390, height: 844, deviceScaleFactor: 2, mobile: true } : { width: breite, height: hoehe, deviceScaleFactor: dichte, mobile: false });
}
let angemeldet = null;
async function anmelden(name) {
  if (angemeldet === name) return;
  await groesse(false, 1000);
  await gehe('/anmelden', 300);
  await js(`fetch('/abmelden', { method: 'POST' }).then(() => true).catch(() => true)`);
  await gehe('/anmelden', 800);
  const g = ereignis('Page.loadEventFired');
  // Übungszugang der Anmeldeseite (Baustein Zugang): Zeile mit dem Namen, darin der Knopf „Anmelden“
  const ok = await js(`(() => { const z = [...document.querySelectorAll('.anm-liste > div')].find(d => (d.querySelector('b')?.innerText ?? '').trim().startsWith(${JSON.stringify(name)}));
    const b = z?.querySelector('button'); if (!b) return false; b.click(); return true; })()`);
  if (!ok) throw new Error('Testkonto nicht gefunden: ' + name);
  await g; await schlaf(1500);
  angemeldet = name;
}

const fehler = [];
for (const a of aufnahmen) {
  try {
    if (a.uhr) {
      const r = await fetch(`${server}/entwicklung/uhr?zeit=${encodeURIComponent(a.uhr)}`, { method: 'POST' });
      if (!r.ok) throw new Error('Uhr lässt sich nicht stellen (Server mit Entwicklung:Zeitpunkt starten)');
    }
    if (a.szenario) {
      const r = await fetch(`${server}/entwicklung/schulwoche/${a.szenario}`, { method: 'POST' });
      const t = await r.text();
      console.log(t.trim());
      if (!r.ok || t.includes('✗')) throw new Error('Szenario ' + a.szenario + ' mit Fehlern');
    }
    if (!a.datei) continue;
    // ohne Konto: Seite ohne Anmeldung (z. B. Monitor); "breite"/"hoehe"/"dichte" für Bildschirme wie 1920 × 1080
    if (a.konto) await anmelden(a.konto);
    await groesse(!!a.app, a.hoehe ?? 1000, a.breite ?? 1600, a.dichte ?? 2);
    await gehe(a.pfad, a.warte ?? (a.app ? 5000 : 3000));
    for (const k of a.klick ?? []) {
      const ok = await js(`(() => { const z = ${JSON.stringify(k)};
        const text = b => { const c = b.cloneNode(true); c.querySelectorAll('i,.rzi,.material-icons,svg').forEach(x => x.remove()); return (c.textContent || b.getAttribute('aria-label') || '').replace(/\\s+/g, ' ').trim(); };
        const sichtbar = b => b.getClientRects().length > 0;
        // "liste:Name" öffnet die Auswahlliste mit diesem Namen bzw. Platzhalter, "wahl:Text" wählt einen Eintrag der offenen Liste
        if (z.startsWith('liste:')) { const n = z.slice(6); const d = [...document.querySelectorAll('.rz-dropdown')].find(d => sichtbar(d)
          && (text(d) === n || (d.querySelector('input')?.getAttribute('aria-label') ?? '') === n || (d.getAttribute('aria-label') ?? '') === n)); if (!d) return false; d.click(); return true; }
        if (z.startsWith('wahl:')) { const n = z.slice(5); const o = [...document.querySelectorAll('.rz-dropdown-item,[role=option]')].find(o => sichtbar(o) && text(o) === n);
          if (!o) return false; o.click(); return true; }
        const b = [...document.querySelectorAll('button,a,summary,[role=tab],label')].find(b => sichtbar(b) && text(b).startsWith(z))
          ?? [...document.querySelectorAll('li,td,.rz-dropdown,[role=option]')].find(b => sichtbar(b) && text(b) === z);
        if (!b) return false; b.click(); return true; })()`);
      if (!ok) {
        const da = await js(`[...document.querySelectorAll('button,[role=tab],li,.rz-dropdown')].filter(b => b.getClientRects().length > 0)
          .map(b => (b.textContent || '').replace(/\\s+/g, ' ').trim().slice(0, 30)).filter(t => t).slice(0, 60).join(' | ')`);
        throw new Error(`Knopf „${k}“ nicht gefunden. Sichtbar: ${da}`);
      }
      await schlaf(a.klickwarte ?? 2500);
    }
    if (a.scroll) {
      const ok = await js(`(() => { const el = [...document.querySelectorAll('h1,h2,h3,summary,th')].find(e => (e.innerText || '').trim().startsWith(${JSON.stringify(a.scroll)}));
        if (!el) return false; el.scrollIntoView({ block: 'start' }); window.scrollBy(0, -16); return true; })()`);
      if (!ok) throw new Error(`Überschrift „${a.scroll}“ nicht gefunden`);
      await schlaf(600);
    }
    const bild = await cdp('Page.captureScreenshot', { format: 'png' });
    writeFileSync(join(ausgabe, a.datei), Buffer.from(bild.data, 'base64'));
    console.log('✓', a.datei);
  } catch (e) {
    fehler.push(`${a.datei}: ${e.message}`);
    console.log('✗', a.datei, e.message);
  }
}
ws.close(); chrome.kill();
if (fehler.length) { console.error('Fehler:\n' + fehler.join('\n')); process.exit(1); }
