// Browserprüfung der laufenden Anwendung (Fahrplan I5): alle geführten Touren durchspielen und die Hauptseiten auf einfache
// Barrierefreiheitsfehler prüfen. Headless Chrome über das DevTools-Protokoll, ohne Zusatzpakete.
//
//   node werkzeuge/browserpruefung.mjs [http://localhost:5300]
//
// Voraussetzung: Server im Entwicklungsmodus (Testanmeldung an). Endet mit Code 1, wenn ein Tourziel fehlt oder ein Fehler gefunden wird.
import { spawn } from 'node:child_process';
import { readFileSync, readdirSync, rmSync } from 'node:fs';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';
import { tmpdir } from 'node:os';

const SERVER = process.argv[2] ?? 'http://localhost:5300';
const WURZEL = join(dirname(fileURLToPath(import.meta.url)), '..');
const CHROME = process.env.CHROME ?? [
  'C:/Program Files/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
  '/usr/bin/chromium', '/usr/bin/google-chrome', '/opt/pw-browsers/chromium',
].find(p => { try { readFileSync(p); return true; } catch { return false; } });
const PORT = 9334;
const PROFIL = join(tmpdir(), 'sc-browserpruefung');

// Rolle der Tour → Testkonto (Demoschule)
const KONTEN = {
  Schulleitung: 'Annette Brenner', Vertretungsplanung: 'Tobias Kranz', Sekretariat: 'Birgit Hartmann', Systemverwaltung: 'Leon Martens',
  Lehrkraft: 'Katrin Lorenz', Klassenleitung: 'Katrin Lorenz', Eltern: 'Julia Berger',
};

// Seiten der Verwaltung und der App je Konto für die Barrierefreiheitsprüfung
const SEITEN = {
  'Annette Brenner': ['/', '/aufgaben', '/tagesplan', '/vertretung', '/klassenbuch', '/krankmeldungen', '/nachrichten', '/beurlaubungen', '/personen',
    '/personen/neu', '/personen/import', '/schuljahr', '/stundenplan', '/planung', '/dokumente', '/aufnahme', '/schuljahreswechsel', '/signatur', '/einstellungen', '/hilfe', '/rechte', '/konto', '/notfall', '/verbandbuch', '/ganztag', '/betrieb', '/leistung', '/zeugnisse', '/veranstaltungen', '/sprechtag', '/gremien', '/statistik', '/lernapps', '/raeume', '/maengel', '/pruefungen', '/schluessel', '/ausleihe', '/personal', '/finanzen', '/stundenplaner', '/monitore', '/m/demo-foyer', '/dateien', '/video', '/traeger', '/aufsicht', '/kurswahl', '/wahlen', '/smartstatistik', '/wohlbefinden'],
  'Tanja Roth': ['/ganztag', '/notfall', '/verbandbuch'],
  'Leon Martens': ['/geraete', '/protokoll', '/betrieb'],
  'Doris Lehmann': ['/traeger'],
  'Markus Feld': ['/aufsicht', '/kurswahl', '/wahlen', '/smartstatistik', '/wohlbefinden'],
  'Katrin Lorenz': ['/leistung', '/zeugnisse', '/bildschirme', '/quiz', '/werkzeuge', '/lernapps', '/app/', '/app/stunden', '/app/abwesenheit'],
  'Julia Berger': ['/app/', '/app/krankmeldung', '/app/nachrichten', '/app/entschuldigung', '/app/beurlaubung', '/app/einwilligungen'],
};

const schlaf = ms => new Promise(r => setTimeout(r, ms));
rmSync(PROFIL, { recursive: true, force: true });
const chrome = spawn(CHROME, ['--headless=new', `--remote-debugging-port=${PORT}`, `--user-data-dir=${PROFIL}`, '--no-first-run', '--no-default-browser-check',
  '--lang=de-DE', '--window-size=1400,1000', 'about:blank'], { stdio: 'ignore' });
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
async function gehe(pfad, warte = 2500) { const g = ereignis('Page.loadEventFired'); await cdp('Page.navigate', { url: SERVER + pfad }); await g; await schlaf(warte); }
async function anmelden(name) {
  await gehe('/anmelden', 800);
  const g = ereignis('Page.loadEventFired');
  // Übungszugang der Anmeldeseite (Baustein Zugang): Zeile mit dem Namen, darin der Knopf „Anmelden“
  const ok = await js(`(() => { const z = [...document.querySelectorAll('.anm-liste > div')].find(d => (d.querySelector('b')?.innerText ?? '').trim().startsWith(${JSON.stringify(name)}));
    const b = z?.querySelector('button'); if (!b) return false; b.click(); return true; })()`);
  if (!ok) throw new Error('Testkonto nicht gefunden: ' + name);
  await g; await schlaf(1500);
}

