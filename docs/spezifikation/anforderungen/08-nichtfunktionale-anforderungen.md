# Nichtfunktionale Anforderungen

| ID | Bereich | Anforderung |
| --- | --- | --- |
| NFA-01 | Lizenz | Open Source (Lizenz zu entscheiden, z. B. AGPL-3.0 oder EUPL-1.2), keine kostenpflichtigen Pflichtmodule |
| NFA-02 | Betrieb | Selbst hostbar per Container (docker compose), Konfiguration über Umgebungsvariablen; Betrieb beim Schulträger oder kommunalen Rechenzentrum; Server in der EU |
| NFA-03 | Mengen | Eine Schule bis 2.000 Schüler/innen und 200 Beschäftigte; eine Installation bis 100 Schulen (Träger) |
| NFA-04 | Lastspitzen | Morgens 6:30–8:00 Uhr: 30 % aller Eltern gleichzeitig (Krankmeldung, Vertretungsplan); Notfall: alle Lehrkräfte binnen 30 s |
| NFA-05 | Antwortzeit | Masken unter 1 s (95 %), Anwesenheit speichern unter 300 ms, Vertretungsvorschlag für einen Tag unter 60 s |
| NFA-06 | Verfügbarkeit | Schultage 6–18 Uhr 99,5 %; Notfallfunktion mit eigener, schlanker Auslieferung und Offline-Cache |
| NFA-07 | Sicherheit | OWASP ASVS Stufe 2, Zwei-Faktor für Beschäftigte, CSP ohne Inline-Skripte, Verschlüsselung im Transport und für besondere Kategorien at rest |
| NFA-08 | Datenschutz | DSGVO, Landesrecht (Pilot NRW: SchulG, VO-DV I/II; BW: SchG, LDSG, VwV Datenschutz an Schulen ⚑ prüfen), Datenschutz-Folgenabschätzung je Modul mit besonderen Kategorien vorbereitet |
| NFA-09 | KI-Recht | Anforderungen der KI-Verordnung (EU) für den Bildungsbereich beachten, insbesondere keine Hochrisiko-Nutzungen ohne Konformität (z. B. Bewertung von Lernergebnissen) ⚑ prüfen |
| NFA-10 | Barrierefreiheit | BITV 2.0 / WCAG 2.2 AA |
| NFA-11 | Mobil | Responsive PWA, nutzbar ab 360 px Breite, installierbar, Push |
| NFA-12 | Sicherung | tägliche Sicherung, getestete Wiederherstellung, Wiederherstellung einer einzelnen Schule |
| NFA-13 | Erweiterbarkeit | Landesprofile, Adapter und Module ohne Änderung des Kerns ergänzbar |
| NFA-14 | Nachvollziehbarkeit | Protokolle unveränderlich (Anhängen mit Prüfsumme), Aufbewahrung konfigurierbar |
| NFA-15 | Qualität | automatisierte Tests für Rechte und Grenzfälle, Browserprüfung der Oberfläche, Architekturtests für Datenregeln |
| NFA-16 | Sprache | Fachcode auf Deutsch (Konvention aus VhsPerfekt). Oberfläche Deutsch, wählbar auch Englisch, Spanisch, Arabisch (rechts nach links) und Ukrainisch (Sprachpakete nach coreperfect WK-701 ff., Wahl je Konto, Cookie oder Browser). Umgestellt sind Kopf, Menü, Befehlssuche und Anmeldung; Seiteninhalte und die App folgen schrittweise. Formate, Dokumente und Protokoll bleiben deutsch. |
| NFA-17 | Datenbank | PostgreSQL für Mehrschulbetrieb; Schema mit Migrationen ab dem ersten Produktivbetrieb |
| NFA-18 | Massenvorgänge | Trockenlauf des Schuljahreswechsels für eine Schule mit 2.000 Schüler/innen unter 5 Minuten (Entscheidung 22.11.2026, Fachkonzept FK-03) |
| NFA-19 | Signatur | Signaturen nach anerkannten Formaten (PDF: PAdES-B-B/-B-T, Mail: S/MIME, Nachrichten: JWS/CMS), Algorithmen nach BSI TR-02102 (z. B. ECDSA P-256 mit SHA-256) ⚑ prüfen; private Nutzerschlüssel nicht exportierbar im Browser; Schlüssel der Zertifizierungsstelle getrennt vom Anwendungsserver gesichert |
| NFA-20 | Pseudonyme | Kurzkennungen von Personen und Gegenständen in Protokollen, Postausgang und Anzeigen werden aus einem kryptografischen Hash der vollen Id gebildet (SHA-256, 10 Hex-Zeichen), nie aus einem Präfix der Id – bei UUIDv7 ist der Präfix nur der Zeitstempel und bei Massenvorgängen für viele Empfänger gleich (Befund aus VhsPerfekt, 22.11.2026) |
| NFA-21 | Robust gegen fehlerhafte Daten | Vorgabe Klaus (22.11.2026): Pläne und Stammdaten sind nie perfekt aktuell. SchulPerfekt darf deshalb **nichts Wichtiges nur deshalb verhindern, verbergen oder von selbst auslösen, weil die Datenbank es so sagt**. (1) Was vor Ort beobachtet wird, geht vor dem Datenstand: Ein krank gemeldetes Kind, das doch da ist, wird als anwesend erfasst; ein Kind, das ohne Meldung fehlt, wird als fehlend erfasst und nachgefragt. (2) Widersprüche zwischen Datenstand und Beobachtung werden angezeigt, an die Zuständigen gemeldet und protokolliert, nie stillschweigend aufgelöst (z. B. Krankmeldung trotz Anwesenheit → Hinweis an Klassenleitung und Eltern). (3) Automatik aus Plänen, deren Fehler schaden könnten, erscheint als Vorschlag, den ein Mensch annimmt (z. B. Prüfungsmodus, FA-1511); handeln können die Zuständigen jederzeit auch ohne Plan. (4) Im Notfall zeigt SchulPerfekt immer alle hinterlegten Kontakte und alle möglicherweise Anwesenden; Ableitungen aus dem Datenstand (z. B. wer laut Wechselmodell gerade zuständig ist, wer laut Klassenbuch da ist) werden nur hervorgehoben, nie als Filter verwendet. (5) Tests prüfen diese Fälle ausdrücklich mit absichtlich falschen Daten |

