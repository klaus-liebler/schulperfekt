/* Überblick, Kommunikation, Schulleben, Notfall */
(function () {
  const { seite } = Mock;

  seite('start', (z, b) => ({
    titel: 'Guten Morgen, Frau Berger',
    unter: 'Montag, 15. März 2027 · 7:12 Uhr · 384 Kinder, 16 Klassen, 31 Lehrkräfte, OGS mit 212 Plätzen',
    aktionen: b.knopf('Tagesbericht ansehen') + b.knopf('Lagebild', '', '#/lagebild') + b.knopf('Neue Nachricht', 'haupt', '#/m08'),
    inhalt: `
      <div class="raster r4">
        ${b.kpi('371 / 384', 'Kinder heute erwartet', '13 krank gemeldet, alle entschuldigt', 'gut')}
        ${b.kpi('2', 'Lehrkräfte fehlen', 'Vertretung für 7 Stunden vorgeschlagen', 'warn', true)}
        ${b.kpi('0', 'Stunden fallen aus', 'Regel „Klasse 1–4 ohne Ausfall“ erfüllt', 'gut')}
        ${b.kpi('94 %', 'Rücklauf Elternbrief Schwimmen', '6 Familien fehlen noch', '')}
      </div>
      <div class="raster r32 abstand">
        ${b.karte('Was als Nächstes?', b.liste([
          b.zeile(`${b.punkt('warn')}<div><b>Vertretung für heute freigeben</b><div class="klein">Frau Kramer krank, Herr Lüdtke auf Fortbildung · 7 Stunden · Vorschläge liegen bereit</div></div>`, b.knopf('Ansehen', 'haupt', '#/m04')),
          b.zeile(`${b.punkt('warn')}<div><b>Förderplan Elias Y. unterschreiben</b><div class="klein">Gespräch mit den Eltern war am Freitag · Klassenteam hat den Plan fertig</div></div>`, b.knopf('Öffnen', '', '#/m07')),
          b.zeile(`${b.punkt('info')}<div><b>Wasserschaden Turnhalle: Träger hat geantwortet</b><div class="klein">Handwerker kommt Dienstag 8 Uhr · Sportunterricht wird verlegt</div></div>`, b.knopf('Ansehen', '', '#/m11')),
          b.zeile(`${b.punkt('info')}<div><b>Anmeldungen Klasse 1: Losentscheid vorbereiten</b><div class="klein">131 Anmeldungen für 112 Plätze · Kriterien geprüft</div></div>`, b.knopf('Öffnen', '', '#/m34')),
          b.zeile(`${b.punkt('grau')}<div><b>Ausfallstatistik Februar an das Schulamt</b><div class="klein">Bericht ist fertig, wartet auf Ihre Freigabe</div></div>`, b.knopf('Prüfen', '', '#/m17')),
        ]), '<a href="#/m20">Alle Aufgaben</a>')}
        ${b.karte('Heute schon automatisch erledigt', `<div class="zeitachse">
          ${b.ereignis('6:41', '13 Krankmeldungen aus der Eltern-App ins Klassenbuch übernommen')}
          ${b.ereignis('6:52', 'Krankmeldung Frau Kramer · Vertretungsvorschlag erstellt')}
          ${b.ereignis('6:58', 'Mensa: 371 Essen bestellt, 13 abbestellt')}
          ${b.ereignis('7:00', 'Elternbrief „Schwimmen“: Erinnerung an 6 Familien, 2 davon auf Türkisch und Ukrainisch')}
          ${b.ereignis('7:05', 'Sprachagent: 4 Anrufe angenommen, 3 erledigt, 1 Rückruf an das Sekretariat')}
        </div><div class="klein">Jeder Schritt ist protokolliert und lässt sich zurücknehmen.</div>`, '<a href="#/m20">Protokoll</a>')}
      </div>
      <div class="raster r3 abstand">
        ${b.karte('Heute im Haus', b.liste([
          b.zeile('<b>8:00</b> Lesepaten in 1a und 1c', b.pille('3 Gäste angemeldet', 'info')),
          b.zeile('<b>9:45</b> Schulsozialarbeit · Gespräch 3b', b.pille('vertraulich', 'tanne')),
          b.zeile('<b>11:30</b> Feueralarmprobe', b.pille('angekündigt', 'sonne')),
          b.zeile('<b>14:00</b> OGS · 188 Kinder', b.pille('3 Abholänderungen', 'warn')),
          b.zeile('<b>16:00</b> Lehrerkonferenz', b.pille('Tagesordnung', 'tanne')),
        ]))}
        ${b.karte('Aufmerksamkeit für einzelne Kinder', b.liste([
          b.zeile('<b>Noah S. (3a)</b> 9 Fehltage in 6 Wochen', b.pille('Gespräch anbieten', 'warn')),
          b.zeile('<b>Aylin D. (1d)</b> Sprachförderung zeigt Wirkung', b.pille('Ziel erreicht', 'gut')),
          b.zeile('<b>Finn S. (4b)</b> Schwimmabzeichen fehlt noch', b.pille('Kurs Mittwoch', 'info')),
        ]) + '<div class="klein abstand">Hinweise erscheinen nur für Personen mit Zuständigkeit. Die Entscheidung trifft immer ein Mensch.</div>')}
        ${b.karte('Stimmung in der Schule', `<div class="raster r2"><div>${b.kpi('😊 78 %', 'Kinder fühlen sich wohl', 'Abfrage Klasse 3/4, März')}</div><div>${b.kpi('2', 'neue Meldungen', 'Kummerkasten, anonym')}</div></div><div class="abstand">${b.link('Zu Wohlbefinden →', 'm24')}</div>`)}
      </div>`,
  }));

  seite('uebersicht', (z, b) => ({
    titel: 'Alle Funktionen',
    unter: 'Der ganze Schulalltag in einer Anwendung, für Schule, Eltern, Kinder, Träger und Schulaufsicht',
    inhalt: Mock.NAV.map(g => `<h3 class="gruppentitel">${g.gruppe}</h3><div class="uebersicht">${g.punkte.filter(p => p[0] !== 'uebersicht' && p[0] !== 'start').map(([id, name, nr]) => `<a href="#/${id}"><span class="kachelsymbol">${b.symbol(id, 26)}</span><span><strong>${b.name(id, name)}</strong><small>${nr ? (window.MODULSYMBOLE[id] || {}).modul : 'eigene Sicht'}</small></span></a>`).join('')}</div>`).join(''),
  }));

  seite('m20', (z, b) => ({
    pfad: 'Überblick', titel: 'Aufgaben und Abläufe',
    unter: 'Wiederkehrendes läuft automatisch, Ausnahmen landen im richtigen Korb',
    aktionen: b.knopf('Ablauf anlegen') + b.knopf('Neue Aufgabe', 'haupt'),
    inhalt: `
      <div class="raster r4">${b.kpi('4', 'meine offenen Aufgaben', '1 heute fällig', 'warn', true)}${b.kpi('11', 'im Korb Sekretariat')}${b.kpi('146', 'diese Woche automatisch erledigt', 'alles protokolliert', 'gut')}${b.kpi('0', 'überfällig', 'Eskalation greift nach 2 Tagen', 'gut')}</div>
      <div class="raster r21 abstand">
        ${b.karte('Aufgabenkörbe', b.tab(['Aufgabe', 'Korb', 'Fällig', 'Zuständig', 'Stand'], [
          { markiert: true, zellen: ['<b>Vertretung 15.03. freigeben</b>', 'Schulleitung', 'heute 7:45', 'Berger', b.pille('bereit', 'warn')] },
          ['Förderplan Elias Y. unterschreiben', 'Schulleitung', 'heute', 'Berger', b.pille('bereit', 'warn')],
          ['Schülerausweise 1. Klassen drucken', 'Sekretariat', 'Mi', 'Peters', b.pille('in Arbeit', 'info')],
          ['Abholberechtigung Ben A. prüfen', 'OGS', 'heute', 'Celik', b.pille('neu', 'info')],
          ['Elternzeit Frau Wilke: Stundenplan anpassen', 'Stundenplanung', 'Fr', 'Neumann', b.pille('wartet auf Stundenplan', '')],
          ['Rücklauf Schwimmen: 6 Familien anrufen', 'Klassenleitungen', 'Do', 'Team 2b', b.pille('Erinnerung gesendet', 'gut')],
        ]))}
        ${b.karte('Abläufe, die für Sie laufen', b.liste([
          b.zeile('<b>Krankmeldung → Klassenbuch → Mensa abbestellen</b>', b.pille('täglich', 'tanne')),
          b.zeile('<b>Fehlzeiten ab 5 Tagen → Hinweis an Klassenleitung</b>', b.pille('laufend', 'tanne')),
          b.zeile('<b>Neue Familie → Konten, App-Einladung, Begrüßungsbrief</b>', b.pille('bei Aufnahme', 'tanne')),
          b.zeile('<b>Gerät gemeldet defekt → Ersatzgerät → Ticket Träger</b>', b.pille('bei Meldung', 'tanne')),
          b.zeile('<b>Prüffrist Feuerlöscher → Auftrag Hausmeister</b>', b.pille('jährlich', 'tanne')),
        ]) + `<div class="abstand">${b.hinweis('Jede Automatik schreibt ins Protokoll und lässt sich mit einem Klick zurücknehmen.', 'info')}</div>`)}
      </div>`,
  }));

  seite('m08', (z, b) => {
    const gesendet = z === 'gesendet';
    return {
      pfad: 'Kommunikation', titel: gesendet ? 'Elternbrief „Schwimmunterricht ab April“' : 'Elternbrief schreiben',
      unter: gesendet ? 'An Eltern der Klassen 3a–3d · 96 Familien · gesendet am 8. März, mit Schulsiegel signiert' : 'Klassen 3a–3d · Rückmeldung bis 19. März',
      aktionen: gesendet ? b.knopf('Erinnern') + b.knopf('Liste exportieren') : b.knopf('Vorschau') + b.knopf('Senden', 'haupt', '#/m08/gesendet', 'Brief an 96 Familien gesendet'),
      inhalt: gesendet ? `
        <div class="raster r4">${b.kpi('90 / 96', 'Rückmeldungen', '94 %', 'gut', true)}${b.kpi('31', 'in Familiensprache gelesen', '7 Sprachen')}${b.kpi('88', 'Einverständnis erteilt')}${b.kpi('2', 'mit Rückfrage', 'an Klassenleitung')}</div>
        <div class="raster r21 abstand">
          ${b.karte('Rücklauf nach Klassen', b.tab(['Klasse', 'Rücklauf', '', '#offen'], [
            ['3a', b.balken(100), '24 / 24', 0], ['3b', b.balken(96), '23 / 24', 1], ['3c', b.balken(88), '21 / 24', 3], ['3d', b.balken(92), '22 / 24', 2],
          ]) + `<div class="abstand">${b.folge('Folgeschritte', b.knopf('6 Familien erinnern (Push, Mail, Brief)', 'haupt', '', 'Erinnerung geplant') + b.knopf('Sprachagent rufen lassen') + b.knopf('Klassenleitungen informieren'))}</div>`)}
          ${b.karte('Sprachen', b.liste([
            b.zeile('Deutsch', '65'), b.zeile('Türkisch', '11'), b.zeile('Ukrainisch', '7'), b.zeile('Arabisch', '6'), b.zeile('Polnisch', '4'), b.zeile('Weitere', '3'),
          ]) + '<div class="klein abstand">Jede Nachricht kommt in der Sprache an, die die Familie eingestellt hat. Antworten werden für die Schule zurückübersetzt.</div>')}
        </div>` : `
        <div class="raster r21">
          ${b.karte('', `<div class="formular">
            ${b.feld('An', b.pille('Eltern 3a') + ' ' + b.pille('Eltern 3b') + ' ' + b.pille('Eltern 3c') + ' ' + b.pille('Eltern 3d'))}
            ${b.feld('Rückmeldung', 'Einverständnis + Frage „Kann Ihr Kind schwimmen?“ · bis 19.03.')}
            ${b.feld('Betreff', 'Schwimmunterricht ab April', true)}
            ${b.feld('Text', 'Liebe Eltern,<br><br>ab dem 12. April gehen die dritten Klassen jeden Dienstag ins Hallenbad Lindenbrück. Der Bus fährt um 8:10 Uhr an der Schule ab. Bitte geben Sie Ihrem Kind Badesachen und ein Handtuch mit …<br><br>Herzliche Grüße<br>Anna Berger', true)}
            ${b.feld('Anlage', '📎 Badeordnung.pdf · 📎 Einverständnis.pdf')}
            ${b.feld('Zustellung', 'App, sonst Mail, sonst Brief mit QR-Code')}
          </div>`)}
          <div>
            ${b.ki('Assistent', '<p style="margin:0 0 8px">Ich habe den Brief in <b>leichte Sprache</b> umformuliert und in 7 Familiensprachen übersetzt. Bitte prüfen Sie die Fassungen.</p>' + b.pille('Türkisch', 'ki') + ' ' + b.pille('Ukrainisch', 'ki') + ' ' + b.pille('Arabisch', 'ki') + ' ' + b.pille('+4', 'ki'))}
            <div class="abstand">${b.hinweis('Für Ben A. (3b) gilt eine <b>Auskunftssperre gegenüber dem Vater</b>. Der Brief geht nur an die Mutter.')}</div>
            <div class="abstand">${b.karte('Vorschau in der Eltern-App', '<div class="klein">Kommt als Karte mit „Einverstanden“ und „Rückfrage“. Wer nach 3 Tagen nicht reagiert, wird automatisch erinnert.</div>')}</div>
          </div>
        </div>`,
    };
  });

  seite('m09', (z, b) => ({
    pfad: 'Kommunikation', titel: 'Klassenfahrt 4b · Jugendherberge am See',
    unter: '7.–9. Juni 2027 · 24 Kinder · Begleitung: Frau Ortmann, Herr Neumann',
    aktionen: b.knopf('Packliste an Eltern') + b.knopf('Teilnehmerliste drucken') + b.knopf('Antrag genehmigen', 'haupt', '', 'Fahrt genehmigt'),
    inhalt: `
      <div class="raster r4">${b.kpi('23 / 24', 'Anmeldungen', '1 Rückfrage offen', 'gut', true)}${b.kpi('189 €', 'pro Kind', 'inkl. Bus und Programm')}${b.kpi('21 / 23', 'bezahlt', '2 mit Zuschuss')}${b.kpi('4', 'Hinweise für die Begleitung', 'Allergie, Medikament')}</div>
      <div class="raster r3 abstand">
        ${b.karte('Ablauf', `<div class="zeitachse">
          ${b.ereignis('12. Jan', 'Antrag gestellt, Kosten kalkuliert ✓')}
          ${b.ereignis('15. Jan', 'Genehmigt durch die Schulleitung ✓')}
          ${b.ereignis('18. Jan', 'Elternbrief mit Anmeldung und Zahlung ✓')}
          ${b.ereignis('1. Mär', 'Zuschüsse für 2 Kinder beantragt (Bildung und Teilhabe) ✓')}
          ${b.ereignis('1. Jun', 'Notfallliste und Medikamentenplan für die Begleitung')}
          ${b.ereignis('9. Jun', 'Rückkehr · Eltern bekommen Push „Bus 20 min vor Ankunft“')}
        </div>`)}
        ${b.karte('Für die Begleitung', b.liste([
          b.zeile('<b>Lena K.</b> Erdnussallergie, Notfallset', b.pille('wichtig', 'krit')),
          b.zeile('<b>Paul W.</b> Asthmaspray morgens', b.pille('Medikament', 'warn')),
          b.zeile('<b>Sofia R.</b> vegetarisch', b.pille('Küche informiert', 'gut')),
          b.zeile('<b>Jonas W.</b> darf nicht fotografiert werden', b.pille('Einwilligung', 'info')),
        ]) + '<div class="klein abstand">Offline auf dem Diensthandy verfügbar, nach der Fahrt automatisch gelöscht.</div>')}
        ${b.karte('Geld', b.tab(['Posten', '#Betrag'], [['Unterkunft', '2.784 €'], ['Bus', '980 €'], ['Programm', '432 €'], ['Zuschüsse', '−378 €'], ['<b>Eingegangen</b>', '<b>3.969 €</b>']]) + `<div class="abstand">${b.link('Zu den Schulfinanzen →', 'm16')}</div>`)}
      </div>`,
  }));

  seite('m31', (z, b) => ({
    pfad: 'Kommunikation', titel: 'Telefon und Sprachagent',
    unter: 'Der Sprachagent nimmt Anrufe an, wenn das Sekretariat besetzt ist. Er erledigt Standardanliegen und übergibt alles andere.',
    aktionen: b.knopf('Ansagen bearbeiten') + b.knopf('Rufumleitung: Sprachagent', 'haupt'),
    inhalt: `
      <div class="raster r4">${b.kpi('37', 'Anrufe heute', '')}${b.kpi('29', 'abschließend erledigt', '78 %', 'gut', true)}${b.kpi('6', 'Rückrufe für das Sekretariat', '')}${b.kpi('2', 'sofort durchgestellt', 'dringend erkannt', 'warn')}</div>
      <div class="raster r21 abstand">
        ${b.karte('Anrufe heute', b.tab(['Zeit', 'Anliegen', 'Sprache', 'Ergebnis'], [
          ['6:44', 'Krankmeldung Emma N. (2c)', 'Deutsch', b.pille('ins Klassenbuch', 'gut')],
          ['6:51', 'Krankmeldung Mats J. (1a)', 'Polnisch', b.pille('ins Klassenbuch', 'gut')],
          ['7:02', 'Frage: Wann ist der Elternsprechtag?', 'Deutsch', b.pille('beantwortet', 'gut')],
          { markiert: true, zellen: ['7:04', 'Kind kommt heute später (Arzttermin)', 'Türkisch', b.pille('Klassenleitung informiert', 'gut')] },
          ['7:08', 'Beschwerde Busverbindung', 'Deutsch', b.pille('Rückruf Sekretariat', 'warn')],
          ['7:10', 'Unfall auf dem Schulweg', 'Deutsch', b.pille('durchgestellt', 'krit')],
        ]))}
        ${b.karte('Gespräch 7:04 (Zusammenfassung)', `${b.ki('Zusammenfassung', '<p style="margin:0">Mutter von Aylin D. (1d) meldet: Aylin kommt heute um ca. 10 Uhr, Arzttermin. Rückfrage nicht nötig.</p>')}
          <div class="abstand klein">Anrufer per Rückrufnummer und Geburtsdatum des Kindes erkannt · Gespräch auf Türkisch geführt · Aufzeichnung nicht gespeichert, nur Zusammenfassung</div>
          <div class="abstand">${b.folge('Erledigt', b.pille('Klassenbuch: „verspätet, entschuldigt“', 'gut') + ' ' + b.pille('Mensa unverändert', 'tanne'))}</div>`)}
      </div>`,
  }));

  seite('m12', (z, b) => ({
    pfad: 'Schulleben', titel: 'Sicherheit und Notfall',
    unter: 'Notfallpläne, Übungen, Erste Hilfe und Unfallmeldungen an einem Ort',
    aktionen: b.knopf('Übung planen') + b.knopf('Lagebild öffnen', 'krit', '#/lagebild'),
    inhalt: `
      <div class="raster r4">${b.kpi('11:30', 'Feueralarmprobe heute', 'angekündigt an Kollegium', 'warn', true)}${b.kpi('12', 'Ersthelfer im Dienst', 'alle Schulungen gültig', 'gut')}${b.kpi('3', 'Unfallmeldungen im März', '1 an Unfallkasse gemeldet')}${b.kpi('2:41 min', 'letzte Räumung', 'Ziel unter 3 min', 'gut')}</div>
      <div class="raster r3 abstand">
        ${b.karte('Notfallpläne', b.liste([
          b.zeile('<b>Feueralarm / Räumung</b>', b.pille('geübt 15.03.', 'gut')),
          b.zeile('<b>Bedrohungslage</b>', b.pille('geübt 10/2026', 'gut')),
          b.zeile('<b>Unwetter</b>', b.pille('Plan aktuell', 'gut')),
          b.zeile('<b>Kind vermisst</b>', b.pille('Plan aktuell', 'gut')),
          b.zeile('<b>Medizinischer Notfall</b>', b.pille('Plan aktuell', 'gut')),
        ]))}
        ${b.karte('Unfall melden (Beispiel)', `<div class="formular">${b.feld('Kind', 'Luis F. (2a)')}${b.feld('Zeit, Ort', '15.03., 10:05 · Schulhof')}${b.feld('Was ist passiert?', 'Beim Fangen gestürzt, Schürfwunde am Knie, gekühlt und versorgt.', true)}${b.feld('Eltern informiert', '✓ 10:12 per App')}${b.feld('Unfallkasse', 'nicht nötig (kein Arztbesuch)')}</div>`)}
        ${b.karte('Im Ernstfall', '<div class="klein">Ein Knopf löst den Alarm aus. Alle Lehrkräfte melden auf dem Handy ihre Klasse: vollzählig, wer fehlt, wer verletzt ist. Die Schulleitung sieht das <b>Lagebild</b> in Echtzeit, auch ohne Strom über das Mobilnetz.</div><div class="abstand">' + b.knopf('Lagebild der Übung ansehen', 'haupt', '#/lagebild') + '</div>')}
      </div>`,
  }));

  seite('lagebild', (z, b) => {
    const r = (n, art, t) => `<div class="raum ${art}">${n}<small>${t}</small></div>`;
    return {
      klasse: 'nacht', band: 'ÜBUNG · Feueralarmprobe · alle Meldungen sind Teil der Übung',
      pfad: 'Sicherheit und Notfall', titel: 'Lagebild · Räumung 11:30',
      unter: 'Ausgelöst 11:30:04 · Sammelplatz Sportplatz · seit 2:41 min',
      aktionen: b.knopf('Durchsage') + b.knopf('Feuerwehr: Liste übergeben') + b.knopf('Übung beenden', 'haupt', '', 'Übung beendet, Bericht wird erstellt'),
      inhalt: `
        <div class="raster r4">${b.kpi('368', 'Kinder am Sammelplatz', 'von 371 anwesend', 'gut')}${b.kpi('3', 'noch nicht gemeldet', 'Klasse 3c, Toilette EG', 'warn')}${b.kpi('15 / 16', 'Klassen vollzählig gemeldet', '', 'gut')}${b.kpi('0', 'Verletzte', '', 'gut')}</div>
        <div class="raster r21 abstand">
          ${b.karte('Räume', `<div class="raeume">
            ${r('1a', 'ok', 'geräumt')}${r('1b', 'ok', 'geräumt')}${r('1c', 'ok', 'geräumt')}${r('1d', 'ok', 'geräumt')}${r('2a', 'ok', 'geräumt')}${r('2b', 'ok', 'geräumt')}${r('2c', 'ok', 'geräumt')}${r('2d', 'ok', 'geräumt')}
            ${r('3a', 'ok', 'geräumt')}${r('3b', 'ok', 'geräumt')}${r('3c', 'offen', '3 fehlen')}${r('3d', 'ok', 'geräumt')}${r('4a', 'ok', 'geräumt')}${r('4b', 'ok', 'geräumt')}${r('4c', 'ok', 'geräumt')}${r('4d', 'ok', 'geräumt')}
            ${r('WC EG', 'krit', 'nicht geprüft')}${r('Turnhalle', 'leer', 'gesperrt')}${r('Mensa', 'ok', 'geräumt')}${r('OGS 1', 'ok', 'geräumt')}${r('OGS 2', 'leer', 'leer')}${r('Bücherei', 'ok', 'geräumt')}${r('Verwaltung', 'ok', 'geräumt')}${r('Lehrerzimmer', 'ok', 'geräumt')}
          </div>${b.legende([['geräumt', '#1f4a31'], ['offen', '#5a4410'], ['nicht geprüft', '#5c1f1b'], ['leer, gesperrt', '#22302a']])}`)}
          ${b.karte('Meldungen', `<div class="zeitachse">
            ${b.ereignis('11:32:45', '<b>3c, Frau Wilke:</b> 21 von 24 da. Fehlen: Hannah B., Marie K., Luis F. (Toilette EG)')}
            ${b.ereignis('11:32:10', '<b>Hausmeister:</b> Turnhalle leer, abgeschlossen')}
            ${b.ereignis('11:31:58', '<b>OGS:</b> 14 Kinder Frühbetreuung am Sammelplatz')}
            ${b.ereignis('11:31:30', '<b>4b, Herr Neumann:</b> vollzählig (23)')}
            ${b.ereignis('11:30:04', 'Alarm ausgelöst von A. Berger')}
          </div>`)}
        </div>`,
    };
  });

  seite('m24', (z, b) => ({
    pfad: 'Schulleben', titel: 'Wohlbefinden und Beteiligung',
    unter: 'Kinder sagen, wie es ihnen geht. Sorgen kommen bei den richtigen Erwachsenen an.',
    aktionen: b.knopf('Abfrage starten') + b.knopf('Kinderparlament'),
    inhalt: `
      <div class="raster r4">${b.kpi('78 %', 'fühlen sich in der Schule wohl', '+6 seit November', 'gut', true)}${b.kpi('64 %', 'fühlen sich in der Pause sicher', '−4, Schulhof hinten', 'warn')}${b.kpi('2', 'neue Meldungen Kummerkasten', 'an Schulsozialarbeit')}${b.kpi('5', 'Vorschläge Kinderparlament', '2 umgesetzt')}</div>
      <div class="raster r21 abstand">
        ${b.karte('Stimmungsabfrage Klassen 3 und 4 · März', b.diagramm({ achse: ['im Unterricht', 'in der Pause', 'auf dem Schulweg', 'in der OGS', 'mit Freunden'], max: 100, einheit: ' %', reihen: [{ farbe: '#1f5f45', werte: [82, 64, 88, 79, 91] }, { farbe: '#f2b33d', werte: [77, 68, 86, 74, 90], gestrichelt: true }] }) + b.legende([['März 2027', '#1f5f45'], ['November 2026', '#f2b33d']]) + '<div class="klein">Anonym ab 5 Antworten pro Gruppe. Einzelne Kinder sind nicht erkennbar.</div>')}
        ${b.karte('Daraus geworden', b.liste([
          b.zeile('<b>Schulhof hinten:</b> zusätzliche Pausenaufsicht ab April', b.pille('beschlossen', 'gut')),
          b.zeile('<b>Ruheraum in der Pause</b> (Vorschlag 4a)', b.pille('wird umgesetzt', 'gut')),
          b.zeile('<b>Mehr Bälle</b> (Vorschlag 2c)', b.pille('Förderverein fragt', 'info')),
        ]) + `<div class="abstand">${b.hinweis('Kummerkasten: Meldungen sieht nur die Schulsozialarbeit. Bei Hinweisen auf Kindeswohlgefährdung führt SchulPerfekt durch das festgelegte Verfahren.', 'info')}</div>`)}
      </div>`,
  }));

  seite('m25', (z, b) => ({
    pfad: 'Schulleben', titel: 'Campus und Mensa',
    unter: 'Essen, Besuch, Abholung und Zutritt, abgestimmt mit Klassenbuch und OGS',
    aktionen: b.knopf('Speiseplan') + b.knopf('Besuch anmelden', 'haupt'),
    inhalt: `
      <div class="raster r4">${b.kpi('371', 'Essen heute', '13 automatisch abbestellt', 'gut', true)}${b.kpi('27', 'mit Allergie oder Diät', 'Küche hat Liste')}${b.kpi('3', 'Gäste angemeldet', 'Lesepaten')}${b.kpi('3', 'Abholänderungen heute', 'OGS informiert')}</div>
      <div class="raster r3 abstand">
        ${b.karte('Speiseplan Montag', b.liste([
          b.zeile('<b>Gemüselasagne</b>, Salat', b.pille('vegetarisch', 'gut') + b.pille('A, G', '')),
          b.zeile('<b>Hähnchen</b> mit Reis', b.pille('halal', 'info') + b.pille('–', '')),
          b.zeile('<b>Obst</b> · Apfel, Banane', b.pille('Schulobst', 'tanne')),
        ]) + '<div class="klein abstand">Allergene nach Kennzeichnung der Küche. Kinder mit Allergie bekommen das passende Essen automatisch zugeordnet.</div>')}
        ${b.karte('Besuch heute', b.tab(['Zeit', 'Wer', 'Zu', 'Stand'], [['8:00', 'Lesepatin H. Vogt', '1a', b.pille('angemeldet', 'gut')], ['8:00', 'Lesepate K. Ruf', '1c', b.pille('angemeldet', 'gut')], ['10:30', 'Fotograf Klassenfotos', 'Aula', b.pille('Ausweis prüfen', 'warn')]]))}
        ${b.karte('Abholung OGS', b.liste([
          b.zeile('<b>Ben A. (3b)</b> heute Oma Frau Adeyemi', b.pille('berechtigt', 'gut')),
          b.zeile('<b>Mia H. (2b)</b> Papa-Woche: Abholung durch Vater', b.pille('Wechselmodell', 'info')),
          b.zeile('<b>Paul W. (4a)</b> geht 14:30 allein', b.pille('Eltern erlaubt', 'gut')),
        ]))}
      </div>`,
  }));

  seite('m33', (z, b) => ({
    pfad: 'Kommunikation', titel: 'Mitwirkung und Wahlen',
    unter: 'Pflegschaften, Schulkonferenz und Beschlüsse, digital und nachvollziehbar',
    aktionen: b.knopf('Sitzung einladen') + b.knopf('Wahl anlegen', 'haupt'),
    inhalt: `
      <div class="raster r4">${b.kpi('16 / 16', 'Klassenpflegschaften besetzt', '', 'gut', true)}${b.kpi('68 %', 'Wahlbeteiligung online', 'Vorjahr auf Papier 31 %', 'gut')}${b.kpi('21.04.', 'nächste Schulkonferenz')}${b.kpi('4', 'offene Beschlüsse', 'Umsetzung verfolgt')}</div>
      <div class="raster r2 abstand">
        ${b.karte('Wahl Klassenpflegschaft 1c · Ergebnis', b.tab(['Kandidatur', '#Stimmen', ''], [['Frau Demir', 14, b.pille('Vorsitz', 'gut')], ['Herr Lehmann', 9, b.pille('Stellvertretung', 'gut')], ['Enthaltungen', 2, '']]) + '<div class="klein abstand">Geheime Wahl in der App, je Kind zwei Stimmen (Eltern). Ergebnis automatisch protokolliert, Niederschrift erstellt.</div>')}
        ${b.karte('Schulkonferenz · Beschlüsse', b.liste([
          b.zeile('<b>Handyregel für die OGS</b>', b.pille('beschlossen 02/27', 'gut')),
          b.zeile('<b>Schulfest am 26. Juni</b>', b.pille('in Planung', 'info')),
          b.zeile('<b>Bewegliche Ferientage 2027/28</b>', b.pille('Abstimmung offen', 'warn')),
          b.zeile('<b>Kinderparlament: Ruheraum</b>', b.pille('angenommen', 'gut')),
        ]))}
      </div>`,
  }));

  seite('m23', (z, b) => ({
    pfad: 'Kommunikation', titel: 'Gemeinschaft',
    unter: 'Förderverein, Ehrenamt, Fotos mit Einwilligung, Fundbüro',
    aktionen: b.knopf('Helfer suchen') + b.knopf('Fotos hochladen', 'haupt'),
    inhalt: `
      <div class="raster r3">
        ${b.karte('Schulfest 26. Juni · Helferliste', b.tab(['Stand', 'Zeit', '#Plätze', ''], [['Waffeln', '14–16', '3 / 4', b.pille('1 fehlt', 'warn')], ['Spielstraße', '14–17', '6 / 6', b.pille('voll', 'gut')], ['Kuchenbuffet', '13–17', '8 / 8', b.pille('voll', 'gut')], ['Abbau', '17–18', '2 / 6', b.pille('4 fehlen', 'warn')]]))}
        ${b.karte('Fotos Karneval', `<div class="raster r3">${['#ddefe6', '#fdf0d3', '#e2e8f6', '#ebf1ec', '#fbe3e0', '#ddefe6'].map(f => `<div style="aspect-ratio:4/3;border-radius:8px;background:${f}"></div>`).join('')}</div><div class="klein abstand">47 Fotos · 3 Kinder ohne Foto-Einwilligung automatisch erkannt und unkenntlich gemacht. Freigabe für die Eltern der Klasse.</div>`)}
        ${b.karte('Förderverein', `${b.kpi('186', 'Mitglieder', '+12 seit Schuljahresbeginn', 'gut')}<div class="abstand">${b.liste([b.zeile('Neue Bälle für den Schulhof', b.pille('bewilligt 240 €', 'gut')), b.zeile('Zuschuss Klassenfahrt', b.pille('2 Anträge', 'info'))])}</div>`)}
      </div>
      <div class="abstand">${b.karte('Fundbüro', b.liste([b.zeile('<b>Blaue Trinkflasche</b> mit Namen „Finn“', b.pille('Eltern benachrichtigt', 'gut')), b.zeile('<b>Turnbeutel grün</b>, Klasse 2', b.pille('in der App sichtbar', 'info')), b.zeile('<b>Mütze rot</b>', b.pille('seit 6 Wochen · Spende am 31.03.', ''))]))}</div>`,
  }));

  seite('m30', (z, b) => ({
    pfad: 'Kommunikation', titel: 'Öffentlichkeit',
    unter: 'Website, Termine und Anmeldung für Veranstaltungen aus denselben Daten',
    aktionen: b.knopf('Website ansehen') + b.knopf('Beitrag schreiben', 'haupt'),
    inhalt: `
      <div class="raster r21">
        ${b.karte('Infoabend für neue Eltern · 3. Februar', `<div class="raster r3">${b.kpi('142', 'Anmeldungen')}${b.kpi('118', 'erschienen', 'Einlass per QR-Code', 'gut')}${b.kpi('97', 'danach angemeldet', 'für Klasse 1', 'gut')}</div><div class="klein abstand">Einladung auf der Website, Anmeldung ohne Konto, Erinnerung am Vortag, Präsentation danach als Download.</div>`)}
        ${b.karte('Auf der Website', b.liste([b.zeile('<b>Termine</b> aus dem Schulkalender', b.pille('automatisch', 'tanne')), b.zeile('<b>Vertretungsplan</b> für Eltern', b.pille('nur in der App', '')), b.zeile('<b>Beitrag:</b> Projektwoche „Wasser“', b.pille('veröffentlicht', 'gut')), b.zeile('<b>Barrierefreiheit</b> geprüft', b.pille('ohne Befund', 'gut'))]))}
      </div>`,
  }));
})();
