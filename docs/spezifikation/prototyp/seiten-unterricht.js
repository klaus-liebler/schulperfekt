/* Unterricht und Menschen */
(function () {
  const { seite } = Mock;
  const plan = (b, zellen) => {
    const tage = ['Mo', 'Di', 'Mi', 'Do', 'Fr'];
    const zeiten = ['1 · 8:00', '2 · 8:50', '3 · 9:55', '4 · 10:45', '5 · 11:50', '6 · 12:35'];
    let s = '<div class="plan"><div></div>' + tage.map(t => `<div class="k">${t}</div>`).join('');
    zeiten.forEach((z, i) => {
      s += `<div class="z">${z}</div>`;
      tage.forEach((t, j) => {
        const c = zellen[i] && zellen[i][j];
        if (!c) { s += '<div class="s leer"></div>'; return; }
        const [fach, info, art] = c.split('|');
        s += `<div class="s ${art || ''}"><b>${fach}</b><span>${info || ''}</span></div>`;
      });
    });
    return s + '</div>';
  };

  seite('m03', (z, b) => ({
    pfad: 'Unterricht', titel: 'Stundenplan 2b',
    unter: 'Klassenleitung im Team: Frau Kramer und Herr Neumann · Raum 104 · gültig ab 1. März',
    aktionen: b.knopf('Klasse wechseln') + b.knopf('Lehrkraft, Raum') + b.knopf('Optimieren', 'ki', '', 'Optimierer rechnet, 3 Varianten'),
    inhalt: `
      <div class="raster r21">
        ${b.karte('', plan(b, [
          ['Deutsch|KRA · 104', 'Mathe|NEU · 104', 'Deutsch|KRA · 104', 'Sport|ORT · Halle', 'Mathe|NEU · 104'],
          ['Deutsch|KRA · 104', 'Mathe|NEU · 104', 'Sachunterricht|KRA · 104', 'Sport|ORT · Halle', 'Deutsch|KRA · 104'],
          ['Mathe|NEU · 104', 'Englisch|LUE · 104', 'Mathe|NEU · 104', 'Deutsch|KRA · 104', 'Musik|BRA · Musik'],
          ['Sachunterricht|KRA · 104', 'Deutsch|KRA · 104', 'Kunst|WIL · Kunst', 'Mathe|NEU · 104', 'Religion|SCH · 104'],
          ['Förderband|Team · 104', 'Religion|SCH · 104', 'Kunst|WIL · Kunst', 'Englisch|LUE · 104', 'Klassenrat|KRA · 104'],
          ['OGS|ab 12:35|ogs', 'OGS|ab 12:35|ogs', 'OGS|ab 12:35|ogs', 'OGS|ab 12:35|ogs', 'OGS|ab 12:35|ogs'],
        ]))}
        <div>
          ${b.ki('Optimierer · Variante B', '<p style="margin:0 0 8px">Mathe und Deutsch liegen jetzt immer in den ersten vier Stunden, Sport nicht direkt nach dem Essen. <b>Alle Pflichtregeln erfüllt.</b></p>' + b.pille('Doppelstunden Kunst', 'ki') + ' ' + b.pille('Hallenzeiten', 'ki') + ' ' + b.pille('Teilzeitwünsche 9 / 9', 'ki'))}
          <div class="abstand">${b.karte('Geprüft', b.liste([
            b.zeile('Stundentafel NRW Klasse 2', b.pille('erfüllt', 'gut')),
            b.zeile('Lehrbefähigungen', b.pille('erfüllt', 'gut')),
            b.zeile('Raumkonflikte', b.pille('keine', 'gut')),
            b.zeile('Hohlstunden Lehrkräfte', b.pille('3 (vorher 11)', 'gut')),
          ]))}</div>
          <div class="abstand">${b.folge('Folgeschritte', b.knopf('Variante B übernehmen', 'haupt', '', 'Stundenplan ab 22.03. veröffentlicht') + b.knopf('Vergleichen'))}</div>
        </div>
      </div>`,
  }));

  seite('m04', (z, b) => {
    const frei = z === 'frei';
    return {
      pfad: 'Unterricht', titel: 'Vertretung · Montag, 15. März',
      unter: frei ? 'Freigegeben um 7:16 · Kollegium, Klassen und Eltern sind informiert' : 'Frau Kramer (krank, gemeldet 6:52) · Herr Lüdtke (Fortbildung) · 7 Stunden betroffen',
      aktionen: frei ? b.knopf('Vertretungsplan drucken') + b.knopf('Zurück zum Schultag', 'haupt', '#/start') : b.knopf('Abwesenheit eintragen') + b.knopf('Alle freigeben', 'haupt', '#/m04/frei', 'Vertretung freigegeben und alle informiert'),
      inhalt: `
        <div class="raster r4">${b.kpi('7', 'Stunden betroffen')}${b.kpi('7', 'mit Vorschlag', 'alle Pflichtregeln erfüllt', 'gut', true)}${b.kpi('0', 'Ausfall', 'Regel „Klasse 1–4: kein Entfall“', 'gut')}${b.kpi('2', 'Mehrarbeitsstunden', 'fair verteilt, Saldo im Blick')}</div>
        <div class="raster r21 abstand">
          ${b.karte('Vorschläge', b.tab(['Std.', 'Klasse', 'Fach', 'Statt', 'Vorschlag', 'Warum', ''], [
            { markiert: !frei, zellen: ['1', '<b>2b</b>', 'Deutsch', 'KRA', '<b>NEU</b>', 'Teamklassenleitung, frei', frei ? b.pille('informiert', 'gut') : b.pille('Pflicht ✓', 'gut')] },
            ['2', '<b>2b</b>', 'Deutsch', 'KRA', '<b>NEU</b>', 'Teamklassenleitung, Doppelstunde', frei ? b.pille('informiert', 'gut') : b.pille('Pflicht ✓', 'gut')],
            ['3', '<b>2b</b>', 'Mathe', 'NEU', '<b>NEU</b>', 'unverändert', b.pille('–', '')],
            ['3', '<b>4c</b>', 'Englisch', 'LUE', '<b>HOF</b>', 'Englisch, Präsenzzeit', frei ? b.pille('informiert', 'gut') : b.pille('Pflicht ✓', 'gut')],
            ['4', '<b>2b</b>', 'Sachunt.', 'KRA', '<b>WIL</b>', 'kennt die Klasse (Kunst)', frei ? b.pille('informiert', 'gut') : b.pille('Mehrarbeit', 'warn')],
            ['5', '<b>4a</b>', 'Englisch', 'LUE', '<b>4a + 4b</b>', 'Zusammenlegung, Halle frei', frei ? b.pille('informiert', 'gut') : b.pille('Alternative', 'info')],
            ['5', '<b>2b</b>', 'Förderband', 'KRA', '<b>OGS-Team</b>', 'Lernzeit mit Fachkraft', frei ? b.pille('informiert', 'gut') : b.pille('Pflicht ✓', 'gut')],
          ]))}
          <div>
            ${frei ? b.folge('Erledigt', b.pille('Vertretungsplan Lehrkräfte-App', 'gut') + ' ' + b.pille('Info an 24 Familien 2b', 'gut') + ' ' + b.pille('Infobildschirm Eingang', 'gut') + ' ' + b.pille('Klassenbuch vorbereitet', 'gut')) :
              b.ki('Begründung 1. Stunde 2b', '<p style="margin:0 0 6px">Herr Neumann leitet die 2b gemeinsam mit Frau Kramer und hat in der 1. Stunde frei. Die Kinder behalten eine vertraute Bezugsperson.</p><div class="klein">Alternativen: Frau Hofmann (Präsenz, kennt die Klasse nicht) · Zusammenlegung mit 2a</div>')}
            <div class="abstand">${b.karte('Regeln der Schule (in Klartext)', b.liste([
              b.zeile('„In Klasse 1 bis 4 fällt kein Unterricht aus.“', b.pille('hart', 'krit')),
              b.zeile('„Möglichst jemand, den die Kinder kennen.“', b.pille('Wunsch', 'info')),
              b.zeile('„Mehrarbeit gleichmäßig im Kollegium.“', b.pille('Wunsch', 'info')),
            ]) + '<div class="klein abstand">Ob ein Vorschlag erlaubt ist, prüft immer festes Regelwerk. Die KI hilft nur beim Formulieren.</div>')}</div>
          </div>
        </div>`,
    };
  });

  seite('m05', (z, b) => {
    const k = (n, art, info) => `<div class="kind ${art}"><div class="ini">${n.split(' ').map(x => x[0]).join('')}</div><div><b>${n}</b><small>${info}</small></div></div>`;
    return {
      pfad: 'Unterricht', titel: 'Klassenbuch 2b · Montag, 1. Stunde',
      unter: 'Deutsch · Vertretung durch Herrn Neumann · 22 da, 2 entschuldigt',
      aktionen: b.knopf('Wochenansicht') + b.knopf('Anwesenheit speichern', 'haupt', '', 'Anwesenheit gespeichert'),
      inhalt: `
        <div class="raster r21">
          ${b.karte('Anwesenheit', `<div class="anw">
            ${k('Mia Hoffmann', 'da', 'da')}${k('Elias Yılmaz', 'da', 'da')}${k('Emma Nowak', 'da', 'da · trotz Krankmeldung')}${k('Ben Adeyemi', 'da', 'da')}
            ${k('Sofia Rossi', 'da', 'da')}${k('Paul Wagner', 'da', 'da')}${k('Hannah Becker', 'da', 'da')}${k('Luis Fischer', 'da', 'da')}
            ${k('Aylin Kaya', 'ent', 'Arzt, kommt 10 Uhr')}${k('Jonas Weber', 'da', 'da')}${k('Marie Klein', 'da', 'da')}${k('Finn Schulz', 'da', 'da')}
            ${k('Lea Krüger', 'da', 'da')}${k('Mats Jansen', 'da', 'da')}${k('Ida Brandt', 'da', 'da')}${k('Karim Haddad', 'fehlt', 'nicht gemeldet')}
          </div><div class="klein abstand">+ 8 weitere · Antippen wechselt da → fehlt → verspätet</div>`)}
          <div>
            ${b.hinweis('<b>Emma N.</b> ist krank gemeldet, kam aber um 8:10 doch. Sie ist als anwesend erfasst; Eltern und Sekretariat sind informiert, die Mensa bestellt nach. Was Sie vor Ort sehen, gilt.', 'info')}
            <div class="abstand"></div>
            ${b.hinweis('<b>Karim H.</b> fehlt ohne Meldung. Um 8:20 geht automatisch eine Nachricht an die Eltern, bei keiner Antwort bis 9:00 ruft das Sekretariat an.')}
            <div class="abstand">${b.karte('Stundeninhalt', `<div class="formular">${b.feld('Thema', 'Lesen: „Der kleine Drache“, Kapitel 4', true)}${b.feld('Hausaufgabe', 'Arbeitsheft S. 32')}${b.feld('Für die Kinder sichtbar', 'in der Lernplattform')}</div>`)}</div>
            <div class="abstand">${b.karte('Beobachtung (nur Klassenteam)', '<div class="klein">Ben hat heute zum ersten Mal vorgelesen. 👍</div>')}</div>
          </div>
        </div>`,
    };
  });

  seite('m06', (z, b) => ({
    pfad: 'Unterricht', titel: 'Zeugnisse Halbjahr · Klasse 3a',
    unter: 'Berichtszeugnisse mit Kompetenzraster · Zeugniskonferenz am 22. Januar · 23 von 24 fertig',
    aktionen: b.knopf('Vorschau Druck') + b.knopf('Zur Konferenz freigeben', 'haupt', '', 'Zeugnisse zur Konferenz freigegeben'),
    inhalt: `
      <div class="raster r12">
        ${b.karte('Stand', b.liste([
          b.zeile('<b>Hannah B.</b>', b.pille('fertig', 'gut')), b.zeile('<b>Luis F.</b>', b.pille('fertig', 'gut')),
          b.zeile('<b>Marie K.</b>', b.pille('fertig', 'gut')), b.zeile('<b>Noah S.</b>', b.pille('Sport fehlt', 'warn')),
          b.zeile('<b>Lea K.</b>', b.pille('fertig', 'gut')), b.zeile('<b>Finn S.</b>', b.pille('fertig', 'gut')),
        ]) + '<div class="klein">+ 18 weitere fertig</div>')}
        ${b.karte('Lea Krüger · Deutsch', `${b.tab(['Kompetenz', 'beginnend', 'teilweise', 'sicher', 'darüber'], [
          ['Liest altersgemäße Texte flüssig', '', '', '●', ''],
          ['Versteht Gelesenes und gibt es wieder', '', '', '', '●'],
          ['Schreibt eigene Texte verständlich', '', '●', '', ''],
          ['Wendet Rechtschreibstrategien an', '', '●', '', ''],
        ])}
          <div class="abstand">${b.ki('Formulierungshilfe (aus Beobachtungen des Halbjahres)', '<p style="margin:0">„Lea liest sicher und mit Freude. Sie erzählt Geschichten lebendig nach und bringt eigene Ideen ein. Beim Schreiben eigener Texte achtet sie zunehmend auf die Rechtschreibung …“</p><div class="klein" style="margin-top:6px">Vorschlag. Die Lehrkraft entscheidet und unterschreibt.</div>')}</div>`)}
      </div>`,
  }));

  seite('m07', (z, b) => ({
    pfad: 'Unterricht', titel: 'Förderplan Elias Yılmaz (2b)',
    unter: 'Schwerpunkt Lesen und Konzentration · Klassenteam, Sonderpädagogin Frau Haas, Eltern · Fortschreibung März',
    aktionen: b.knopf('Gesprächsnotiz') + b.knopf('Unterschreiben', 'haupt', '', 'Signiert mit Ihrem Zertifikat'),
    inhalt: `
      <div class="raster r21">
        ${b.karte('Ziele', b.tab(['Ziel', 'Maßnahme', 'Wer', 'Stand'], [
          ['Liest 60 Wörter pro Minute', 'Lesetraining 3× pro Woche, Lesepate', 'Haas, Lesepatin', b.pille('48 → 57', 'gut')],
          ['Arbeitet 15 Minuten selbstständig', 'Arbeitsplan mit Häkchen, Pausenkarte', 'Klassenteam', b.pille('meist erreicht', 'gut')],
          ['Bittet um Hilfe, wenn er nicht weiterkommt', 'Hilfekarte, Lob', 'alle', b.pille('in Arbeit', 'info')],
        ]) + `<div class="abstand">${b.diagramm({ hoehe: 170, achse: ['Okt', 'Nov', 'Dez', 'Jan', 'Feb', 'Mär'], max: 70, reihen: [{ art: 'linie', farbe: '#1f5f45', werte: [38, 41, 44, 48, 53, 57] }, { art: 'linie', farbe: '#f2b33d', werte: [60, 60, 60, 60, 60, 60], gestrichelt: true }] })}${b.legende([['Wörter pro Minute', '#1f5f45'], ['Ziel', '#f2b33d']])}</div>`)}
        <div>
          ${b.karte('Beteiligte', b.liste([
            b.zeile('Eltern (beide sorgeberechtigt)', b.pille('Gespräch 12.03. ✓', 'gut')),
            b.zeile('Frau Haas, Sonderpädagogik', b.pille('Plan erstellt', 'gut')),
            b.zeile('OGS, Frau Celik', b.pille('Lernzeit abgestimmt', 'gut')),
            b.zeile('Schulleitung', b.pille('Unterschrift offen', 'warn')),
          ]))}
          <div class="abstand">${b.hinweis('Förderpläne sehen nur Personen, die mit Elias arbeiten. Jeder Zugriff wird protokolliert.', 'info')}</div>
        </div>
      </div>`,
  }));

  seite('m14', (z, b) => ({
    pfad: 'Unterricht', titel: 'Kursraum 4b · Sachunterricht „Wasser“',
    unter: 'Aufgaben, Dateien und Lern-Apps für die Klasse · Kinder arbeiten im Browser oder auf dem Tablet',
    aktionen: b.knopf('Datei hochladen') + b.knopf('Aufgabe stellen', 'haupt'),
    inhalt: `
      <div class="raster r21">
        ${b.karte('Aufgaben', b.tab(['Aufgabe', 'Bis', 'Abgegeben', ''], [
          ['Versuch: Was schwimmt, was sinkt? (Foto + Satz)', 'Mi', '19 / 23', b.pille('4 offen', 'warn')],
          ['Wasserkreislauf beschriften', 'Fr', '7 / 23', b.pille('läuft', 'info')],
          ['Hörbuch „Die kleine Wolke“', '–', '23 / 23', b.pille('fertig', 'gut')],
        ]) + `<div class="abstand">${b.ki('Rückmeldehilfe', '<p style="margin:0">19 Abgaben gesichtet: 15 haben „Holz schwimmt, Stein sinkt“ richtig erklärt, 4 vermuten „schwer sinkt immer“. Vorschlag: kurzer Versuch mit Apfel und Münze in der nächsten Stunde.</p>')}</div>`)}
        ${b.karte('Lern-Apps der Klasse', b.liste([
          b.zeile('<b>Leseraum</b> · Lesetraining', b.pille('auf allen Tablets', 'tanne')),
          b.zeile('<b>Rechenwerkstatt</b> · Mathe 1–4', b.pille('auf allen Tablets', 'tanne')),
          b.zeile('<b>Trickfilm-Studio</b>', b.pille('nur Projektwoche', 'info')),
          b.zeile('<b>Kinder-Suchmaschine</b>', b.pille('Browser', 'tanne')),
        ]) + '<div class="klein abstand">Apps aus dem geprüften Katalog des Trägers. Freigabe mit einem Klick, Verteilung auf die Tablets automatisch.</div>')}
      </div>`,
  }));

  seite('m26', (z, b) => ({
    pfad: 'Unterricht', titel: 'Portfolio Marie Klein (3c)',
    unter: 'Was Marie kann, was sie stolz macht und woran sie gerade arbeitet',
    aktionen: b.knopf('Für Elterngespräch zusammenstellen', 'haupt'),
    inhalt: `
      <div class="raster r3">
        ${b.karte('Ich kann schon …', b.liste([b.zeile('🏊 Seepferdchen und Bronze'), b.zeile('📖 Lesepass Stufe 3'), b.zeile('➗ Einmaleins bis 10'), b.zeile('🎻 Geige im Schulorchester')]))}
        ${b.karte('Darauf bin ich stolz', `<div style="aspect-ratio:4/3;border-radius:10px;background:var(--sc-sonne-hell);display:grid;place-items:center;font-size:44px">🐸</div><div class="klein abstand">„Mein Sachbuch über Frösche“ · Lernbüro Februar</div>`)}
        ${b.karte('Lernbüro · mein Plan diese Woche', b.liste([b.zeile('Mathe: Geld rechnen', b.pille('✓', 'gut')), b.zeile('Deutsch: Brief schreiben', b.pille('✓', 'gut')), b.zeile('Englisch: Wochentage', b.pille('läuft', 'info')), b.zeile('Mein Thema: Vulkane', b.pille('neu', 'sonne'))]))}
      </div>`,
  }));

  seite('m27', (z, b) => ({
    pfad: 'Unterricht', titel: 'Schulsport',
    unter: 'Schwimmfähigkeit, Sportabzeichen und Bundesjugendspiele ohne Zettelwirtschaft',
    aktionen: b.knopf('Wettkampfkarten drucken') + b.knopf('Ergebnisse erfassen', 'haupt'),
    inhalt: `
      <div class="raster r4">${b.kpi('81 %', 'Klasse 4 sicher schwimmfähig', 'Ziel 90 %', 'warn', true)}${b.kpi('17', 'Kinder im Förderkurs Schwimmen', 'mittwochs')}${b.kpi('312', 'Urkunden Bundesjugendspiele', 'automatisch gedruckt', 'gut')}${b.kpi('2', 'Kinder mit Sportbefreiung', 'mit Attest')}</div>
      <div class="raster r2 abstand">
        ${b.karte('Schwimmfähigkeit nach Klassen', b.diagramm({ hoehe: 200, achse: ['4a', '4b', '4c', '4d'], max: 100, einheit: ' %', reihen: [{ farbe: '#1f5f45', werte: [88, 75, 83, 79] }] }))}
        ${b.karte('Noch nicht schwimmfähig · 4b', b.liste([b.zeile('Finn S.', b.pille('Förderkurs', 'info')), b.zeile('Karim H.', b.pille('Förderkurs', 'info')), b.zeile('Ida B.', b.pille('Eltern melden Vereinskurs', 'gut'))]))}
      </div>`,
  }));

  seite('m02', (z, b) => ({
    pfad: 'Menschen › Schülerinnen und Schüler', titel: 'Mia Hoffmann',
    unter: 'Klasse 2b · 7 Jahre · an der Schule seit 1. August 2025 · OGS bis 16 Uhr',
    aktionen: b.knopf('Datenhistorie') + b.knopf('Nachricht an Familie') + b.knopf('Angabe ändern', 'haupt'),
    inhalt: `
      <div class="raster r3">
        ${b.karte('Familie', b.liste([
          b.zeile('<b>Julia Hoffmann</b> · Mutter', b.pille('sorgeberechtigt', 'gut')),
          b.zeile('<b>Tobias Hoffmann</b> · Vater', b.pille('sorgeberechtigt', 'gut')),
          b.zeile('<b>Erika Hoffmann</b> · Oma', b.pille('darf abholen', 'tanne')),
          b.zeile('<b>Wohnen:</b> Wechselmodell, wöchentlich, Wechsel montags', b.pille('KW 11: beim Vater', 'info')),
        ]) + '<div class="klein abstand">Beide Eltern bekommen alle Briefe. Die Abholung folgt dem Wechselrhythmus.</div>')}
        ${b.karte('Wichtig für den Alltag', b.liste([
          b.zeile('🥜 Erdnussallergie, Notfallset im Sekretariat', b.pille('Küche informiert', 'gut')),
          b.zeile('📷 Fotos nur intern', b.pille('Einwilligung', 'info')),
          b.zeile('🚌 Bus Linie 4, Haltestelle Lindenhof'),
          b.zeile('🏊 Seepferdchen'),
        ]))}
        ${b.karte('Schullaufbahn', `<div class="zeitachse">
          ${b.ereignis('März 2025', 'Anmeldung, Schuleingangsuntersuchung ✓')}
          ${b.ereignis('Aug 2025', 'Einschulung Klasse 1b')}
          ${b.ereignis('Aug 2026', 'Klasse 2b (Klassen neu gemischt)')}
          ${b.ereignis('Jan 2027', 'Halbjahreszeugnis')}
        </div>`)}
      </div>
      <div class="raster r3 abstand">
        ${b.karte('Im Notfall anrufen · heute', `<div class="liste">
          <div class="zeile" style="background:var(--sc-sonne-hell);border-radius:8px;padding:10px 12px;border-bottom:0"><span class="lk"><b>1. Tobias Hoffmann</b> · Vater<br>0151 2345 678</span><div class="rechts">${b.pille('jetzt zuständig (Vaterwoche)', 'sonne')}</div></div>
          ${b.zeile('<b>2. Julia Hoffmann</b> · Mutter<br>0170 9876 543', b.pille('sorgeberechtigt', 'gut'))}
          ${b.zeile('<b>3. Erika Hoffmann</b> · Oma<br>02571 4433', b.pille('darf abholen', 'tanne'))}
        </div><div class="klein abstand">Im Notfall stehen immer alle Kontakte da. Hervorgehoben ist, wer laut Wechselmodell gerade zuständig ist.</div>`)}
        ${b.karte('Fehlzeiten dieses Schuljahr', `<div class="raster r3">${b.kpi('4', 'Tage krank', 'alle entschuldigt', 'gut')}${b.kpi('0', 'unentschuldigt', '', 'gut')}${b.kpi('2', 'Verspätungen')}</div>`)}
        ${b.karte('Datenhistorie (Auszug)', b.liste([
          b.zeile('<b>12.01.2027</b> Wohnadresse Vater geändert ab 01.02.', b.pille('Änderung ab Datum', 'tanne')),
          b.zeile('<b>03.09.2026</b> Geburtsdatum korrigiert (Tippfehler)', b.pille('Korrektur mit Grund', 'warn')),
          b.zeile('<b>01.08.2026</b> Wechselmodell eingetragen', b.pille('Änderung ab Datum', 'tanne')),
        ]) + '<div class="klein abstand">Nichts wird überschrieben. Jede Änderung zeigt, wer, wann und warum.</div>')}
      </div>`,
  }));

  seite('m13', (z, b) => ({
    pfad: 'Menschen', titel: 'Personal und Aufsichten',
    unter: 'Wer ist da, wer hat welche Aufsicht, wie sieht die Arbeitszeit aus',
    aktionen: b.knopf('Abwesenheit eintragen') + b.knopf('Aufsichtsplan neu rechnen', 'ki'),
    inhalt: `
      <div class="raster r4">${b.kpi('29 / 31', 'Lehrkräfte heute da')}${b.kpi('14', 'OGS-Fachkräfte')}${b.kpi('100 %', 'Aufsichten besetzt', 'auch Hof hinten', 'gut', true)}${b.kpi('±2', 'Mehrarbeit im Kollegium', 'max. Abweichung, fair verteilt', 'gut')}</div>
      <div class="raster r21 abstand">
        ${b.karte('Aufsichten heute', b.tab(['Zeit', 'Bereich', 'Aufsicht', ''], [
          ['7:45', 'Eingang', 'HOF', b.pille('✓', 'gut')],
          ['9:35', 'Hof vorne', 'BRA, SCH', b.pille('✓', 'gut')],
          { markiert: true, zellen: ['9:35', 'Hof hinten', '<b>WIL</b> statt KRA', b.pille('getauscht', 'warn')] },
          ['11:30', 'Hof vorne', 'ORT, NEU', b.pille('✓', 'gut')],
          ['12:35', 'Bus', 'OGS-Team', b.pille('✓', 'gut')],
        ]))}
        ${b.karte('Arbeitszeit Frau Wilke', `${b.balken(96)}<div class="klein" style="margin-top:6px">27,5 von 28 Pflichtstunden · Teilzeit · Elternzeit ab 1. Mai beantragt</div><div class="abstand">${b.liste([b.zeile('Unterricht', '23'), b.zeile('Aufsichten', '2,5'), b.zeile('Förderband', '2')])}</div>`)}
      </div>`,
  }));

  seite('m28', (z, b) => ({
    pfad: 'Menschen', titel: 'Personalentwicklung',
    unter: 'Fortbildungen, Arbeitsschutz und Ausbildung von Lehramtsanwärterinnen und -anwärtern',
    aktionen: b.knopf('Fortbildung eintragen', 'haupt'),
    inhalt: `
      <div class="raster r3">
        ${b.karte('Fortbildungen', b.liste([b.zeile('<b>Lüdtke:</b> Englisch früh beginnen', b.pille('heute', 'info')), b.zeile('<b>Kollegium:</b> Erste Hilfe', b.pille('alle gültig', 'gut')), b.zeile('<b>Haas, Kramer:</b> Lesen fördern', b.pille('angemeldet', 'tanne'))]))}
        ${b.karte('Gefährdungsbeurteilung', b.liste([b.zeile('Arbeitsplätze Verwaltung', b.pille('aktuell', 'gut')), b.zeile('Lärm Mensa', b.pille('Maßnahme offen', 'warn')), b.zeile('Psychische Belastung', b.pille('Befragung April', 'info'))]))}
        ${b.karte('Ausbildung · Frau Yildiz (LAA)', `<div class="zeitachse">${b.ereignis('Feb', 'Unterrichtsbesuch Deutsch ✓')}${b.ereignis('Apr', 'Unterrichtsbesuch Mathe')}${b.ereignis('Okt', 'Staatsprüfung')}</div>`)}
      </div>`,
  }));

  seite('m01', (z, b) => ({
    pfad: 'Menschen', titel: 'Warum darf Herr Neumann den Förderplan von Elias sehen?',
    unter: 'Jedes Recht ist erklärbar: aus Rolle, Zuständigkeit und Zeitraum',
    aktionen: b.knopf('Rechte vergleichen') + b.knopf('Zugriffe anzeigen'),
    inhalt: `
      <div class="raster r21">
        ${b.karte('Begründung', `<div class="zeitachse">
          ${b.ereignis('Rolle', '<b>Lehrkraft</b> an der Grundschule am Lindenhof (seit 01.08.2019)')}
          ${b.ereignis('Zuständigkeit', '<b>Klassenleitung im Team</b> der 2b, zusammen mit Frau Kramer (seit 01.08.2026)')}
          ${b.ereignis('Regel', 'Klassenleitungen sehen Förderpläne der Kinder ihrer Klasse')}
          ${b.ereignis('Zeitraum', 'gilt bis zum Ende der Zuständigkeit, danach automatisch entzogen')}
        </div>${b.pille('Zugriff erlaubt', 'gut')}`)}
        ${b.karte('Letzte Zugriffe', b.tab(['Wann', 'Wer', 'Was'], [['12.03. 15:40', 'Neumann', 'gelesen'], ['12.03. 15:02', 'Haas', 'geändert'], ['11.03. 09:15', 'Kramer', 'gelesen']]) + '<div class="klein abstand">Eltern können jederzeit Auskunft verlangen. Die Liste ist dafür schon fertig.</div>')}
      </div>`,
  }));
})();
