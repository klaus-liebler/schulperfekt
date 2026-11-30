# Ziel, Umfang und Quellen

SchulPerfekt ist eine offene, selbst betreibbare Plattform für das ganze Schulleben: Verwaltung, Unterrichtsorganisation, Pädagogik, Kommunikation, Sicherheit, Gebäude und Schulträger. Sie soll den Funktionsumfang gängiger Schulplattformen abdecken und dort besser sein, wo heutige Schulen zwischen mehreren Programmen hin und her kopieren (Schulverwaltung, Stundenplan, Klassenbuch, Elternkommunikation, Notfall-App, Excel-Listen).

Dieses Dokument beschreibt den **Endausbau**. Es ist Schritt 1 (Anforderungen) vor Datenmodell, Architektur, Fahrplan und klickbarem Prototyp, nach dem Vorbild von VhsPerfekt (`docs/spezifikation/`). Die Fachkonzepte (Schritt 2) liegen in [`fachkonzepte/`](fachkonzepte/README.md).

**Leitbild in fünf Sätzen**

1. **Daten entstehen einmal** und fließen durch alle Abläufe: Eine Krankmeldung der Eltern landet im Klassenbuch, in der Fehlzeitenstatistik, im Zeugnis und im Evakuierungslagebild, ohne dass jemand sie abtippt.
2. **Das System schlägt vor, der Mensch entscheidet:** Vertretungsplan, Klausurtermin, Zeugnisentwurf, Unfallanzeige werden vorbereitet und mit einem Klick freigegeben. Jede Automatik wird protokolliert.
3. **Einfach für alle Rollen:** Lehrkräfte erfassen Anwesenheit in fünf Sekunden auf dem Handy, Eltern melden ihr Kind in drei Schritten krank, das Sekretariat sieht morgens eine geordnete Liste dessen, was zu tun ist.
4. **Datenschutz als Grundregel:** feingranulare Rechte, besonders geschützte Gesundheits- und Förderdaten, Protokoll jedes Zugriffs auf sensible Daten, KI nur mit pseudonymisierten Daten oder lokal.
5. **Offen und landesneutral:** Open Source, selbst hostbar beim Schulträger oder kommunalen Rechenzentrum, Landesrecht (Schlüsseltabellen, Zeugnisformulare, Statistik) als austauschbares Landesprofil. Pilotprofil ist **NRW** (Pilotschule: vierzügige Grundschule im fiktiven Ort Lindenbrück); Baden-Württemberg bleibt als zweites Profil vorbereitet.

**Quellen.** Ideengeber sind der Chat vom 22.11.2026 (KI-generiert, Inhalte und Marktangaben **nicht verifiziert**), VhsPerfekt (Bedienkonzepte, Datenregeln, Automatisierung mit Protokoll) und öffentlich bekanntes Wissen über Schulverwaltung in NRW (Pilot-Landesprofil). Rechtliche Vorgaben (z. B. Klausurhöchstzahlen, Mehrarbeitsregeln, Aufbewahrungsfristen, Statistikfelder) sind hier bewusst **als konfigurierbare Regeln** formuliert und vor der Umsetzung gegen die geltende Fassung zu prüfen: für den Pilot NRW (SchulG NRW, AO-GS, APO-SI, APO-GOSt, VO-DV I/II, BASS), für Baden-Württemberg als zweites Profil (SchG BW, Grundschulordnung, Notenbildungsverordnung, Verwaltungsvorschriften zum Datenschutz an Schulen ⚑ prüfen). Solche Stellen sind mit „⚑ prüfen“ markiert.

## Kennzeichnungen

- **Prio:** Muss (Kern des jeweiligen Moduls), Soll (deutlicher Mehrwert, nächste Stufe), Kann (optional, Ausbau).
- **Phase:** 0 bis 4, siehe [Phasenplan](09-phasenplan-und-pilot.md#phasenplan). Die Analyse und das Datenmodell decken den Endausbau ab; was später kommt, wird so weit berücksichtigt, dass es ohne Umbau möglich ist.
- **IDs:** Anwendungsfälle `UC-mnn`, funktionale Anforderungen `FA-mnn`, jeweils mit `m` = Modulnummer. Nichtfunktionale Anforderungen `NFA-nn`. IDs werden nie neu vergeben.
- **★** markiert Funktionen, die nach unserem Kenntnisstand über bekannte Schulmanagement-Programme und übliche Einzelprodukte hinausgehen (Alleinstellungsmerkmal).
