// Erzeugt Bildschirmfotos aller Seiten des klickbaren Mocks (docs/spezifikation/prototyp) für Präsentationen.
// Aufruf aus dem Repo-Wurzelverzeichnis:  node werkzeuge/mock-bilder.cjs [ausgabeordner] [seite …]
// Braucht Playwright mit Chromium. Bilder 1600×1000 bei doppelter Pixeldichte, Fehler der Seite brechen ab.
const { chromium } = require('playwright');
const path = require('path');
const fs = require('fs');

const ZUSTAENDE = ['m04/frei', 'm08/gesendet', 'm15/teilen', 'm34/los'];

(async () => {
  const wurzel = path.resolve(__dirname, '..');
  const ziel = path.resolve(process.argv[2] || path.join(wurzel, 'docs/spezifikation/prototyp/bilder'));
  const nur = process.argv.slice(3);
  fs.mkdirSync(ziel, { recursive: true });
  const url = 'file://' + path.join(wurzel, 'docs/spezifikation/prototyp/index.html');

  const browser = await chromium.launch();
  const seite = await browser.newPage({ viewport: { width: 1600, height: 1000 }, deviceScaleFactor: 2 });
  const fehler = [];
  seite.on('pageerror', e => fehler.push(e.message));
  await seite.goto(url + '#/start');
  const ids = (nur.length ? nur : [...await seite.evaluate(() => Mock.alle()), ...ZUSTAENDE]);
  for (const id of ids) {
    await seite.goto(url + '#/' + id);
    await seite.waitForTimeout(150);
    const datei = path.join(ziel, id.replace('/', '-') + '.png');
    await seite.screenshot({ path: datei });
    console.log('✓', id);
  }
  await browser.close();
  if (fehler.length) { console.error('Fehler auf der Seite:\n' + fehler.join('\n')); process.exit(1); }
})();
