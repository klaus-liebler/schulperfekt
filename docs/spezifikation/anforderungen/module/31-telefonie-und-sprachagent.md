# Modul 31 – Telefonie und Sprachagent ★

Modul 31 der [Anforderungen](../README.md). Anwendungsfälle (UC-31nn) und funktionale Anforderungen (FA-31nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-3101 | Eltern rufen an, der Sprachagent nimmt die Krankmeldung auf (Kind identifizieren, Dauer, Rückfragen), bestätigt sie und trägt sie ein | Eltern / Sprachagent | Bestätigung per App/SMS, Klassenbuch aktualisiert | 2 |
| UC-3102 | Lehrkraft meldet sich vor 7 Uhr telefonisch krank; Agent legt die Abwesenheit an und stößt die Vertretungsplanung an | Lehrkraft / Sprachagent | Vertretungsvorschlag an die Planung | 2 |
| UC-3103 | Agent beantwortet Standardfragen (Öffnungszeiten, Ferien, Unterrichtsbeginn, Vertretung der eigenen Klasse nach Identifikation) und leitet alles andere weiter | Anrufende / Sprachagent | Weiterleitung oder Rückrufaufgabe | 3 |
| UC-3104 | Außerhalb der Sprechzeiten: Anliegen aufnehmen, zusammenfassen und als Rückrufaufgabe ins Sekretariat legen | Sprachagent | Rückruf per Klick (Click-to-Call) | 2 |
| UC-3105 | Eingehender Anruf zeigt dem Sekretariat die zugeordnete Familie und offene Vorgänge (nur bei eindeutiger Nummer, nur für Berechtigte) | Sekretariat | Telefonnotiz speichern | 2 |
| UC-3106 | Im Notfall erreichen Anrufe besorgter Eltern eine vorbereitete Ansage zur Lage; Anrufkette an Familien ohne App mit Ansage und Bestätigung per Tastendruck | Schulleitung / Krisenteam | Erreichbarkeit nachverfolgen | 3 |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-3101 | SIP-Anbindung an die Telefonanlage der Schule bzw. des Trägers (SIP-Trunk, z. B. über Asterisk/FreeSWITCH oder die vorhandene Anlage), eingehend und ausgehend, über einen Adapter | Soll | 2 |
| FA-3102 | **Sprachagent** (Spracherkennung, Sprachmodell, Sprachausgabe; Anbieter austauschbar, lokaler Betrieb möglich) mit festen, prüfbaren Gesprächsabläufen: Krankmeldung Schüler/in, Krankmeldung Beschäftigte, Standardauskünfte, Anliegen aufnehmen | Soll | 2 |
| FA-3103 | Identifikation vor jeder Eintragung: hinterlegte Rufnummer plus zweites Merkmal (PIN oder Geburtsdatum des Kindes); ohne sichere Identifikation nur Aufnahme als Rückrufaufgabe | Muss | 2 |
| FA-3104 | Der Agent trägt nur, was der Ablauf erlaubt (Krankmeldung, Abwesenheit), wiederholt das Verstandene zur Bestätigung und sendet eine schriftliche Bestätigung; alles andere wird Aufgabe für Menschen | Muss | 2 |
| FA-3105 | Notfälle nie automatisch: Schlüsselwörter oder Unsicherheit führen sofort zu Weiterleitung an einen Menschen bzw. zum Hinweis auf 110/112 | Muss | 2 |
| FA-3106 | Mehrsprachig (Sprachen wie im Elternportal), Sprache wird erkannt oder per Tastenwahl gewählt | Soll | 3 |
| FA-3107 | Datenschutz: Ansage zu Beginn, keine Tonaufzeichnung ohne Einwilligung, Zusammenfassung/Transkript mit kurzer Löschfrist, kein Training beim Anbieter, Pseudonymisierung wie FA-2202; Datenschutz-Folgenabschätzung ⚑ prüfen | Muss | 2 |
| FA-3108 | Telefonintegration im Sekretariat: Anruferkennung mit Familienzuordnung (nur bei eindeutiger Nummer), Click-to-Call aus Akte und Aufgaben, Telefonnotiz mit Zuordnung | Soll | 2 |
| FA-3109 | Zeitsteuerung (Sprechzeiten, Ferien, Notfallmodus) und Ansagen aus dem Schulkalender | Soll | 2 |
| FA-3110 | Anrufkette im Notfall an Familien ohne App: Ansage, Bestätigung per Tastendruck, Wiederholversuch, Rücklauf im Lagebild (ergänzt FA-1209) | Kann | 3 |
| FA-3111 | Auswertung ohne Personendaten: Anrufe je Anliegen und Uhrzeit, Anteil automatisch erledigt, Weiterleitungen | Kann | 3 |

## Umsetzungsstand (24.11.2026)

Erste Version (Seite „Telefon“ unter Kommunikation):

- **FA-3102 bis FA-3105 Sprachagent:** fester, prüfbarer Gesprächsablauf ohne Sprachmodell (`Fachregeln.Sprachagent`): Datenschutzansage, Anliegen
  erkennen, Identifikation über die hinterlegte Rufnummer **und** das Geburtsdatum (Kind bzw. bei Beschäftigten das eigene), Dauer („heute“,
  „bis Freitag“, „zwei Tage“, Datum), Wiederholung zur Bestätigung, dann Eintrag als Krankmeldung des Kindes bzw. Abwesenheit mit Vertretungsvorschlag –
  im Namen der anrufenden Person über den Kanal „Sprachagent“. Zwei Fehlversuche, unbekannte Nummer oder anderes Anliegen: Rückrufbitte.
  Notfallwörter führen in jedem Schritt sofort zu einem Menschen und zum Hinweis auf 110/112.
- **FA-3107 Datenschutz:** keine Tonaufnahme, nur eine kurze Zusammenfassung; Zusammenfassungen des Agenten verschwinden nach 30 Tagen (⚑).
- **FA-3108 Sekretariat:** Anruferkennung nur bei eindeutig zugeordneter Rufnummer (+49/0049 vereinheitlicht) mit Kindern und offenen Rückrufen,
  Telefonnotizen mit Rückrufbitte und Erledigung. Bis zur SIP-Anbindung (FA-3101, Adapter) lässt sich ein Anruf auf der Seite durchspielen.
- Offen: SIP-Adapter und Click-to-Call, Spracherkennung und -ausgabe (Adapter, lokal möglich), Standardauskünfte aus dem Schulkalender (UC-3103),
  Mehrsprachigkeit (FA-3106), Zeitsteuerung und Ansagen (FA-3109), Anrufkette im Notfall (FA-3110), Auswertung (FA-3111).