const fehler = [];
let geprueft = 0;

// 1. Touren: jedes Ziel muss auf der Startseite der Tour sichtbar sein (gleiche Suche wie tour.js)
const touren = readdirSync(join(WURZEL, 'touren')).filter(d => d.endsWith('.json')).map(d => JSON.parse(readFileSync(join(WURZEL, 'touren', d), 'utf8')));
for (const t of touren) {
  const konto = KONTEN[t.rollen?.[0]] ?? 'Annette Brenner';
  await anmelden(konto);
  await gehe('/' + (t.start ?? ''), 3500);
  for (const [i, s] of t.schritte.entries()) {
    const gefunden = await js(`(() => { for (const el of document.querySelectorAll('h1,h2,h3,button,a,label,span,summary,th'))
      if (el.offsetParent !== null && (el.innerText || '').trim().startsWith(${JSON.stringify(s.ziel)})) return true; return false; })()`);
    geprueft++;
    if (!gefunden) fehler.push(`Tour „${t.titel}“ Schritt ${i + 1}: Ziel „${s.ziel}“ nicht sichtbar (/${t.start}, ${konto})`);
  }
  console.log(`Tour ${t.id}: ${t.schritte.length} Schritte geprüft`);
}

// 2. Barrierefreiheit: Sprache, genau eine h1, Bilder mit alt, Eingaben mit Beschriftung, Schaltflächen und Links mit Namen
const PRUEFUNG = `(() => {
  const name = el => (el.getAttribute('aria-label') || el.getAttribute('aria-labelledby') && document.getElementById(el.getAttribute('aria-labelledby'))?.innerText
    || el.getAttribute('title') || el.textContent || el.value || '').trim();
  const sichtbar = el => el.checkVisibility ? el.checkVisibility() : el.offsetParent !== null;
  const funde = [];
  if (!document.documentElement.lang) funde.push('Seite ohne lang-Angabe');
  const h1 = [...document.querySelectorAll('h1')].filter(sichtbar);
  if (h1.length !== 1) funde.push(h1.length + ' sichtbare h1-Überschriften (erwartet: genau eine)');
  for (const i of document.querySelectorAll('img')) if (sichtbar(i) && !i.hasAttribute('alt')) funde.push('Bild ohne alt: ' + (i.getAttribute('src') || '').slice(0, 60));
  for (const e of document.querySelectorAll('input:not([type=hidden]),select,textarea')) {
    if (!sichtbar(e)) continue;
    // zugänglicher Name nach accname: aria-label/-labelledby, <label>, title, ersatzweise placeholder
    const beschriftet = e.getAttribute('aria-label') || e.getAttribute('aria-labelledby') || e.closest('label') || (e.id && document.querySelector('label[for="' + e.id + '"]'))
      || e.getAttribute('title') || e.getAttribute('placeholder');
    if (!beschriftet) funde.push('Eingabe ohne Beschriftung: ' + e.outerHTML.slice(0, 140));
  }
  for (const b of document.querySelectorAll('button,a[href],[role=button]')) if (sichtbar(b) && !name(b) && !b.querySelector('img[alt]:not([alt=""])')) funde.push('Schaltfläche/Link ohne Namen: ' + b.outerHTML.slice(0, 200));
  return funde;
})()`;
for (const [konto, seiten] of Object.entries(SEITEN)) {
  await anmelden(konto);
  for (const seite of seiten) {
    await gehe(seite, seite.startsWith('/app') ? 5000 : 3000);
    const funde = await js(PRUEFUNG);
    geprueft++;
    for (const f of [...new Set(funde)]) fehler.push(`${seite} (${konto}): ${f}`);
  }
  console.log(`Seiten ${konto}: ${seiten.length} geprüft`);
}

ws.close(); chrome.kill();
console.log(`\n${geprueft} Prüfungen, ${fehler.length} Funde`);
for (const f of fehler) console.log(' – ' + f);
process.exit(fehler.length === 0 ? 0 : 1);
