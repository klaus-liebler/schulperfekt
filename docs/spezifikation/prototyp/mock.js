/* SchulPerfekt – klickbarer Mock des Endausbaus.
   Kern: Navigation, Hash-Routing, Bausteine. Die Seiten stehen in seiten-*.js und melden sich mit Mock.seite(id, fn) an.
   Alle Namen und Zahlen sind erfunden (Grundschule am Lindenhof, Lindenbrück, NRW). */
(function () {
  const DESIGN = '../../../src/SchulPerfekt.Web/wwwroot/design/';
  const seiten = {};

  const NAV = [
    { gruppe: 'Überblick', punkte: [
      ['start', 'Mein Schultag', '', 7],
      ['m20', 'Aufgaben und Abläufe', '20', 4],
      ['uebersicht', 'Alle Funktionen', ''],
    ] },
    { gruppe: 'Unterricht', punkte: [
      ['m03', 'Stundenplan', '03'],
      ['m04', 'Vertretung', '04', 3],
      ['m05', 'Klassenbuch', '05'],
      ['m06', 'Leistung und Zeugnisse', '06'],
      ['m07', 'Förderung', '07'],
      ['m14', 'Lernen und Kurse', '14'],
      ['m26', 'Lernwege und Portfolio', '26'],
      ['m27', 'Schulsport', '27'],
    ] },
    { gruppe: 'Menschen', punkte: [
      ['m02', 'Schülerinnen und Schüler', '02'],
      ['m13', 'Personal und Aufsichten', '13'],
      ['m28', 'Personalentwicklung', '28'],
      ['m01', 'Konten und Rechte', '01'],
    ] },
    { gruppe: 'Kommunikation', punkte: [
      ['m08', 'Elternbriefe und Nachrichten', '08', 2],
      ['m09', 'Termine und Fahrten', '09'],
      ['m31', 'Telefon und Sprachagent', '31'],
      ['m33', 'Mitwirkung und Wahlen', '33'],
      ['m23', 'Gemeinschaft', '23'],
      ['m30', 'Öffentlichkeit', '30'],
    ] },
    { gruppe: 'Schulleben', punkte: [
      ['m24', 'Wohlbefinden', '24'],
      ['m25', 'Campus und Mensa', '25'],
      ['m12', 'Sicherheit und Notfall', '12'],
    ] },
    { gruppe: 'Organisation', punkte: [
      ['m10', 'Räume und Ausleihe', '10'],
      ['m11', 'Gebäude und Mängel', '11', 1],
      ['m15', 'Geräte und Netz', '15'],
      ['m16', 'Schulfinanzen', '16'],
      ['m21', 'Akte und Archiv', '21'],
      ['m34', 'Schulanmeldung', '34'],
    ] },
    { gruppe: 'Steuerung', punkte: [
      ['m17', 'Statistik und Berichte', '17'],
      ['m29', 'Qualität und Schulprogramm', '29'],
      ['m22', 'KI-Assistenz', '22'],
      ['m32', 'Bedienhilfen und Lernprogramm', '32'],
    ] },
    { gruppe: 'Weitere Sichten', punkte: [
      ['eltern', 'Eltern-App', ''],
      ['lehrkraft', 'Lehrkräfte-App', ''],
      ['lagebild', 'Lagebild Notfall', ''],
      ['m18', 'Schulträger', '18'],
      ['m19', 'Schulaufsicht', '19'],
    ] },
  ];

  /* ---------- Bausteine ---------- */
  const B = {
    pille: (t, art = '') => `<span class="pille ${art}">${t}</span>`,
    punkt: (art) => `<span class="punkt p-${art}"></span>`,
    kpi: (wert, name, trend = '', art = '', akzent = false) =>
      `<div class="kpi${akzent ? ' akzent' : ''}"><div class="wert ${art}">${wert}</div><div class="name">${name}</div>${trend ? `<div class="trend ${art}">${trend}</div>` : ''}</div>`,
    karte: (titel, inhalt, mehr = '', extra = '') =>
      `<div class="karte ${extra}">${titel ? `<h2>${titel}${mehr ? `<span class="mehr">${mehr}</span>` : ''}</h2>` : ''}${inhalt}</div>`,
    tab: (kopf, zeilen) =>
      `<table class="tab"><thead><tr>${kopf.map(k => k.startsWith('#') ? `<th class="zahl">${k.slice(1)}</th>` : `<th>${k}</th>`).join('')}</tr></thead><tbody>${zeilen.map(z => {
        const markiert = z.markiert; const zellen = z.zellen || z;
        return `<tr${markiert ? ' class="markiert"' : ''}>${zellen.map((c, i) => kopf[i] && kopf[i].startsWith('#') ? `<td class="zahl">${c}</td>` : `<td>${c}</td>`).join('')}</tr>`;
      }).join('')}</tbody></table>`,
    knopf: (t, art = '', ziel = '', toast = '') =>
      `<button class="knopf ${art}"${ziel ? ` data-ziel="${ziel}"` : ''}${toast ? ` data-toast="${toast}"` : ''}>${t}</button>`,
    gesperrt: (t, grund) => `<span><button class="knopf gesperrt" title="${grund}">${t}</button><div class="sperre">${grund}</div></span>`,
    ki: (titel, inhalt) => `<div class="kibox"><div class="k">✦ ${titel}</div>${inhalt}</div>`,
    folge: (titel, knoepfe) => `<div class="folge"><b>${titel}</b>${knoepfe}</div>`,
    hinweis: (t, art = '') => `<div class="hinweis ${art}">${t}</div>`,
    balken: (prozent, art = '') => `<div class="balken ${art}"><i style="width:${prozent}%"></i></div>`,
    zeile: (links, rechts = '') => `<div class="zeile">${links.startsWith('<span class="punkt') ? links : `<span class="lk">${links}</span>`}${rechts ? `<div class="rechts">${rechts}</div>` : ''}</div>`,
    liste: (zeilen) => `<div class="liste">${zeilen.join('')}</div>`,
    feld: (label, wert, breit = false) => `<div class="feld${breit ? ' breit' : ''}"><label>${label}</label><div class="eingabe">${wert}</div></div>`,
    ereignis: (wann, was) => `<div class="ereignis"><div class="wann">${wann}</div>${was}</div>`,
    link: (t, ziel) => `<a href="#/${ziel}">${t}</a>`,
    logo: (art = '') => `${DESIGN}logo${art}.svg`,
    /* Säulen- oder Liniendiagramm als SVG. reihen: [{name, farbe, werte, art:'saeule'|'linie'}] */
    diagramm: ({ breite = 640, hoehe = 220, achse, reihen, max, einheit = '' }) => {
      const l = 36, r = 10, o = 12, u = 28, w = breite - l - r, h = hoehe - o - u;
      const n = achse.length, schritt = w / n;
      const y = v => o + h - (v / max) * h;
      let s = `<svg class="diagramm" viewBox="0 0 ${breite} ${hoehe}" role="img">`;
      for (let i = 0; i <= 4; i++) {
        const v = max * i / 4, yy = y(v);
        s += `<line x1="${l}" x2="${breite - r}" y1="${yy}" y2="${yy}" stroke="#e3eae5"/><text x="${l - 6}" y="${yy + 4}" font-size="11" text-anchor="end" fill="#56665d">${Math.round(v)}${einheit}</text>`;
      }
      achse.forEach((a, i) => { s += `<text x="${l + schritt * i + schritt / 2}" y="${hoehe - 8}" font-size="11" text-anchor="middle" fill="#56665d">${a}</text>`; });
      const saeulen = reihen.filter(x => x.art !== 'linie');
      const sb = Math.min(28, (schritt * 0.7) / Math.max(1, saeulen.length));
      saeulen.forEach((rh, k) => rh.werte.forEach((v, i) => {
        if (v == null) return;
        const x = l + schritt * i + schritt / 2 - (sb * saeulen.length) / 2 + k * sb;
        s += `<rect x="${x + 1}" y="${y(v)}" width="${sb - 2}" height="${o + h - y(v)}" rx="3" fill="${rh.farbe}"${rh.gestrichelt ? ' fill-opacity=".35" stroke="' + rh.farbe + '" stroke-dasharray="4 3"' : ''}/>`;
      }));
      reihen.filter(x => x.art === 'linie').forEach(rh => {
        const pkt = rh.werte.map((v, i) => v == null ? null : [l + schritt * i + schritt / 2, y(v)]).filter(Boolean);
        s += `<polyline fill="none" stroke="${rh.farbe}" stroke-width="2.5" points="${pkt.map(p => p.join(',')).join(' ')}"${rh.gestrichelt ? ' stroke-dasharray="6 4"' : ''}/>`;
        pkt.forEach(p => { s += `<circle cx="${p[0]}" cy="${p[1]}" r="3.5" fill="${rh.farbe}"/>`; });
      });
      return s + '</svg>';
    },
    legende: (eintraege) => `<div class="legende">${eintraege.map(([n, f]) => `<span><i style="background:${f}"></i>${n}</span>`).join('')}</div>`,
    handy: (inhalt, { titel = '', tab = 'Start', tabs = ['Start', 'Nachrichten', 'Termine', 'Kinder'], wer = 'MS' } = {}) => `
      <div class="handy"><div class="bild">
        <div class="status"><span>7:12</span><span>●●● ▰</span></div>
        <div class="appkopf"><img src="${DESIGN}logo-marke.svg" alt=""><b>${titel}</b><span class="wer avatar">${wer}</span></div>
        <div class="appinhalt">${inhalt}</div>
        <div class="tabbar">${tabs.map(t => `<span class="${t === tab ? 'aktiv' : ''}">${t}</span>`).join('')}</div>
      </div></div>`,
  };

  const EXTRA = {
    start: '<path d="M3 11l9-7 9 7M5 9.5V20h5v-6h4v6h5V9.5"/>',
    uebersicht: '<rect x="3" y="3" width="7" height="7" rx="1.5"/><rect x="14" y="3" width="7" height="7" rx="1.5"/><rect x="3" y="14" width="7" height="7" rx="1.5"/><rect x="14" y="14" width="7" height="7" rx="1.5"/>',
    eltern: '<rect x="6" y="2.5" width="12" height="19" rx="2.5"/><path d="M10.5 18.5h3"/>',
    lehrkraft: '<rect x="6" y="2.5" width="12" height="19" rx="2.5"/><path d="M9.5 9l1.6 1.6 3.4-3.4M10.5 18.5h3"/>',
    lagebild: '<path d="M6 18v-5a6 6 0 0 1 12 0v5M4 21h16M4 18h16M12 3v2M4.2 6.2l1.4 1.4M19.8 6.2l-1.4 1.4"/>',
  };
  B.symbol = (id, groesse = 18) => {
    const m = (window.MODULSYMBOLE || {})[id];
    const inhalt = m ? m.svg : EXTRA[id];
    return inhalt ? `<svg class="sym" width="${groesse}" height="${groesse}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${inhalt}</svg>` : '';
  };
  B.name = (id, ersatz) => ((window.MODULSYMBOLE || {})[id] || {}).name || ersatz;

  /* ---------- Rahmen ---------- */
  function seitenleiste(aktiv) {
    let s = `<a class="logo" href="#/start"><img src="${DESIGN}logo-hell.svg" alt="SchulPerfekt"></a>`;
    NAV.forEach(g => {
      s += `<div class="gruppe">${g.gruppe}</div>`;
      g.punkte.forEach(([id, name, nr, zaehler]) => {
        s += `<a href="#/${id}" class="${id === aktiv ? 'aktiv' : ''}" title="${nr ? 'Modul ' + nr : ''}">${B.symbol(id)}${B.name(id, name)}${zaehler ? `<span class="zaehler">${zaehler}</span>` : ''}</a>`;
      });
    });
    return s;
  }

  function kopf(art) {
    if (art === 'traeger') return `<div class="kopf"><div><div class="schule">Stadt Lindenbrück · Schulverwaltungsamt</div><div class="schulwahl">Schulträger · 9 Schulen · Mandant „Lindenbrück“</div></div><div class="suche">Suchen in allen Schulen des Trägers …</div><div class="rechts"><span class="glocke">🔔<b>2</b></span><span>Herr Okafor</span><span class="avatar">JO</span></div></div>`;
    if (art === 'aufsicht') return `<div class="kopf"><div><div class="schule">Schulamt für den Kreis Lindenbrück</div><div class="schulwahl">Untere Schulaufsicht · Grundschulen · nur freigegebene Kennzahlen</div></div><div class="suche">Suchen …</div><div class="rechts"><span>Frau Dr. Lammers</span><span class="avatar">CL</span></div></div>`;
    return `<div class="kopf"><div><div class="schule">Grundschule am Lindenhof</div><div class="schulwahl">Lindenbrück · Schuljahr 2026/27 · Montag, 15. März 2027</div></div><div class="suche">Suchen: Kind, Klasse, Person, Raum, Vorgang …</div><div class="rechts"><span class="glocke">🔔<b>5</b></span><span>Anna Berger · Schulleitung</span><span class="avatar">AB</span></div></div>`;
  }

  /* Eine Seite liefert {pfad, titel, unter, aktionen, inhalt, kopf, klasse, band} */
  function zeichnen() {
    const roh = (location.hash || '#/start').slice(2);
    const [id, zustand] = roh.split('/');
    const fn = seiten[id] || seiten.start;
    const p = fn(zustand || '', B);
    const sym = B.symbol(id in seiten ? id : 'start', 30);
    const app = document.getElementById('app');
    app.innerHTML = `<div class="rahmen${p.klasse ? ' ' + p.klasse : ''}">
      <nav class="seitenleiste">${seitenleiste(id in seiten ? id : 'start')}</nav>
      <main class="haupt">${kopf(p.kopf)}${p.band ? `<div class="band uebung">${p.band}</div>` : ''}
        <div class="inhalt">
          ${p.pfad ? `<div class="pfad">${p.pfad}</div>` : ''}
          <div class="titelzeile">${p.ohneSymbol ? '' : `<div class="titelsymbol">${sym}</div>`}<div><h1>${p.titel}</h1>${p.unter ? `<div class="unter">${p.unter}</div>` : ''}</div>${p.aktionen ? `<div class="aktionen">${p.aktionen}</div>` : ''}</div>
          ${p.inhalt}
        </div></main></div><div id="toast"></div>`;
    document.title = `${p.titel} · SchulPerfekt (Mock)`;
    const aktiv = app.querySelector('.seitenleiste a.aktiv');
    if (aktiv && !aktiv.dataset.gesehen) aktiv.scrollIntoView({ block: 'nearest' });
  }

  function toast(t) {
    const el = document.getElementById('toast');
    el.textContent = t;
    el.className = 'zeigen';
    clearTimeout(toast.uhr);
    toast.uhr = setTimeout(() => { el.className = ''; }, 2600);
  }

  document.addEventListener('click', e => {
    const k = e.target.closest('[data-ziel],[data-toast]');
    if (!k) return;
    if (k.dataset.toast) toast(k.dataset.toast);
    if (k.dataset.ziel) location.hash = k.dataset.ziel;
  });

  window.Mock = {
    B, NAV,
    seite: (id, fn) => { seiten[id] = fn; },
    alle: () => Object.keys(seiten),
    start: () => { window.addEventListener('hashchange', zeichnen); zeichnen(); },
  };
})();
