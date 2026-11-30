# Modul 8 – Kommunikation und Portale

Modul 8 der [Anforderungen](../README.md). Anwendungsfälle (UC-8nn) und funktionale Anforderungen (FA-8nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-801 | Kind krankmelden (App, Web, Telefonnotiz des Sekretariats) für einen oder mehrere Tage | Eltern | Bestätigung, Nachreichen der Entschuldigung entfällt bei Regelkonformität | 1 |
| UC-802 | Beurlaubung beantragen, Entscheidung durch Klassenleitung bzw. Schulleitung (vor/nach Ferien) | Eltern | Bescheid zustellen, Klassenbuch vormerken | 1 |
| UC-803 | Elternbrief mit Lesebestätigung und Rücklauf (Einwilligung, Auswahl, Unterschrift) versenden | Lehrkraft / Schulleitung | Erinnerung an fehlende Rückläufer | 1 |
| UC-804 | Nachricht automatisch übersetzen lassen (Eltern lesen in ihrer Sprache, antworten in ihrer Sprache) | Eltern / Lehrkraft | Originaltext einblenden | 2 |
| UC-805 | Messenger für Klasse, Kurs, Kollegium, Fachschaft, mit Ruhezeiten und Rollenregeln | alle | Datei teilen, Termin vorschlagen | 3 |
| UC-806 | Elternsprechtag: Zeitfenster automatisch planen, Eltern buchen, Lehrkräfte ohne Leerlauf | Eltern / Koordination | Raumliste und Terminplan je Lehrkraft drucken | 2 |
| UC-807 | Mitteilungen der Schulleitung an Zielgruppen (alle Eltern Jg. 7, Kollegium) mit Wichtigkeitsstufe | Schulleitung | Lesequote verfolgen | 1 |
| UC-808 | Schwarzes Brett und Ankündigungen (Monitor, Portal) | Sekretariat | Ablaufdatum setzen | 1 |
| UC-809 | Eltern pflegen eigene Kontakt- und Notfalldaten, Schule gibt Änderung frei | Eltern | Sekretariat prüft | 1 |
| UC-810 | Einwilligungen verwalten (Fotos, Veröffentlichung, Messenger, Medikamentengabe), widerrufen | Eltern / volljährige Schüler/innen | betroffene Lehrkräfte sehen den Stand | 1 |
| UC-811 | Gespräch dokumentieren (Elterngespräch, Vereinbarungen) | Lehrkraft | Wiedervorlage | 2 |
| UC-812 | Elternbrief mit Bestätigungsregel senden („mindestens ein Sorgeberechtigter“, „alle Sorgeberechtigten“, „volljährige/r Schüler/in selbst“) | Lehrkraft / Schulleitung | Liste der Kinder ohne gültige Bestätigung | 1 |
| UC-813 | Bestätigungsstand je Kind einsehen und nachfassen (Erinnerung, Papierrücklauf erfassen, Telefonnotiz) | Lehrkraft / Klassenleitung | Rücklauf schließen | 1 |
| UC-814 | Umfrage an Zielgruppe (anonym oder namentlich), Auswertung als Grafik, Wiederholung zum Vergleich | Schulleitung / Lehrkraft | Ergebnis teilen | 2 |
| UC-815 | Krankmeldung als gelesen markieren | Lehrkraft | — | 1 |

## Umsetzungsstand Schwarzes Brett (23.11.2026)

| Anforderung | Stand |
| --- | --- |
| UC-808, FA-819 | Auf der Seite „Monitore und Schwarzes Brett“: aushängen, abnehmen; auf Monitoren unter „Demnächst“ (öffentliche nur mit Haken „auch im Foyer“). Anzeige im Elternportal offen |

## Umsetzungsstand Zustellung (23.11.2026)

| Anforderung | Stand |
| --- | --- |
| FA-801 | Push-Benachrichtigungen als Web-Push (RFC 8030/8291/8292, ohne Fremdbibliothek): In der App schalten Eltern und Lehrkräfte „Benachrichtigungen auf diesem Gerät“ ein und aus; der Server verschlüsselt Ende-zu-Ende für den Browser und signiert mit eigenem VAPID-Schlüssel. Auf dem Sperrbildschirm stehen nur Schule und „Neue Mitteilung“, der Inhalt bleibt in der App. Abos, die der Push-Dienst nicht mehr kennt, enden von selbst. Aktiv, sobald `Zustellung:Push:Kontakt` gesetzt ist; ⚑ mit echten Push-Diensten (Chrome, Firefox, Safari) auf dem Testsystem prüfen |
| Mail | Versand über SMTP (`Zustellung:Mail:*`): Der Postausgang speichert nur das Pseudonym; die Adresse wird erst beim Versand aus dem gültigen Kontaktweg gelesen (Zustellung vor Allgemein, nie Notfall), Dokumente als versiegeltes PDF im Anhang. Für Testsysteme leitet `Zustellung:Mail:Umleitung` alle Mails an eine Adresse um. Ohne Einstellung bleiben Mail und Push Mocks; SMS, Übersetzung und KI bleiben Mocks, bis Anbieter und Datenschutzfreigabe geklärt sind |

## Umsetzungsstand Elternsprechtag (23.11.2026, Fahrplan I9)

| Anforderung | Stand |
| --- | --- |
| FA-807, UC-806 | Seite „Elternsprechtag“: Tag anlegen (alle Lehrkräfte mit Unterricht nehmen teil, Raum aus der Klassenleitung), Eltern wünschen in der App bis zur Frist Termine bei den Lehrkräften ihres Kindes. Die Planung (`Sprechtagsverteilung`, deterministisch) vergibt Zeitfenster ohne Doppelbelegung, Termine einer Familie (Haushalt) direkt hintereinander, dringende zuerst, frühe Fenster zuerst (wenig Leerlauf); was nicht passt, wird erklärt. Veröffentlicht wird ein Planungslauf; Eltern sehen Uhrzeit und Raum, Lehrkräfte ihren Terminplan |

## Umsetzungsstand Elternbriefe (24.11.2026, Klaus)

| Anforderung | Stand |
| --- | --- |
| FA-820 | Zielgruppen frei kombinierbar: ganze Schule, ein oder mehrere Jahrgänge, beliebige Klassen (Klassen eines gewählten Jahrgangs werden nicht doppelt gezählt); Jahrgänge zählen nur Kinder der eigenen Schule. Die Liste „Gesendet“ nennt die Zielgruppen lesbar |
| FA-821 | Formatierter Text mit dem Radzen-HTML-Editor (fett, kursiv, Überschriften, Farbe, Ausrichtung, Listen, Links). Beim Speichern bereinigt (`HtmlBereinigung`, Whitelist ohne Skripte, Ereignisse und fremde Einbettungen; Links nur http, https, mailto) |
| FA-822 | Gestaltungen als fester Rahmen: schlicht, Schulbriefkopf (Name, Anschrift, Telefon, Mail, Ort und Datum), Weihnachten, Frühling, Sommer. Gleiche Darstellung in App, Portal und Mail (Inline-Stile); Mail mit HTML- und Textteil, Push und Papier als Text |
| FA-823 | Platzhalter je Empfänger: `{{Anrede formal}}` (Sehr geehrte Frau Müller, / Sehr geehrter Herr Meier,), `{{Anrede freundlich}}` (Guten Tag Herr Meier,), `{{Anrede Hallo}}` (Hallo Herr Meier,), `{{Anrede Du}}` (Hallo Dieter,), `{{Name Eltern}}`, `{{Vorname Kind}}`, `{{Name Kind}}`, `{{Klasse}}` (bei Geschwistern „Mia und Ben“). Bei diversem oder fehlendem Geschlecht: „Guten Tag Alex Müller,“ bzw. „Hallo Alex Müller,“. Unbekannte Platzhalter bleiben sichtbar und werden vor dem Versand genannt; die Vorschau zeigt den Brief so, wie eine echte empfangende Person ihn sieht |
| FA-824 | Archiv: gesendete Briefe ansehen (mit Musterwerten) und als Vorlage für einen neuen Brief übernehmen (Titel, Text, Gestaltung, Bestätigung; Zielgruppe und Frist neu). Vorschau-Entwürfe werden beim nächsten Vorschauen verworfen |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-801 | Eltern- und Schülerportal als PWA (mobil zuerst), Push-Benachrichtigungen, mehrsprachige Oberfläche | Muss | 1 |
| FA-802 | Krankmeldung in max. 3 Schritten, auch für mehrere Kinder; Sekretariat kann telefonische Meldung erfassen | Muss | 1 |
| FA-803 | Beurlaubungsanträge mit Zuständigkeitsregel (Klassenleitung bis 1 Tag, Schulleitung sonst und an Ferienrändern ⚑ prüfen) | Muss | 1 |
| FA-804 | Elternbriefe mit Lesebestätigung, Rückläuferformular (Auswahl, Einwilligung, digitale Bestätigung), automatischer Erinnerung und Papierfallback | Muss | 1 |
| FA-805 | Jede Nachricht an Eltern mit Übersetzungsfunktion (Adapter, austauschbar); Antworten werden zurückübersetzt, Original bleibt sichtbar | Muss | 2 |
| FA-806 | Messenger mit Rollenregeln (Schüler/innen schreiben nicht privat an Schüler/innen anderer Klassen, wenn die Schule es so konfiguriert), Ruhezeiten mit verzögerter Zustellung, Melden von Nachrichten | Soll | 3 |
| FA-807 | Sprechtagsplanung mit automatischer, leerlaufarmer Terminverteilung, Wunschlehrkräften und Geschwisterabstimmung | Soll | 2 |
| FA-808 | Zielgruppenmitteilungen mit Wichtigkeitsstufen (Info, wichtig, dringend) und Lesequote | Muss | 1 |
| FA-809 | Einwilligungen mit Textversion, Datum, Widerruf; Wirkung sichtbar (z. B. Fotoverbot bei der Klassenliste) | Muss | 1 |
| FA-810 | Selbstpflege von Kontaktdaten mit Freigabe durch das Sekretariat | Muss | 1 |
| FA-811 | Papierlose und papierbasierte Familien gleich behandeln: Ausdruck für Familien ohne Portalzugang | Muss | 1 |
| FA-812 | **Bestätigungsregel je Nachricht:** keine, „mindestens ein Sorgeberechtigter“, „alle Sorgeberechtigten“, „Schüler/in selbst“; bei Volljährigkeit automatisch Schüler/in selbst. Grundlage ist das Familienmodell zum Versandzeitpunkt; Sorgeberechtigte ohne Auskunfts-/Zustellrecht werden nicht angeschrieben | Muss | 1 |
| FA-813 | **Bestätigungsstand je Kind** statt je Konto: „erfüllt“ (z. B. Mutter hat am 03.12. 18:04 bestätigt), „teilweise“ (1 von 2 bei Regel „alle“), „offen“, „nicht zustellbar“ (kein Portalzugang → Papier). Wer bestätigt hat, ist für Absender und alle Sorgeberechtigten sichtbar | Muss | 1 |
| FA-814 | Bestätigungsarten: gelesen, Zu-/Absage, Auswahl, Formular, Einwilligung mit Textversion; abweichende Antworten zweier Sorgeberechtigter werden als Konflikt angezeigt, nicht überschrieben | Muss | 1 |
| FA-815 | Eine Nachricht an mehrere Kinder einer Familie (Geschwister in derselben Aussendung) wird einmal zugestellt und kann je Kind bestätigt werden; Erinnerungen automatisch nach Frist, Papierrücklauf und Telefonnotiz nachtragbar | Muss | 1 |
| FA-816 | Umfragen mit Fragenkatalog, Zielgruppe, anonym oder namentlich, grafischer Auswertung und Wiederholung zum Vergleich | Soll | 2 |
| FA-817 | Kanäle mit Antwortrechten (nur lesend, Antworten nur an Absender, offen), Sprachnachrichten mit Hörstatus | Soll | 3 |
| FA-818 | Krankmeldungen und Entschuldigungen tragen eine Kenntnisnahme der Lehrkraft bzw. Klassenleitung, für Eltern sichtbar | Soll | 1 |
| FA-819 | Schwarzes Brett: Aushänge mit Beginn und Ablaufdatum, wahlweise auch auf öffentlichen Monitoren; abgelaufene verschwinden von selbst | Muss | 3 |
| FA-820 | Elternbriefe an frei kombinierte Zielgruppen: ganze Schule, Jahrgänge, beliebige Klassenauswahl (Klaus, 24.11.2026) | Muss | 1 |
| FA-821 | Formatierter Text über eine integrierte Editor-Komponente; Inhalte werden serverseitig bereinigt | Muss | 1 |
| FA-822 | Gestaltungsvorlagen (Schulbriefkopf, jahreszeitliche Motive wie Weihnachten) für Elternbriefe, gleich in App, Portal und Mail | Muss | 1 |
| FA-823 | Platzhalter für Name des Kindes, Name der Eltern und Anreden (formal, freundlich, freundschaftlich-Sie, Du) mit geschlechtsneutraler Ausweich-Anrede | Muss | 1 |
| FA-824 | Archiv gesendeter Briefe zum Ansehen und als Vorlage für neue Briefe | Muss | 1 |