### Sicherheit und Betrieb: Umsetzung des Zielbilds

Das Zielbild und die Anforderungen `WK-…` gelten gemeinsam für alle Systeme auf Basis von coreperfect
([Anforderungen](https://github.com/klaus-liebler/coreperfect/blob/main/docs/sicherheit-und-betrieb/anforderungen.md)). Hier stehen
nur die Lücken von SchulPerfekt; der Stand je WK-Nummer steht in [sicherheit-und-betrieb.md](../../sicherheit-und-betrieb.md).

| ID | Bereich | Anforderung |
| --- | --- | --- |
| NFA-22 | Netz | Verwaltung in der Anwendung auf Netze beschränkbar (`Sicherheit:VerwaltungNetze`, Standard aus); Elternportal, Apps und Geräteanmeldung bleiben erreichbar (WK-106). |
| NFA-23 | Webschutz | HSTS, CSP ohne Inline-Skript mit `frame-ancestors`, nosniff, Referrer- und Permissions-Policy in der Anwendung; Rate-Limit je IP für Anmeldung, Zugangsbriefe, öffentliche Seiten und Schnittstellen; Upload-Prüfung nach Dateisignatur, CSV-Formelschutz, XML ohne DTD; `server_tokens off` und `limit_req` in der nginx-Vorlage (WK-201 bis WK-203, WK-206, WK-207; konkretisiert NFA-07). |
| NFA-24 | Anmeldung | Vier-Augen-Prinzip auch für Löschläufe und Exporte, ausgewiesenes Notfallkonto, erstes Konto nur mit einmaligem Einrichtungscode (WK-314 bis WK-316). |
| NFA-25 | Verschlüsselung | Feldverschlüsselung auch für Krankmeldungen und sonderpädagogische Angaben; Schlüsselversion je Wert, Rotation im Betrieb, Schlüssel je Schule per HKDF; Schlüssel als systemd-Credential bzw. Docker Secret (WK-403 bis WK-405). |
| NFA-26 | Betroffenenrechte | Auskunft nach Art. 15 DSGVO als Gesamtexport je Person; Löschfristen je Datenart aus dem Landesprofil mit allgemeinem Löschlauf (WK-408, WK-409; konkretisiert NFA-08). |
| NFA-27 | Betriebsanbindung | Abhängigkeitsprüfung in der CI, Logs wahlweise als JSON, OpenTelemetry (OTLP), `/metrics` nur aus Monitoring-Netzen, `/gesund/live`, `/gesund/bereit` (mit Datenbank), `/gesund/version` (WK-505 bis WK-509). |
| NFA-28 | Prüfbarkeit | Getrenntes, hash-verkettetes Sicherheitsprotokoll mit SIEM-Weiterleitung, Rolle „Revision“, Sicherheitsbericht, Rollen-Rechte-Matrix aus dem Code, `security.txt`, Meldung von Lockerungen beim Start, TOM und ASVS-Checkliste (WK-510, WK-601 bis WK-605, WK-607, WK-608). |
| NFA-29 | Deploy-Kit | Deploy-Kit auf den gemeinsamen Stand bringen (WK-501). Umgesetzt 03.12.2026: Kit nur noch in coreperfect (`extern/coreperfect`). |
| NFA-30 | Bilder ohne Aufnahmeort | Jeder Dienst, der Bilder speichert (Mangel, Fundstück, Beleg, Quizbild, Monitorfolie), entfernt vorher Aufnahmeort, Gerätedaten und Anhängsel; ein Bild, das sich nicht lesen lässt, wird abgelehnt (WK-1210). Umgesetzt 22.12.2026; früher gespeicherte Bilder bleiben unverändert. |

### Umsetzungsstand NFA-21 (22.11.2026)

| Bereich | Stand |
| --- | --- |
| Klassenbuch | Krank oder abwesend gemeldetes Kind, das da ist, wird als anwesend erfasst; der Widerspruch geht als Aufgabe an Sekretariat und Klassenleitung und als Nachricht an die Eltern. Fehlt ein Kind ohne Meldung, wird es als fehlend erfasst und die Eltern werden gefragt (Nachfrage). Kinder, die laut Daten nicht in der Lerngruppe sind, lassen sich noch nicht erfassen (offen) |
| Krankmeldung | doppelte Meldung wird bestätigt statt abgewiesen, überlappende Meldungen werden zusammengeführt |
| Notfall | Personenakte zeigt immer alle Kontakte, laut Wechselmodell Zuständige nur hervorgehoben. Lagebild (23.11.2026): jedes Kind steht genau einmal darin, Krankgemeldete und als fehlend Erfasste als „vielleicht da“; gemeldete Anzahlen, die nicht zur Erwartung passen, werden gezeigt statt abgelehnt |
| Ganztag | Abweichende Abholung bzw. allein nach Hause nur mit Begründung, dann Nachricht an die Eltern; ein Abholverbot sperrt immer. Kind ist im Ganztag, obwohl krank gemeldet: wird als „ist aber da“ angezeigt |
| Prüfungsmodus | nur von Hand durch die Lehrkraft, Beenden jederzeit; keine Automatik aus Plänen |
| Bildschirmübertragung | stimmt der Plan nicht, mit Begründung möglich, Schulleitung erhält einen Hinweis |

### Umsetzungsstand Betrieb (23.11.2026)

| Anforderung | Stand |
| --- | --- |
| NFA-12 | Nächtliche Sicherung mit `pg_dump` und anschließender Rücksicherungsprobe in eine Probe-Datenbank (Prüfsumme, Tabellen, Schemaversion, Personen), beide Läufe in der Tabelle `Sicherungslauf`, Anzeige unter „Betriebsstand“; fehlt eine geprüfte Sicherung länger als 26 Stunden, bekommt die Systemverwaltung eine Aufgabe. Lokal gegen den Entwicklungscontainer geprüft (Sicherung 1,1 MiB in 1 s, Probe 170 Tabellen in 6 s; beschädigte Datei wird erkannt). **Offen:** Wiederherstellung einer einzelnen Schule (Export/Import der Schuldaten) |
| NFA-03 | Mandantentrennung zusätzlich in der Datenbank: Row-Level Security auf allen Tabellen mit Spalte Schule, die Anwendung arbeitet in einer eigenen Rolle, die Schule kommt je Verbindung aus der Ausführung. Personen-Stammdaten haben keine Schule und bleiben über die Rechteprüfung geschützt |
| NFA-07 | Betrieb hinter nginx mit TLS; Geräte weisen sich zusätzlich mit ihrem Gerätezertifikat aus (mTLS), die Anwendung prüft, dass Token und Zertifikat zum selben Gerät gehören; weitergereichte Köpfe gelten nur aus dem Netz des Proxys |
| NFA-17 | weiter Neuaufbau aus dem Modell (nur Testdaten); Ausrollen mit `-DbNeu` sichert die alte Datenbank vorher und spielt sie zurück, wenn der Start scheitert. Seit 25.11.2026: Vorabprüfung `--datenbankstand` mit dem neuen Abbild (Neu/Aktuell/Migrierbar/Veraltet) bricht ab, bevor die laufende Version angehalten wird; Migrationsskripte `<ist>_<soll>.sql` (Prüfwerte) spielt der Start in einer Transaktion ein; beim Warten werden Container und Log beobachtet (deploy/server/README-server.md) |

### Umsetzungsstand Leistung (23.11.2026)

| Anforderung | Messung (Test `LasttestTests`, Dienstebene, Entwicklungsrechner) |
| --- | --- |
| NFA-04 | Morgenspitze: alle 537 Elternkonten der Demoschule, 64 gleichzeitig, Plan abrufen und jede zweite Familie meldet krank: gesamt 2,1 s, Median 0,25 s, p95 0,5 s |
| NFA-05 | Anwesenheit speichern: p95 48–116 ms (Ziel 300 ms); Vertretungsvorschlag für einen Tag im Test deutlich unter 60 s |
| NFA-18 | Trockenlauf mit 400 Kindern im Test unter 5 Minuten; Messung mit 2.000 Kindern offen |
