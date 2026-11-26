/* Eltern-App, Lehrkräfte-App, Schulträger, Schulaufsicht */
(function () {
  const { seite } = Mock;

  seite('eltern', (z, b) => ({
    pfad: 'Weitere Sichten', titel: 'Eltern-App',
    unter: 'Für Familie Hoffmann: alles zur Schule auf dem Handy, in der eigenen Sprache',
    aktionen: b.knopf('Lehrkräfte-App', '', '#/lehrkraft'),
    inhalt: `<div class="buehne">
      ${b.handy(`
        <div class="appkarte"><h3>Guten Morgen, Julia</h3><p>Mia · 2b · heute 8:00–16:00 (OGS)</p></div>
        <div class="grossknopf">Mia krankmelden</div>
        <div class="appkarte" style="border-left:4px solid var(--sc-sonne)"><h3>Bitte bestätigen</h3><p>Schwimmunterricht ab April · bis 19.03.</p></div>
        <div class="appkarte"><h3>Heute geändert</h3><p>1.–2. Stunde Deutsch bei Herrn Neumann (Vertretung)</p></div>
        <div class="appkarte"><h3>Abholung</h3><p>Diese Woche: Papa-Woche · Tobias holt ab</p></div>
      `, { titel: 'SchulPerfekt', wer: 'JH' })}
      ${b.handy(`
        <div class="appkarte"><h3>Mia krankmelden</h3><p>Die Klassenleitung und die Mensa werden informiert.</p></div>
        <div class="appkarte"><p style="margin-bottom:8px"><b>Wie lange?</b></p><div class="wahl"><span class="an">heute</span><span>heute und morgen</span><span>bis …</span></div></div>
        <div class="appkarte"><p style="margin-bottom:8px"><b>Grund (freiwillig)</b></p><div class="wahl"><span>Fieber</span><span class="an">Bauchweh</span><span>Arzttermin</span><span>anderer</span></div></div>
        <div class="appkarte"><p>Essen heute wird abbestellt ✓<br>Hausaufgaben kommen in die App ✓</p></div>
        <div class="grossknopf">Krankmeldung senden</div>
      `, { titel: 'Krankmeldung', wer: 'JH' })}
      ${b.handy(`
        <div class="appkarte"><h3>Schwimmunterricht ab April</h3><p>Von Anna Berger · 8. März · <b>signiert</b></p></div>
        <div class="appkarte"><p>Ab dem 12. April gehen die dritten Klassen jeden Dienstag ins Hallenbad …</p><p style="margin-top:8px;color:var(--sc-tanne)"><b>🌐 Auf Türkisch lesen</b></p></div>
        <div class="appkarte"><p style="margin-bottom:8px"><b>Kann Ihr Kind schwimmen?</b></p><div class="wahl"><span>nein</span><span class="an">Seepferdchen</span><span>Bronze oder mehr</span></div></div>
        <div class="appkarte"><p style="margin-bottom:8px"><b>Busfahrt 18 €</b></p><div class="wahl"><span class="an">Überweisung mit QR-Code</span><span>bar</span></div></div>
        <div class="grossknopf">Einverstanden</div>
        <div class="grossknopf hell">Rückfrage an die Klassenleitung</div>
      `, { titel: 'Elternbrief', tab: 'Nachrichten', wer: 'JH' })}
    </div>`,
  }));

  seite('lehrkraft', (z, b) => ({
    pfad: 'Weitere Sichten', titel: 'Lehrkräfte-App',
    unter: 'Für Herrn Neumann: der Tag, die Klasse, die Vertretung, auch offline',
    aktionen: b.knopf('Eltern-App', '', '#/eltern'),
    inhalt: `<div class="buehne">
      ${b.handy(`
        <div class="appkarte"><h3>Mein Montag</h3><p>5 Stunden · 1 Aufsicht · Konferenz 16 Uhr</p></div>
        <div class="appkarte" style="border-left:4px solid var(--sc-sonne)"><h3>1.–2. Std. Vertretung 2b</h3><p>Deutsch statt Frau Kramer · Ihre Teamklasse · Material liegt im Kursraum</p></div>
        <div class="appkarte"><h3>3. Std. Mathe 2b</h3><p>Raum 104</p></div>
        <div class="appkarte"><h3>9:35 Aufsicht Hof vorne</h3><p>mit Frau Brandt</p></div>
        <div class="appkarte"><h3>5. Std. Sachunterricht 4b</h3><p>Tablets: Bildschirm teilen bereit</p></div>
      `, { titel: 'Mein Tag', tabs: ['Tag', 'Klassen', 'Nachrichten', 'Mehr'], tab: 'Tag', wer: 'TN' })}
      ${b.handy(`
        <div class="appkarte"><h3>2b · Anwesenheit</h3><p>1. Stunde · 22 da · 2 entschuldigt · 1 offen</p></div>
        <div class="wahl grid">${['Mia', 'Elias', 'Emma ✚', 'Ben', 'Sofia', 'Paul', 'Hannah', 'Luis', 'Aylin ⏱', 'Jonas', 'Marie', 'Finn', 'Lea', 'Mats', 'Ida', 'Karim ?'].map(n => `<span class="${n.includes('?') ? '' : n.match(/[✚⏱]/) ? '' : 'an'}">${n}</span>`).join('')}</div>
        <div class="appkarte"><p><b>Karim</b> fehlt ohne Meldung. Eltern werden um 8:20 automatisch gefragt.</p></div>
        <div class="grossknopf">Speichern</div>
      `, { titel: 'Klassenbuch', tabs: ['Tag', 'Klassen', 'Nachrichten', 'Mehr'], tab: 'Klassen', wer: 'TN' })}
      ${b.handy(`
        <div class="appkarte" style="background:#16241b;color:#e7f1ea"><h3 style="color:#fff">ÜBUNG · Räumung</h3><p style="color:#c9dccf">Sammelplatz Sportplatz</p></div>
        <div class="appkarte"><h3>Meine Klasse: 4b</h3><p>23 Kinder laut Klassenbuch</p></div>
        <div class="grossknopf">Alle 23 da</div>
        <div class="grossknopf hell">Es fehlen Kinder …</div>
        <div class="grossknopf hell">Verletzt / Hilfe nötig</div>
      `, { titel: 'Notfall', tabs: ['Tag', 'Klassen', 'Nachrichten', 'Mehr'], tab: 'Tag', wer: 'TN' })}
    </div>`,
  }));

  seite('m18', (z, b) => ({
    kopf: 'traeger',
    pfad: 'Schulträger', titel: 'Trägerportal · Stadt Lindenbrück',
    unter: '9 Schulen auf einer Plattform · 3.412 Schülerinnen und Schüler · Stand 15. März 2027',
    aktionen: b.knopf('Schule anlegen') + b.knopf('Bericht für den Schulausschuss', 'haupt'),
    inhalt: `
      <div class="raster r4">${b.kpi('9', 'Schulen auf SchulPerfekt', '6 Grundschulen, 3 weiterführende', '', true)}${b.kpi('2.946', 'verwaltete Geräte', 'Android, iPadOS, Windows')}${b.kpi('1.184 / 1.240', 'OGS-Plätze belegt', '95 %', 'warn')}${b.kpi('14', 'offene Gebäudemeldungen', '2 mit Sicherheitsbezug', 'krit')}</div>
      <div class="raster r21 abstand">
        ${b.karte('Schülerzahlprognose Grundschulen', b.diagramm({ achse: ['24/25', '25/26', '26/27', '27/28', '28/29', '29/30', '30/31'], max: 1800, reihen: [{ farbe: '#1f5f45', werte: [1420, 1465, 1502, null, null, null, null] }, { farbe: '#f2b33d', werte: [null, null, 1502, 1561, 1612, 1648, 1630], art: 'linie' }] }) + b.legende([['Ist', '#1f5f45'], ['Prognose aus Geburten, Zuzug und Neubaugebieten', '#f2b33d']]) + '<div class="klein">Ab 2028/29 fehlen rechnerisch 2 Eingangsklassen im Bezirk Nord.</div>')}
        ${b.karte('Schulen', b.tab(['Schule', '#Kinder', 'OGS', 'Meldungen'], [
          ['GS am Lindenhof', '384', b.pille('98 %', 'warn'), b.pille('2', 'warn')],
          ['GS Am Bach', '271', b.pille('88 %', 'gut'), b.pille('1', '')],
          ['GS Nord', '338', b.pille('100 %', 'krit'), b.pille('4', 'warn')],
          ['Gesamtschule Lindenbrück', '1.102', '–', b.pille('3', '')],
          ['+ 5 weitere', '1.317', '', ''],
        ]))}
      </div>
      <div class="raster r3 abstand">
        ${b.karte('Gebäude', b.liste([b.zeile('<b>Wasserschaden Turnhalle</b> GS am Lindenhof', b.pille('Handwerker Di', 'info')), b.zeile('<b>Zaun locker</b> GS am Lindenhof', b.pille('Sicherheit', 'krit')), b.zeile('<b>Heizung</b> GS Nord', b.pille('Auftrag erteilt', 'tanne'))]))}
        ${b.karte('Anmeldungen Klasse 1, stadtweit', `<div class="raster r2">${b.kpi('612', 'Anmeldungen')}${b.kpi('17', 'Doppelanmeldungen aufgelöst', '', 'gut')}</div><div class="klein abstand">Freie Plätze werden Familien von der Nachrückliste direkt angeboten.</div>`)}
        ${b.karte('Schülerbeförderung', b.liste([b.zeile('Anspruch geprüft', '418 Kinder'), b.zeile('Schülertickets ausgegeben', '402'), b.zeile('Schwimmbus Linie S', b.pille('3 Schulen', 'tanne'))]))}
      </div>
      <div class="abstand">${b.hinweis('Der Träger sieht Kennzahlen und eigene Aufgaben (Gebäude, Geräte, OGS, Beförderung), aber keine Noten, Förderpläne oder Gesundheitsdaten.', 'info')}</div>`,
  }));

  seite('m19', (z, b) => ({
    kopf: 'aufsicht',
    pfad: 'Schulaufsicht', titel: 'Grundschulen im Kreis · Überblick',
    unter: 'Nur freigegebene, zusammengefasste Kennzahlen · keine Personendaten',
    aktionen: b.knopf('Abfrage an Schulen') + b.knopf('Bericht exportieren', 'haupt'),
    inhalt: `
      <div class="raster r4">${b.kpi('23', 'Grundschulen')}${b.kpi('0,4 %', 'Unterrichtsausfall Februar', 'Kreisdurchschnitt', 'gut', true)}${b.kpi('21 / 23', 'Berichte fristgerecht', '')}${b.kpi('97 %', 'Unterrichtsversorgung', '', 'gut')}</div>
      <div class="raster r21 abstand">
        ${b.karte('Unterrichtsversorgung je Schule', b.diagramm({ achse: ['Lindenhof', 'Am Bach', 'Nord', 'Süd', 'Hagen', 'Ost'], max: 110, einheit: ' %', reihen: [{ farbe: '#1f5f45', werte: [101, 97, 92, 99, 95, 103] }] }))}
        ${b.karte('Eingegangen', b.liste([b.zeile('<b>Ausfallstatistik Februar</b> · GS am Lindenhof', b.pille('signiert', 'gut')), b.zeile('<b>Schulstatistik</b> · 23 Schulen', b.pille('plausibel', 'gut')), b.zeile('<b>Abfrage Schwimmfähigkeit</b>', b.pille('19 / 23', 'warn'))]))}
      </div>`,
  }));
})();
