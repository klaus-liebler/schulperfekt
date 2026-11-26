/* Organisation und Steuerung */
(function () {
  const { seite } = Mock;

  seite('m10', (z, b) => ({
    pfad: 'Organisation', titel: 'Räume und Ausleihe',
    unter: 'Räume buchen, Klassensätze ausleihen, Sammlungen mit Prüffristen',
    aktionen: b.knopf('Ausleihe scannen') + b.knopf('Raum buchen', 'haupt', '', 'Mehrzweckraum für Do 3.–4. Std. gebucht'),
    inhalt: `
      <div class="raster r21">
        ${b.karte('Mehrzweckraum · diese Woche', `<div class="plan">
          <div></div><div class="k">Mo</div><div class="k">Di</div><div class="k">Mi</div><div class="k">Do</div><div class="k">Fr</div>
          <div class="z">1–2</div><div class="s"><b>Musik 3a</b><span>BRA</span></div><div class="s leer"></div><div class="s"><b>Theater-AG</b><span>WIL</span></div><div class="s leer"></div><div class="s"><b>Musik 3c</b><span>BRA</span></div>
          <div class="z">3–4</div><div class="s"><b>Sport 2b</b><span>Halle gesperrt</span></div><div class="s"><b>Sport 4a</b><span>Halle gesperrt</span></div><div class="s leer"></div><div class="s vertr"><b>Ihre Anfrage</b><span>Elternabend-Probe</span></div><div class="s leer"></div>
          <div class="z">5–6</div><div class="s leer"></div><div class="s"><b>Förderband</b><span>HAA</span></div><div class="s leer"></div><div class="s leer"></div><div class="s ogs"><b>OGS</b><span>Bewegung</span></div>
        </div><div class="abstand">${b.hinweis('Die Turnhalle ist wegen eines Wasserschadens bis Mittwoch gesperrt. Sportstunden wurden automatisch in den Mehrzweckraum verlegt.', 'info')}</div>`)}
        ${b.karte('Ausleihe', b.tab(['Was', 'Wer', 'Bis', ''], [
          ['Tablet-Koffer 2 (16)', '4b · NEU', 'heute', b.pille('zurück 12:35', 'info')],
          ['Experimentierkiste Strom', '4c · HOF', 'Fr', b.pille('ausgeliehen', 'tanne')],
          ['Klassensatz „Ben liebt Anna“', '4a · ORT', '30.03.', b.pille('ausgeliehen', 'tanne')],
          ['Kamera', 'Theater-AG', 'gestern', b.pille('überfällig', 'warn')],
        ]) + `<div class="abstand">${b.liste([b.zeile('<b>Sammlung Sachunterricht</b> · 214 Teile', b.pille('Prüfung Elektrogeräte fällig 04/27', 'warn'))])}</div>`)}
      </div>`,
  }));

  seite('m11', (z, b) => ({
    pfad: 'Organisation', titel: 'Gebäude und Mängel',
    unter: 'Mängel melden mit Foto, Hausmeister und Schulträger arbeiten in derselben Liste',
    aktionen: b.knopf('Prüffristen') + b.knopf('Mangel melden', 'haupt'),
    inhalt: `
      <div class="kanban">
        <div class="spalte"><h3>Gemeldet <span>3</span></h3>
          <div class="ticket"><b>Wasserhahn tropft</b>WC Mädchen 1. OG · Foto · Kinderparlament</div>
          <div class="ticket"><b>Lampe defekt</b>Raum 112 · Frau Hofmann</div>
          <div class="ticket"><b>Zaun locker</b>Schulhof hinten ${b.pille('Sicherheit', 'krit')}</div></div>
        <div class="spalte"><h3>Hausmeister <span>2</span></h3>
          <div class="ticket"><b>Tafel schief</b>Raum 104 · heute nachmittag</div>
          <div class="ticket"><b>Heizung laut</b>Raum 201 · Thermostat getauscht ${b.pille('Rückfrage', 'info')}</div></div>
        <div class="spalte"><h3>Beim Schulträger <span>2</span></h3>
          <div class="ticket" style="border-color:var(--sc-sonne)"><b>Wasserschaden Turnhalle</b>Gebäudemanagement Stadt · Handwerker Di 8:00 ${b.pille('Antwort da', 'sonne')}</div>
          <div class="ticket"><b>WLAN Neubau schwach</b>IT der Stadt · Messung geplant</div></div>
        <div class="spalte"><h3>Erledigt <span>48</span></h3>
          <div class="ticket"><b>Rauchmelder Mensa</b>geprüft und protokolliert</div>
          <div class="ticket"><b>Schaukel Kette</b>getauscht · Melder informiert</div></div>
      </div>
      <div class="raster r3 abstand">
        ${b.kpi('2,4 Tage', 'mittlere Bearbeitungszeit', '−1,1 Tage seit Start', 'gut')}
        ${b.kpi('12 / 12', 'Prüffristen eingehalten', 'Feuerlöscher, Spielgeräte, Elektro', 'gut')}
        ${b.kpi('1', 'Mangel mit Sicherheitsbezug', 'sofort an Hausmeister + Schulleitung', 'krit')}
      </div>`,
  }));

  seite('m15', (z, b) => {
    const schirm = (n, app, farbe, art = '') => `<div class="schirm ${art}"><div class="flaeche" style="${farbe ? 'background:' + farbe : ''}">${art === 'aus' ? '🔒' : art === 'wartet' ? '⏳' : ''}</div><b>${n}</b><small>${app}</small></div>`;
    const kachel = (n, art, app) => `<div class="kind ${art}"><div class="ini">${n.split(' ').map(x => x[0]).join('')}</div><div><b>${n}</b><small>${app}</small></div></div>`;
    if (z === 'teilen') return {
      pfad: 'Organisation › Geräte und Netz', titel: 'Bildschirme · 4b Sachunterricht',
      unter: '3. Stunde, 9:55–10:40 · 23 Tablets verbunden · endet automatisch mit der Stunde',
      aktionen: b.knopf('Meinen Bildschirm zeigen', 'haupt', '', 'Ihr Bildschirm wird auf 23 Tablets gezeigt') + b.knopf('Alle sperren') + b.knopf('Nur „Leseraum“ erlauben'),
      inhalt: `
        <div class="raster r21">
          ${b.karte('Bildschirme der Klasse', `<div class="schirme">
            ${schirm('Marie Klein', 'Leseraum', '#ddefe6')}${schirm('Finn Schulz', 'Leseraum', '#ddefe6')}${schirm('Lea Krüger', 'Rechenwerkstatt', '#fdf0d3', 'gewaehlt')}${schirm('Paul Wagner', 'Freigabe angefragt …', '', 'wartet')}
            ${schirm('Ida Brandt', 'Leseraum', '#ddefe6')}${schirm('Karim Haddad', 'Leseraum', '#ddefe6')}${schirm('Sofia Rossi', 'Kamera · Versuch', '#e2e8f6')}${schirm('Jonas Weber', 'eigenes iPad · nicht geteilt', '', 'aus')}
            ${schirm('Hannah Becker', 'Rechenwerkstatt', '#fdf0d3')}${schirm('Luis Fischer', 'Leseraum', '#ddefe6')}${schirm('Emma Nowak', 'Rechenwerkstatt', '#fdf0d3')}${schirm('Ben Adeyemi', 'Leseraum', '#ddefe6')}
          </div><div class="klein abstand">12 von 23 · Antippen öffnet den Bildschirm groß, „Für alle zeigen“ bringt ihn auf Smartboard und Tablets.</div>`)}
          <div>
            ${b.karte('Lea zeigt ihre Lösung', `<div style="aspect-ratio:4/3;border-radius:10px;background:var(--sc-salbei);display:grid;place-items:center;color:var(--sc-schiefer)">Rechenwerkstatt · Aufgabe 12</div><div class="abstand">${b.knopf('Für alle zeigen', 'haupt', '', 'Leas Bildschirm auf Smartboard und 22 Tablets') + ' ' + b.knopf('Beenden')}</div>`)}
            <div class="abstand">${b.ki('Vorschlag aus dem Klausurplan', '<p style="margin:0 0 8px">4. Stunde: Lernzielkontrolle Mathe. Prüfungsmodus für die 22 anwesenden Kinder starten, Finn mit 10 Minuten Zeitzugabe?</p>' + b.knopf('Starten', 'haupt', '', 'Prüfungsmodus auf 22 Tablets') + ' ' + b.knopf('Auswahl ändern') + ' ' + b.knopf('Nicht jetzt'))}</div>
            <div class="abstand">${b.hinweis('Auf jedem Tablet steht sichtbar „Bildschirm wird geteilt“. Es gibt keine Aufzeichnung. Private Geräte teilen nur mit Zustimmung des Kindes.', 'info')}</div>
          </div>
        </div>`,
    };
    return {
      pfad: 'Organisation', titel: 'Geräte und Netz',
      unter: 'Eine Geräteverwaltung für Android, iPadOS und Windows, ohne fremdes MDM',
      aktionen: b.knopf('Gerät aufnehmen') + b.knopf('Bildschirme der Stunde', 'haupt', '#/m15/teilen'),
      inhalt: `
        <div class="raster r4">${b.kpi('412', 'verwaltete Geräte', '3 Plattformen, eine Liste', '', true)}${b.kpi('98 %', 'mit aktueller Richtlinie', '8 Geräte ohne Kontakt > 7 Tage', 'gut')}${b.kpi('6', 'in Reparatur', '6 Ersatzgeräte ausgegeben')}${b.kpi('0', 'fehlende Nutzungsvereinbarungen', '', 'gut')}</div>
        <div class="raster r3 abstand">
          ${b.karte('Android', `${b.kpi('288', 'Tablets', 'Klassensätze und 1:1 ab Klasse 3')}<div class="klein abstand">Eingerichtet per QR-Code, Koffer-Geräte im Kiosk-Modus</div>`)}
          ${b.karte('iPadOS', `${b.kpi('96', 'iPads', 'Förderbereich, OGS, Lehrkräfte')}<div class="klein abstand">Automatische Registrierung, betreuter Modus, geteiltes iPad im Koffer</div>`)}
          ${b.karte('Windows', `${b.kpi('28', 'Laptops und PCs', 'Verwaltung, Lehrerzimmer, Smartboards')}<div class="klein abstand">Einrichtung beim ersten Start, Prüfungsmodus wie auf den Tablets</div>`)}
        </div>
        <div class="raster r21 abstand">
          ${b.karte('Geräte (Auszug)', b.tab(['Gerät', 'Plattform', 'Person, Ort', 'Modell', 'Stand'], [
            ['TAB-4B-07', 'Android', 'Lea Krüger (4b)', 'Schulgerät 1:1', b.pille('im Unterricht', 'gut')],
            ['IPAD-OGS-03', 'iPadOS', 'OGS Koffer 1', 'Schulgerät geteilt', b.pille('bereit', 'gut')],
            ['IPAD-J-WEBER', 'iPadOS', 'Jonas Weber (4b)', 'elternfinanziert', b.pille('Schulbereich', 'info')],
            ['NB-LZ-02', 'Windows', 'Lehrerzimmer', 'Schulgerät geteilt', b.pille('Update läuft', 'warn')],
            ['TAB-3A-12', 'Android', 'Mats Jansen (3a)', 'Schulgerät 1:1', b.pille('verloren gemeldet · gesperrt', 'krit')],
          ]))}
          ${b.karte('In der Stunde', b.liste([
            b.zeile('<b>Bildschirm teilen</b> in beide Richtungen', b.pille('Android · iPadOS · Windows', 'tanne')),
            b.zeile('<b>Apps freigeben oder sperren</b>, Fokus auf eine App', b.pille('alle', 'tanne')),
            b.zeile('<b>Prüfungsmodus</b> mit Zeitzugabe', b.pille('alle', 'tanne')),
            b.zeile('<b>Ende der Stunde</b> hebt alles automatisch auf', b.pille('alle', 'tanne')),
          ]) + `<div class="abstand">${b.knopf('Bildschirme der Stunde ansehen', 'haupt', '#/m15/teilen')}</div>`)}
        </div>`,
    };
  });

  seite('m16', (z, b) => ({
    pfad: 'Organisation', titel: 'Schulfinanzen',
    unter: 'Einsammeln ohne Bargeldtüten, Klassenkassen mit Kassenbuch, Auslagen per Handyfoto',
    aktionen: b.knopf('Auslage einreichen') + b.knopf('Neue Einsammlung', 'haupt'),
    inhalt: `
      <div class="raster r4">${b.kpi('8', 'laufende Einsammlungen')}${b.kpi('96 %', 'bezahlt', 'Überweisung mit QR-Code oder bar', 'gut', true)}${b.kpi('14', 'Kinder mit Bildung und Teilhabe', 'Abrechnung automatisch')}${b.kpi('3', 'Auslagen zu erstatten', 'Belege fotografiert')}</div>
      <div class="raster r21 abstand">
        ${b.karte('Einsammlungen', b.tab(['Wofür', 'Klassen', '#Betrag', 'Bezahlt', ''], [
          ['Klassenfahrt 4b', '4b', '189,00 €', b.balken(91), '21 / 23'],
          ['Theaterbesuch „Das Sams“', '2a–2d', '7,50 €', b.balken(98), '94 / 96'],
          ['Arbeitshefte Mathe', '1a–1d', '12,80 €', b.balken(85, 'sonne'), '82 / 96'],
          ['Schwimmbus', '3a–3d', '18,00 €', b.balken(72, 'sonne'), '69 / 96'],
        ]) + '<div class="klein abstand">Geschwisterermäßigung wird automatisch berechnet. Wer nicht zahlen kann, bekommt diskret Hilfe vom Förderverein.</div>')}
        ${b.karte('Auslage · Frau Ortmann', `<div class="raster r2"><div style="aspect-ratio:3/4;border-radius:8px;background:var(--sc-salbei);display:grid;place-items:center;color:var(--sc-schiefer);font-size:13px">🧾 Beleg</div><div>${b.liste([b.zeile('Bastelmaterial Ostern'), b.zeile('<b>23,40 €</b>'), b.zeile('Klassenkasse 2c')])}</div></div><div class="abstand">${b.knopf('Erstatten', 'haupt', '', 'Erstattung angewiesen, Bestätigung an Frau Ortmann')}</div>`)}
      </div>`,
  }));

  seite('m21', (z, b) => ({
    pfad: 'Organisation', titel: 'Akte und Archiv',
    unter: 'Jedes Dokument an seinem Platz, signiert, mit Aufbewahrungsfrist',
    aktionen: b.knopf('Löschliste prüfen') + b.knopf('Dokument ablegen', 'haupt'),
    inhalt: `
      <div class="raster r21">
        ${b.karte('Schülerakte Mia Hoffmann', b.tab(['Dokument', 'Datum', 'Signatur', 'Aufbewahren bis'], [
          ['Halbjahreszeugnis 2/1', '29.01.2027', b.pille('Schulsiegel ✓', 'gut'), '2037'],
          ['Elternbrief Schwimmen · Einverständnis', '09.03.2027', b.pille('Eltern bestätigt ✓', 'gut'), 'Ende Schuljahr'],
          ['Schuleingangsuntersuchung', '12.03.2025', b.pille('eingegangen', 'tanne'), 'Abgang + 5 J.'],
          ['Vereinbarung Wechselmodell', '01.08.2026', b.pille('beide Eltern ✓', 'gut'), 'Abgang + 5 J.'],
        ]))}
        ${b.karte('Prüfen ist einfach', `<div class="klein">Alles, was die Schule verlässt, ist digital signiert. Wer einen Brief oder ein Zeugnis bekommt, prüft die Echtheit per QR-Code.</div><div class="abstand">${b.liste([b.zeile('Löschfristen erreicht diesen Monat', b.pille('31 Dokumente', 'warn')), b.zeile('Abgabe an das Stadtarchiv', b.pille('angeboten', 'info'))])}</div>`)}
      </div>`,
  }));

  seite('m34', (z, b) => {
    const gelost = z === 'los';
    return {
      pfad: 'Organisation', titel: 'Schulanmeldung Klasse 1 · Schuljahr 2027/28',
      unter: 'Anmeldezeitraum beendet · Kapazität 4 Klassen à 28 = 112 Plätze',
      aktionen: gelost ? b.knopf('Bescheide signieren und senden', 'haupt', '', '131 Bescheide signiert und versendet') : b.knopf('Kriterien ansehen') + b.knopf('Losverfahren durchführen', 'haupt', '#/m34/los', 'Losverfahren protokolliert'),
      inhalt: `
        <div class="raster r4">${b.kpi('131', 'Anmeldungen')}${b.kpi('112', 'Plätze')}${b.kpi(gelost ? '112' : '101', gelost ? 'Zusagen' : 'sicher aufgenommen', gelost ? '19 auf der Nachrückliste' : 'Geschwister, Wohnort', 'gut', true)}${b.kpi(gelost ? '0' : '30', gelost ? 'offen' : 'für 11 Plätze im Los', '')}</div>
        <div class="raster r21 abstand">
          ${b.karte('Aufnahmekriterien (Beschluss der Schulkonferenz)', b.tab(['Stufe', 'Kriterium', '#Kinder', 'Ergebnis'], [
            ['1', 'Geschwisterkind an der Schule', '38', b.pille('aufgenommen', 'gut')],
            ['2', 'Wohnort im Schulbezirk Lindenhof, Weg unter 2 km', '63', b.pille('aufgenommen', 'gut')],
            ['3', 'weitere Kinder aus Lindenbrück', '30', gelost ? b.pille('11 gelost · 19 Nachrückliste', 'info') : b.pille('Losverfahren', 'warn')],
          ]) + '<div class="klein abstand">Kriterien nach Landesrecht und Schulbeschluss ⚑ · die Schulwegberechnung nutzt das Straßennetz</div>')}
          <div>
            ${gelost ? b.folge('Erledigt', b.pille('Los gezogen 15.03. 9:12, Zeugin Frau Peters', 'gut') + ' ' + b.pille('Protokoll signiert', 'gut') + ' ' + b.pille('Abgleich mit Nachbarschulen', 'gut')) : b.ki('Hinweis', '<p style="margin:0">Die Gesamtschule und die Grundschule Am Bach haben noch 14 freie Plätze. Familien auf der Nachrückliste können dort direkt ein Angebot bekommen.</p>')}
            <div class="abstand">${b.karte('Koordiniert mit dem Träger', '<div class="klein">Doppelanmeldungen an mehreren Schulen werden über das Trägerportal erkannt und aufgelöst, bevor Bescheide rausgehen.</div>' + `<div class="abstand">${b.link('Zum Trägerportal →', 'm18')}</div>`)}</div>
          </div>
        </div>`,
    };
  });

  seite('m17', (z, b) => ({
    pfad: 'Steuerung', titel: 'Statistik und Berichte',
    unter: 'Amtliche Statistik, Unterrichtsausfall und eigene Auswertungen aus denselben Daten',
    aktionen: b.knopf('Eigene Auswertung') + b.knopf('Bericht Februar freigeben', 'haupt', '', 'Bericht an das Schulamt übermittelt'),
    inhalt: `
      <div class="raster r4">${b.kpi('0,0 %', 'Unterrichtsausfall Februar', 'Klasse 1–4', 'gut', true)}${b.kpi('4,1 %', 'vertretener Unterricht')}${b.kpi('100 %', 'Stundentafel erfüllt', '', 'gut')}${b.kpi('fertig', 'Amtliche Schulstatistik', 'Plausibilität geprüft', 'gut')}</div>
      <div class="raster r21 abstand">
        ${b.karte('Vertretung und Ausfall nach Monat', b.diagramm({ achse: ['Sep', 'Okt', 'Nov', 'Dez', 'Jan', 'Feb'], max: 8, einheit: ' %', reihen: [{ farbe: '#1f5f45', werte: [3.2, 4.0, 5.8, 6.4, 4.9, 4.1] }, { farbe: '#c4473d', werte: [0.4, 0.2, 0.6, 0.3, 0, 0] }] }) + b.legende([['vertreten', '#1f5f45'], ['ausgefallen', '#c4473d']]))}
        ${b.karte('Berichte', b.liste([
          b.zeile('<b>Ausfallstatistik Februar</b> an das Schulamt', b.pille('wartet auf Freigabe', 'warn')),
          b.zeile('<b>Amtliche Schulstatistik</b> Oktober', b.pille('übermittelt', 'gut')),
          b.zeile('<b>OGS-Belegung</b> an den Träger', b.pille('monatlich automatisch', 'tanne')),
          b.zeile('<b>Fehlzeiten</b> je Klasse', b.pille('nur Schulleitung', 'info')),
        ]))}
      </div>`,
  }));

  seite('m29', (z, b) => ({
    pfad: 'Steuerung', titel: 'Qualität und Schulprogramm',
    unter: 'Ziele der Schule, Maßnahmen und woran man den Erfolg sieht',
    aktionen: b.knopf('Evaluation starten') + b.knopf('Ziel anlegen', 'haupt'),
    inhalt: `
      <div class="raster r3">
        ${b.karte('Ziel 1 · Lesen stärken', `${b.balken(70)}<div class="klein" style="margin-top:6px">Lesekompetenz Klasse 3: 70 % erreichen Standard (Ziel 75 %)</div><div class="abstand">${b.liste([b.zeile('Lesezeit täglich 15 min', b.pille('läuft', 'gut')), b.zeile('Lesepaten', b.pille('11 aktiv', 'gut'))])}</div>`)}
        ${b.karte('Ziel 2 · Bewegte Pause', `${b.balken(55, 'sonne')}<div class="klein" style="margin-top:6px">Wohlfühlen in der Pause: 64 % (Ziel 80 %)</div><div class="abstand">${b.liste([b.zeile('Spielgeräte-Ausleihe', b.pille('seit Februar', 'gut')), b.zeile('Aufsicht Hof hinten', b.pille('ab April', 'info'))])}</div>`)}
        ${b.karte('Ziel 3 · Digitale Bildung', `${b.balken(85)}<div class="klein" style="margin-top:6px">Medienpass: 85 % der 4. Klassen</div><div class="abstand">${b.liste([b.zeile('Fortbildung Kollegium', b.pille('erledigt', 'gut')), b.zeile('1:1-Tablets ab Klasse 3', b.pille('umgesetzt', 'gut'))])}</div>`)}
      </div>`,
  }));

  seite('m22', (z, b) => ({
    pfad: 'Steuerung', titel: 'KI-Assistenz',
    unter: 'Die KI schlägt vor und formuliert. Was erlaubt ist, prüft festes Regelwerk. Entscheiden tun Menschen.',
    aktionen: b.knopf('Protokoll der KI-Nutzung') + b.knopf('Neue Regel in Klartext', 'ki'),
    inhalt: `
      <div class="raster r2">
        ${b.karte('Regel in Klartext', `<div class="feld"><label>Sie schreiben</label><div class="eingabe">„Frau Wilke soll dienstags nicht vor der 3. Stunde eingesetzt werden, weil sie ihr Kind in die Kita bringt.“</div></div>
          <div class="abstand">${b.ki('Daraus wird', `<p style="margin:0 0 6px"><b>Wunsch</b> (Gewicht hoch): Lehrkraft WIL · Dienstag · Stunde 1–2 · nicht einsetzen</p>${b.pille('Stundenplan', 'ki')} ${b.pille('Vertretung', 'ki')}`)}</div>
          <div class="abstand">${b.knopf('Übernehmen', 'haupt', '', 'Regel übernommen und protokolliert')} ${b.knopf('Anpassen')}</div>`)}
        ${b.karte('Was die KI sieht', `<div class="feld"><label>An den KI-Dienst geht</label><div class="eingabe" style="font-family:var(--sc-schrift-mono);font-size:13px">„Lehrkraft L-17 soll Tag 2 nicht vor Stunde 3 eingesetzt werden.“</div></div>
          <div class="abstand">${b.hinweis('Namen, Gründe und Gesundheitsdaten verlassen die Schule nie. Die KI arbeitet nur mit Platzhaltern, oder mit einem Modell im Rechenzentrum des Trägers.', 'info')}</div>
          <div class="abstand">${b.liste([b.zeile('Vorschläge diesen Monat', '412'), b.zeile('übernommen', '87 %'), b.zeile('vom Regelwerk abgelehnt', '0 umgesetzt')])}</div>`)}
      </div>`,
  }));

  seite('m32', (z, b) => ({
    pfad: 'Steuerung', titel: 'Bedienhilfen und Lernprogramm',
    unter: 'Neue im Kollegium sind in einer Woche sicher, ohne Schulung im Saal',
    band: 'ÜBUNGSMODUS · Sie arbeiten mit Übungsdaten, nichts wird wirklich gesendet',
    aktionen: b.knopf('Übungsmodus beenden') + b.knopf('Tour starten', 'haupt'),
    inhalt: `
      <div class="raster r21">
        ${b.karte('Ihr Einarbeitungspfad · Lehrkraft', b.liste([
          b.zeile(`${b.punkt('gut')}<b>Mein Tag und Stundenplan</b>`, b.pille('erledigt', 'gut')),
          b.zeile(`${b.punkt('gut')}<b>Anwesenheit erfassen</b>`, b.pille('erledigt', 'gut')),
          b.zeile(`${b.punkt('warn')}<b>Elternbrief mit Rücklauf</b>`, b.pille('Tour läuft', 'sonne')),
          b.zeile(`${b.punkt('grau')}<b>Vertretung und Krankmeldung</b>`, b.pille('8 min', '')),
          b.zeile(`${b.punkt('grau')}<b>Zeugnisse schreiben</b>`, b.pille('vor Januar', '')),
        ]), '', 'ring')}
        ${b.karte('So hilft SchulPerfekt beim Arbeiten', b.liste([
          b.zeile('<b>„Was als Nächstes?“</b> nach jeder Aktion'),
          b.zeile('<b>Gesperrte Knöpfe erklären sich</b>: „Bitte zuerst …“'),
          b.zeile('<b>Kontexthilfe</b> an jedem Feld'),
          b.zeile('<b>Übungsmodus</b> mit echten Abläufen, ohne Folgen'),
        ]) + `<div class="abstand">${b.gesperrt('Zeugnisse drucken', 'Bitte zuerst alle Zeugnisse der Klasse fertigstellen (23 von 24).')}</div>`)}
      </div>
      <div class="tour" style="right:48px;bottom:48px"><div class="k">Tour · Schritt 3 von 6</div><p style="margin:8px 0 12px"><b>Elternbrief schreiben.</b> Wählen Sie die Klassen und eine Rückmeldung. Wer nicht antwortet, wird automatisch erinnert.</p>${b.knopf('Zurück')} ${b.knopf('Weiter', 'haupt', '#/m08')}</div>`,
  }));
})();
