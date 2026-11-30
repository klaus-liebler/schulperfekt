# Modul 21 – Dokumente, Akte und Archiv

Modul 21 der [Anforderungen](../README.md). Anwendungsfälle (UC-21nn) und funktionale Anforderungen (FA-21nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-2101 | Schulbescheinigung, Bescheinigung für Kindergeld/BAföG/Fahrkarte per Klick oder Selbstabruf | Sekretariat / Schüler/innen | per Portal zustellen | 1 |
| UC-2102 | Serienbrief aus Vorlage an Zielgruppe (mit QR-Code „diesen Brief übersetzen“) | Sekretariat | Versand dokumentieren | 1 |
| UC-2103 | Digitale Schülerakte: alle Dokumente einer Person mit Aufbewahrungsfrist | Sekretariat | abgelaufene Dokumente zur Löschung vorschlagen | 2 |
| UC-2104 | Eingangspost scannen, zuordnen und als Aufgabe verteilen | Sekretariat | Bearbeitung verfolgen | 3 |
| UC-2105 | Eigenes Signaturzertifikat erzeugen: Schlüsselpaar entsteht im Browser, SchulPerfekt stellt das Zertifikat aus; Sperren bei Geräteverlust | Lehrkraft / Sekretariat / Schulleitung | Probesignatur ausführen | 1 |
| UC-2106 | Dokument, das das System verlässt, im Browser signieren (Bescheid, Bescheinigung); Empfänger prüfen die Signatur über QR-Code bzw. Prüfseite. Nachrichten innerhalb von SchulPerfekt (App, Portal) werden nicht signiert (Klaus, 23.11.2026) | Beschäftigte / Eltern | Versand freigeben | 1 |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-2101 | Dokumentvorlagen (Briefe, Bescheinigungen) mit Platzhaltern aus historisch korrekten Stammdaten; PDF-Erzeugung | Muss | 1 |
| FA-2102 | Jeder Brief an Familien mit QR-Code „Translate this letter in your language“; jede Mail mit Übersetzungslink | Muss | 1 |
| FA-2103 | Dokumentarchiv mit SHA-256-Prüfsumme, Aufbewahrungsfristen je Dokumentart (Landesprofil ⚑ prüfen) und Löschvorschlägen | Muss | 1 |
| FA-2104 | Selbstabruf von Standardbescheinigungen (Schulbescheinigung) durch Eltern/Schüler/innen | Soll | 2 |
| FA-2105 | Digitale Schülerakte als Sicht auf alle Dokumente und Vorgänge einer Person, nach Rechten gefiltert | Soll | 2 |
| FA-2106 | Wissensbasis/Wiki für Kollegium (Abläufe, Konzepte, Hinweise) mit Leserechten und Verknüpfung aus der Hilfe | Soll | 2 |
| FA-2107 | **Jedes Dokument, das SchulPerfekt verlässt** (PDF-Briefe, Bescheide, Bescheinigungen, Zeugnisse, Unfallanzeigen, Meldungen und Exporte an Behörden und Träger), trägt eine kryptografische Signatur (Vorgabe Klaus, 22.11.2026); der Postausgang (FK-00) lehnt unsignierte Dokumente ab. **Nachrichten und Elternbriefe innerhalb von SchulPerfekt** (App, Portal, Benachrichtigungen dazu) **werden nicht signiert** (Klaus, 23.11.2026: „Solange die Kommunikation innerhalb des Systems bleibt, braucht man das nicht“) | Muss | 1 |
| FA-2108 | **Zertifikatsverwaltung in der Anwendung:** schuleigene Zertifizierungsstelle (Stamm- und Ausstellerzertifikat), Oberfläche zum Beantragen, Ausstellen, Verlängern und Sperren von Nutzerzertifikaten, Sperrliste und Statusabfrage, Protokoll jeder Ausstellung | Muss | 1 |
| FA-2109 | **Privater Schlüssel verlässt den Rechner nie:** Schlüsselpaar wird im Browser erzeugt (WebCrypto, nicht exportierbar, im Browserprofil gespeichert); an den Server geht nur der Zertifikatsantrag mit dem öffentlichen Schlüssel; je Gerät/Browser ein eigenes Zertifikat | Muss | 1 |
| FA-2110 | Signieren im Browser: der Server bereitet das Dokument vor und liefert nur den zu signierenden Prüfwert (PDF: PAdES-Signaturattribute), der Browser signiert mit dem Nutzerschlüssel, der Server bettet die Signatur ein; Serienbriefe werden in einem Schritt als Stapel signiert | Muss | 1 |
| FA-2111 | Automatisch erzeugte Dokumente ohne handelnde Person (Zugangsbriefe, Berichte, Meldungen aus Nachtläufen) tragen ein **Schulsiegel**: Zertifikat der Schule, dessen Schlüssel nur auf dem Server liegt und diesen nie verlässt (bestätigt von Klaus, 22.11.2026) | Muss | 1 |
| FA-2112 | Prüfbarkeit für Empfänger: QR-Code und Prüfadresse auf jedem Dokument, öffentliche Prüfseite (Signatur gültig, wer, wann, Dokument unverändert), veröffentlichtes Stammzertifikat der Schule bzw. des Trägers | Muss | 1 |
| FA-2113 | Grenzen werden erklärt: die Signatur weist Herkunft und Unverändertheit nach, ist aber **keine qualifizierte elektronische Signatur** (eIDAS) und ersetzt keine gesetzliche Schriftform; wo das Landesrecht Schriftform verlangt, bleibt der Papierweg ⚑ prüfen | Muss | 1 |
| FA-2114 | Optional: Zertifikate von außen (Träger-PKI, Smartcard über ein Hilfsprogramm) können statt der schuleigenen Zertifizierungsstelle eingebunden werden | Kann | 3 |

## Umsetzungsstand (23.11.2026)

| Anforderung | Stand |
| --- | --- |
| FA-2107 | Jedes erzeugte PDF trägt das **Schulsiegel als eingebettete PAdES-Signatur** (CMS, SHA-256, ECDSA P-256, Zertifikat der Schul-CA); jede Änderung am PDF macht sie ungültig, jedes PDF-Programm zeigt das an. Die Prüfseite `/pruefen/{code}` prüft die eingebettete Signatur gegen die Schul-CA (Signaturwert, Abdeckung des ganzen Dokuments, Aussteller) und zusätzlich die gespeicherten Signaturen. **Offen:** persönliche Browser-Signaturen (FA-2108 ff.) zusätzlich in das PDF einbetten (zweistufige CMS-Erstellung mit dem Schlüssel im Browser); sie sind bisher gespeichert und auf der Prüfseite prüfbar |
| FA-2113 | Hinweis „keine qualifizierte elektronische Signatur“ auf jedem Dokument und auf der Prüfseite |
