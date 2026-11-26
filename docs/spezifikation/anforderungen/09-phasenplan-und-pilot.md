# Phasenplan, Pilot und Abgrenzungen

## Phasenplan

| Phase | Ziel | Inhalt (Module) | Abnahme |
| --- | --- | --- | --- |
| 0 · Fundament | Eine Schule ist korrekt abgebildet | Identität und Rechte (1), Stammdaten und Laufbahn (2), Schuljahr und Zeitraster (3 teilweise), Aufgaben und Protokoll (20), Folgeschritte, erklärte Sperren und „Was als Nächstes?“ (32), SchILD-Import, Datenmodell mandantenfähig | Schule aus Testdaten importiert, Konten automatisch, Schuljahreswechsel probeweise |
| 1 · Unterrichtsalltag | Der Morgen läuft digital | Stundenplan-Import (3), **KI-Vertretungsplanung** (4), Klassenbuch (5), Krankmeldung, Beurlaubung, Elternbriefe, Mitteilungen (8 Kern), Dokumente (21 Kern), Dashboard, KI-Adapter (22), Lernprogramm mit Touren und Übungsumgebung (32), Schulanmeldung und Aufnahmeverfahren (34) | eine Woche Pilotbetrieb mit Kollegium: Krankmeldung → Vertretung → Klassenbuch |
| 2 · Sicherheit und Leistung | Notfälle und Prüfungen sind abgesichert | **Notfall-Lagebild**, Gesundheit, Unfall, Verbandbuch (12), Klausur- und Notenverwaltung, Nachteilsausgleich, Zeugnisse und Lernentwicklungsberichte (6), Ganztag mit Abholung (5), Förderpläne (7 Kern), Veranstaltungen/Ausflüge (9 Kern), amtliche Statistik und Ausfallstatistik (17), Übersetzung, Sprechtag, Telefonie mit Sprachagent für Krankmeldungen (31), Klassensprecher- und Pflegschaftswahlen (33), Lern-Apps und Langzeitaufgaben (14, 5) | Räumungsübung mit Lagebild, Halbjahreszeugnisse aus dem System |
| 3 · Organisation | Verwaltung, Gebäude und Personal integriert | KI-Stundenplanung mit eingebautem Optimierer (3), Messenger, Konferenzen, Klassenfahrten, Kurswahlen, Räume/Ausleihe und Sammlungen mit Wartung und Reparatur (10), Gebäude (11), Personal/Mehrarbeit (13), Finanzen mit Auslagenabrechnung (16), Lernplattform-Anbindung, Aufgaben mit Abgabe, eigene Geräteverwaltung für Android (15), Unterrichts-Apps (14), Prävention und Beteiligung (24), Lernzeiten und Berufsorientierung (26), Schulsport (27), Arbeitszeit und Arbeitsschutz (28), Schulprogramm und Evaluation (29) | Schuljahresstart vollständig im System |
| 4 · Plattform | bisherige Schulplattform ablösbar, Träger und Aufsicht angebunden | Dateien, E-Mail, Videokonferenz, Klausurmodus (14), WLAN, Webfilter, Drucken (15), Schulträger (18), Schulaufsicht (19), Abitur, Gebäudeleittechnik, Förderverein und Gemeinschaft (23), Campus, Zutritt und Mensa (25), Portfolio und Talente (26 Rest), Außendarstellung (30) | mehrere Schulen eines Trägers produktiv |

Begründung der Reihenfolge: Phase 1 trifft den täglichen Schmerz (Vertretung, Krankmeldung, Klassenbuch) und erzeugt die Echtzeitdaten, auf denen Phase 2 (Lagebild, Ausfallstatistik, Zeugnis-Fehlzeiten) aufbaut. Die Kernfunktionen gängiger Schulplattformen (Dateien, Mail) sind groß, aber gut durch bestehende Open-Source-Lösungen anbindbar, deshalb zuletzt.

## Pilot: Grundschule in NRW

Entscheidung von Klaus (22.11.2026, zweite Fassung): Pilotschule ist eine **vierzügige Grundschule in NRW** in einem **fiktiven Ort**:
**Grundschule am Lindenhof, Lindenbrück** (alle Namen, Adressen und Personen in Test- und Demodaten sind erfunden). Damit ist **NRW das
Pilot-Landesprofil**; Baden-Württemberg bleibt als zweites Profil vorbereitet, die Länderkonfigurierbarkeit bleibt unverändert. Folgen für Umfang und Reihenfolge:

| Bereich | Folge für den Pilot |
| --- | --- |
| Landesprofil NRW | Schlüsseltabellen, Ferien, Stundentafel Grundschule (AO-GS), Zeugnis- und Statistikformate NRW, Anbindung an SchILD-NRW ⚑ prüfen; alle ⚑-Stellen zuerst für NRW verifizieren |
| Besonders wichtig in der Grundschule | Krankmeldung und Elternkommunikation (Phase 1), Abholung und Abholberechtigte (Familienmodell), Offene Ganztagsschule (OGS) mit Anwesenheit und Abholzeiten (FA-510, vorgezogen auf Phase 2), Berichtszeugnisse und Lernentwicklung in der Schuleingangsphase (FA-610, vorgezogen auf Phase 2), Notfallinformationen (Phase 2), Schulanmeldung (Modul 34 in der Grundschulvariante), begründete Empfehlung für die weiterführende Schule ⚑ prüfen |
| Im Pilot nicht benötigt (bleibt im Endausbau) | Oberstufe, Kurswahlen und Klausurplan (FA-308, FA-602), Abitur (FA-608), Berufsorientierung (FA-2603), Klausurmodus der Geräte |
| Aufnahmeverfahren | Grundschule NRW: Anmeldung im Herbst, freie Schulwahl (Schulbezirke nur nach Festlegung des Trägers), bei Überhang Kriterien nach AO-GS mit Losverfahren, Schuleingangsuntersuchung ⚑ prüfen |
| Vertretung | auch in der Grundschule zentral („Schule von acht bis eins“: Betreuung statt Unterrichtsausfall ⚑ prüfen); Regel „nie Entfall in Klasse 1–4“ als Standard |
| Geräte | Android zuerst (Tablets im Unterricht), Test mit Android-Emulator |

## Bewusste Abgrenzungen

- **Keine zertifizierte Alarmierung:** SchulPerfekt ist ein Lage- und Kommunikationssystem und bindet Alarmanlagen und Alarm-Apps an (Haftung, Normen wie DIN VDE V 0827 ⚑ prüfen).
- **Kein Nachbau des Landesprogramms:** amtliche Statistik und Laufbahn werden über die Landesschnittstellen bedient, nicht ersetzt, solange das Land es vorschreibt.
- **Keine Personalakte, keine Besoldung.**
- **Netzwerk-Infrastruktur** (Firewall, Druckserver, Filterdienst) wird angebunden, nicht nachgebaut. Geräteverwaltung ist Teil von SchulPerfekt (Modul 15) und wird selbst umgesetzt (eigene Geräte-App, Android zuerst), nicht über ein Fremd-MDM.
