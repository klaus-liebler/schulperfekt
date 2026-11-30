# Modul 2 – Stammdaten und Schullaufbahn

Modul 2 der [Anforderungen](../README.md). Anwendungsfälle (UC-2nn) und funktionale Anforderungen (FA-2nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-201 | Neuaufnahme (Anmeldung zur Schule) online durch Eltern vorbereiten, im Sekretariat prüfen und übernehmen | Eltern / Sekretariat | Klasse zuordnen, Masernschutznachweis anfordern | 0 |
| UC-202 | Sorgerecht und Abholberechtigungen erfassen, inkl. Auskunfts- und Kontaktsperren | Sekretariat | Klassenleitung über Besonderheit informieren (ohne Details) | 0 |
| UC-203 | Stammdaten ändern ab Datum (Namensänderung, Umzug) oder korrigieren, mit Grund | Sekretariat / Eltern | Nachweis hochladen; betroffene Systeme aktualisieren | 0 |
| UC-204 | Klassenwechsel, Wiederholung, Überspringen, Schulformwechsel | Schulleitung / Sekretariat | Stundenplan und Gruppen aktualisieren | 0 |
| UC-205 | Schulwechsel: Abgang mit Abgangszeugnis, Übergabe der Daten an die aufnehmende Schule | Sekretariat | Datenpaket (Landesformat) exportieren | 2 |
| UC-206 | Schuljahreswechsel mit Assistent: Neuanmeldungen als Massenimport übernehmen, Versetzungen, Wiederholungen, Klassenbildung und Abgänge durchführen (Details UC-211 bis UC-215) | Sekretariat / Schulleitung | Trockenlauf starten | 0 |
| UC-207 | Daten aus dem Landesprogramm (NRW: SchILD-NRW, BW: ASV-BW) übernehmen und laufend abgleichen | Systemverwaltung | Abweichungen prüfen | 0 |
| UC-208 | Lehrkraft und weiteres Personal anlegen (inkl. Abordnung, Teilzeit, Lehrbefähigungen) | Schulleitung / Sekretariat | Deputat erfassen, Konto anlegen | 0 |
| UC-209 | Familie pflegen: Sorgeberechtigte (Art des Sorgerechts), Haushalte, Geschwister auch an anderen Schulen erfassen, mit Nachweis | Sekretariat / Eltern | Wirkung auf Ermäßigungen und Bestätigungsregeln anzeigen | 0 |
| UC-210 | Sorgerechtsänderung (Trennung, Vormundschaft, Pflegefamilie, Inobhutnahme) ab Datum erfassen | Sekretariat | offene Bestätigungen und Zustellwege neu berechnen | 0 |
| UC-211 | Massenimport aller Schulanmeldungen (Online-Voranmeldungen, CSV/Excel, Landesformat, Übergabe der abgebenden Schulen) mit Spaltenzuordnung, Prüfung und Dublettenabgleich | Sekretariat | fehlerhafte Zeilen korrigieren | 0 |
| UC-212 | Klassen und Gruppen des neuen Jahrgangs bilden (Freundeswünsche, Trennungswünsche, Geschwister, Wiederholer, Förderbedarf, Geschlechterverhältnis, Herkunftsschulen ausgleichen), optional mit Optimierer; Eingang aus dem Aufnahmeverfahren (Modul 34) | Schulleitung / Koordination | Vorschlag den künftigen Klassenleitungen zeigen | 0 |
| UC-213 | **Trockenlauf** des gesamten Schuljahreswechsels: alle Schritte werden in einer abgeschotteten Probekopie ausgeführt, ohne Wirkung nach außen | Sekretariat | Ergebnisbericht prüfen | 0 |
| UC-214 | Ergebnis des Trockenlaufs kontrollieren: Änderungsbericht, Plausibilitätsprüfungen, Klassenlisten und Stichproben, Prüfauftrag an Klassenleitungen | Sekretariat / Klassenleitungen | Korrigieren und Trockenlauf wiederholen oder zur Freigabe geben | 0 |
| UC-215 | **Scharf schalten:** freigegebenen Trockenlauf (Vier-Augen) zum Stichtag übernehmen; Folgewirkungen (Konten, Gruppen, Geräte, Schulbücher, Lernplattform, Elterninfo) laufen danach an | Schulleitung | Abschlussbericht, Rückgängig-Frist beachten | 0 |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-201 | Personenstammdaten bitemporal: „Änderung ab Datum“ und „Korrektur“ mit Grund; Dokumente zeigen den damals gültigen Stand | Muss | 0 |
| FA-202 | Schüler/innen mit allen statistikrelevanten Merkmalen des Landesprofils (z. B. Staatsangehörigkeit, Herkunftssprache, Religion/Ethik-Teilnahme, Förderbedarf, Zuzugsjahr ⚑ prüfen) als versionierte Merkmale | Muss | 0 |
| FA-203 | Schullaufbahn als Zeitleiste: Aufnahme, Klassen, Wiederholungen, Abschlüsse, Abgang mit Grund (Schlüssel des Landesprofils) | Muss | 0 |
| FA-204 | Sorgeberechtigte, weitere Kontaktpersonen, Abholberechtigte, Notfallkontakte mit Reihenfolge; Auskunfts- und Kontaktsperren sichtbar als Warnung ohne Details | Muss | 0 |
| FA-205 | Dublettenprüfung bei Aufnahme (Name, Geburtsdatum, Geburtsort, Geschwister) | Muss | 0 |
| FA-206 | Online-Voranmeldung durch Eltern mit Hochladen von Nachweisen (Geburtsurkunde, Masernschutz, letztes Zeugnis) | Soll | 1 |
| FA-207 | Massenvorgang Schuljahreswechsel als geführter Assistent: Versetzen, Klassen neu bilden, Abgänge, Neuaufnahmen, mit Trockenlauf, Freigabe und Rückgängig (FA-217 bis FA-225) | Muss | 0 |
| FA-208 | Import/Abgleich mit Landesprogramm (NRW: SchILD-NRW; BW: ASV-BW ⚑ prüfen) und Export im Landesformat für Schulwechsel | Muss | 0 |
| FA-209 | Personal: Lehrkräfte, sonstiges pädagogisches und nichtpädagogisches Personal, Lehrbefähigungen, Beschäftigungsumfang, Abordnungen | Muss | 0 |
| FA-210 | Geschwisterbeziehungen und Haushalte, damit Elternbriefe einmal pro Haushalt zugestellt werden können | Soll | 1 |
| FA-211 | **Familienmodell** als eigene, zeitlich versionierte Struktur: Kind, Sorgeberechtigte mit Art (gemeinsames Sorgerecht, alleiniges Sorgerecht, Vormund/Pflegschaft, Amtsvormundschaft Jugendamt, Pflegeeltern mit Befugnissen, Erziehungsbeauftragte), Haushalte (Wohnort des Kindes, Wechselmodell), weitere Bezugspersonen ohne Sorgerecht | Muss | 0 |
| FA-212 | Geschwisterbeziehungen (leiblich, Halb-, Stief-, Pflegegeschwister) automatisch aus gemeinsamen Sorgeberechtigten vorgeschlagen und bestätigt; Geschwister an anderen Schulen der Installation automatisch, an fremden Schulen manuell mit Nachweis und Gültigkeit | Muss | 0 |
| FA-213 | Je Sorgeberechtigtem: Auskunftsrecht, Zustellberechtigung, Abholberechtigung, Berechtigung zu Zahlungen und Einwilligungen; Sperren (gerichtliche Auflagen) wirken in allen Modulen und werden ohne Details als Warnung gezeigt ⚑ prüfen | Muss | 0 |
| FA-214 | Das Familienmodell ist die einzige Quelle für Ermäßigungen, Bestätigungsregeln, Zustellung je Haushalt und Abholung; keine Kopien in den Fachmodulen | Muss | 0 |
| FA-215 | Ableitungen sind erklärbar: an jeder Stelle, an der das Familienmodell wirkt, zeigt das System, warum („3 € wegen Geschwisterkind Lena, 7c“) | Muss | 1 |
| FA-216 | Eltern mit Kindern an mehreren Schulen einer Installation nutzen ein Konto; App mit Wechsel zwischen Kindern und Schulen | Muss | 1 |
| FA-217 | Assistent Schuljahreswechsel mit festen Schritten und Fortschrittsanzeige: (1) Neuanmeldungen importieren, (2) Abgänge und Schulwechsel, (3) Versetzung/Wiederholung aus Konferenzbeschlüssen, (4) Klassen- und Gruppenbildung, (5) Klassenleitungen und Räume, (6) Folgewirkungen prüfen, (7) Trockenlauf, (8) Kontrolle, (9) Scharf schalten | Muss | 0 |
| FA-218 | Massenimport von Schulanmeldungen aus Online-Voranmeldung, CSV/Excel und Landesformat (NRW: SchILD-NRW-Export, BW: ASV-BW-Export ⚑ prüfen) mit gespeicherter Spaltenzuordnung, Pflichtfeldprüfung, Dublettenabgleich (FA-205), Familien- und Geschwisterzuordnung (FA-211/212) und Zeile-für-Zeile-Fehlerliste | Muss | 0 |
| FA-219 | Klassenbildung mit Regeln (Klassengröße, Wunschpartner, Geschwister getrennt oder zusammen, Förderbedarf, Geschlecht, Herkunftsschule, Religion/Ethik-Gruppen) und optional dem Optimierer aus FA-311 | Soll | 0 |
| FA-226 | **Freundeswünsche** bei der Klassenbildung: bis zu n Wünsche je Kind (Schulregel, z. B. 2), gegenseitige Wünsche werden erkannt und höher gewichtet, Ziel „jedes Kind mit mindestens einem erfüllten Wunsch“ als hartes oder weiches Ziel wählbar; Wünsche auf Kinder, die (noch) nicht angemeldet sind, werden als offen markiert | Muss | 0 |
| FA-227 | Vertrauliche **Trennungswünsche** (z. B. aus Grundschulgutachten oder Elterngespräch) nur für Schulleitung/Koordination sichtbar, im Bericht an Klassenleitungen nur als „Regel erfüllt“ | Soll | 0 |
| FA-228 | **Wiederholer** werden bei der Klassenbildung als eigene Gruppe berücksichtigt (Verteilung über Klassen, Wunsch nach bestimmter Klasse, Kapazität je Klasse) und mindern die freien Plätze im Aufnahmeverfahren (FA-3403) | Muss | 0 |
| FA-229 | Erfüllungsbericht der Klassenbildung: Anteil erfüllter Wünsche je Klasse und gesamt, Kinder ohne erfüllten Wunsch mit Begründung; Eltern erfahren nur, ob ihr Wunsch erfüllt wurde | Soll | 0 |
| FA-220 | **Trockenlauf:** Der Assistent führt alle Schritte in einer vollständig abgeschotteten Probekopie (Schattenschuljahr) aus. Es werden keine Konten angelegt, keine Mails, Briefe oder Push-Nachrichten versendet, keine Schnittstellen bedient; der Echtbetrieb läuft unverändert weiter | Muss | 0 |
| FA-221 | Trockenlauf beliebig oft wiederholbar; jeder Lauf hat Nummer, Zeitstempel, Eingabestand und Ergebnisbericht; Läufe lassen sich vergleichen | Muss | 0 |
| FA-222 | Ergebnisbericht des Trockenlaufs: Änderungsbericht (wer kommt wohin, wer geht, was ändert sich an Konten, Gruppen, Geräten, Schulbüchern, Lernplattform), Plausibilitätsprüfungen (Kinder ohne Klasse, Klassen über Höchstgröße, fehlende Sorgeberechtigte, Konferenzbeschluss fehlt), Klassenlisten zum Prüfen durch Klassenleitungen mit Rückmeldung | Muss | 0 |
| FA-223 | **Scharf schalten** nur, wenn der letzte Trockenlauf ohne blockierende Fehler ist und zwei berechtigte Personen freigeben; Übernahme sofort oder geplant zum Stichtag (z. B. 01.08.), als ein zusammenhängender Vorgang | Muss | 0 |
| FA-224 | Vor dem Scharfschalten wird ein Sicherungspunkt erstellt; Rückgängig innerhalb einer Frist, solange keine Folgewirkung nach außen erfolgt ist; danach gezielte Korrekturen | Muss | 0 |
| FA-225 | Folgewirkungen werden nach dem Scharfschalten gestaffelt ausgeführt (Konten, Gruppen, Geräteprofile, Lernplattform, Elterninformationen) und im Protokoll „Heute automatisch erledigt“ gezeigt | Muss | 0 |

## Umsetzungsstand (22.11.2026)

| Anforderung | Stand |
| --- | --- |
| FA-208 | Import aus SchILD-NRW: Seite „Import (SchILD)“ mit Datei oder Einfügen, Spaltenerkennung über die Kopfzeile, Vorschau mit Dublettenprüfung (neu, mögliche Dublette, schon an der Schule, Fehler), Übernahme gewählter Zeilen mit Klasse und Haushalt samt Anschrift; fehlerhafte Zeilen halten den Rest nicht auf (NFA-21). ⚑ Feldnamen, Geschlechtsschlüssel und Kodierung gegen einen echten Export prüfen. Abgleich und Export ins Landesformat offen |
| FA-211 | Familienmodell mit Wechselmodell: Haushalte mit Haupt- und zweiter Wohnung, **Wechselrhythmus** (Zyklus mit Abschnitten, Ausnahmen) bitemporal; Personenakte zeigt „Wohnen“ mit Rhythmus und „heute hier“ sowie **Notfallkontakte**: immer alle Kontakte mit Telefonnummern, laut Wechselmodell Zuständige nur hervorgehoben, Sperren als Warnung (NFA-21). Tests auch mit absichtlich fehlerhaftem Rhythmus |
