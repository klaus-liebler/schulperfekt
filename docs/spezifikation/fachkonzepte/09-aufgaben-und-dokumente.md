# FK-09 Aufgaben, Automatik und Dokumente

Stand: 22.11.2026 · Entwurf 1

## Kurzfassung

Aufgaben entstehen aus Regeln, landen im Korb einer Gruppe, schließen sich selbst, wenn ihr Anlass entfällt, und eskalieren nach Frist
(Modell aus VhsPerfekt). Jede Automatik ist ein protokollierter Vorgang und erscheint gruppiert unter „Heute automatisch erledigt“, mit
Rückgängig, wo das geht. Der Zeitplaner führt Nachtläufe mit eigenem Laufprotokoll aus. Dokumente (Briefe, Bescheide, Bescheinigungen)
werden aus Vorlagen mit historisch korrekten Daten erzeugt, mit Prüfsumme archiviert und nie verändert; jeder Brief an Familien trägt
den QR-Code „Translate this letter in your language“.

## Bezug

- UC-2001 bis UC-2004, UC-2101, UC-2102, UC-2105, UC-2106 (Signatur); FA-2107 bis FA-2113; FA-2001 bis FA-2003, FA-2101 bis FA-2103 (FA-2004, FA-2005, FA-2104 bis FA-2106 Phase 2); vorbereitet für Phase 3: Wartungs- und Prüffristen (FA-1008), Reparatur (FA-1009), Auslagen mit Belegarchiv (FA-1616, FA-1617)
- alle Wirkungsketten mit Fristen (W1, W5, W11); benachbart: [FK-00](00-grundlagen.md), [FK-11](11-bedienhilfen.md) („Was als Nächstes?“)

## Begriffe

| Begriff | Bedeutung |
| --- | --- |
| Aufgabenregel | Typ, Auslöser (Ereignis oder Zeitplan), Prüfbedingung, zuständige Gruppe, Bereichsbezug, Fälligkeitsformel, Eskalationsfrist, Ziel (Sprung in die Maske) |
| Aufgabe | Typ, Bezug (Kind, Nachricht, Abwesenheit …), Korb, bearbeitende Person, Status, Fälligkeit, Schlüssel gegen Doppelanlage |
| Korb | Gruppe (Sekretariat, Klassenleitung 7b, Schulleitung, Systemverwaltung) oder Person |
| Abwesenheitsvertretung | Person, Zeitraum, vertretende Person für Körbe und persönliche Aufgaben |
| Automatik | Vorgang mit Handelnder = Regel (FK-00 R7) |
| Nachtlauf | zeitgesteuerter Lauf (Fristen, Abgleich, Erinnerungen, Volljährigkeit, Löschvorschläge) mit Laufprotokoll |
| Dokumentvorlage | Dokumentart, Text mit Platzhaltern, Stichtagsregel, Versionen |
| Dokument | erzeugtes PDF mit aufgelösten Daten, Prüfsumme, Archivfrist |

## Fachliches Datenmodell

| Gegenstand | Wichtige Angaben | Zeitlichkeit |
| --- | --- | --- |
| Aufgabenregel | siehe Begriffe; aktiv je Schule, Schulregel für Fristen | bitemporal |
| Aufgabe | Regel, Schlüssel, Bezug, Korb, Status, Fälligkeit, Dringlichkeit | Ereignisse (Statuswechsel) |
| Abwesenheitsvertretung | Person, Zeitraum, Vertretung | bitemporal |
| Automatikeintrag | Vorgang, Regel, Gruppe für die Anzeige, Umkehrbarkeit, rückgängig gemacht durch | Ereignis (Teil des Protokolls) |
| Lauf (Zeitplaner) | Art, Start, Ende, Ergebnis, Anzahl, Fehler | Ereignis |
| Dokumentvorlage | Art, Version, Text, Platzhalter, Stichtagsregel, Sprache | bitemporal |
| Dokument | Vorlage(nversion), Bezug, Stichtag, aufgelöste Daten, PDF, SHA-256, Archivfrist, Neuausstellung von | eingefroren |

## Aufgaben

Lebenszyklus (wie VhsPerfekt):

1. **Offen im Korb:** Die Regel erzeugt die Aufgabe einmal je Anlass (Schlüssel, z. B. `Nachfrage:2027-09-14:Person-…`).
2. **In Bearbeitung:** Person übernimmt oder bekommt sie zugewiesen.
3. **Erledigt:** durch die Aktion im Ziel, oder **automatisch geschlossen**, weil die Prüfbedingung nicht mehr zutrifft (Krankmeldung ging ein).
4. **Eskaliert:** nach Eskalationsfrist zusätzlich im Korb der Schulleitung, bleibt bei der bisherigen Gruppe.

Aufgabenregeln in Phase 0–1 (Auswahl):

| Regel | Auslöser | Korb | Schließt sich, wenn |
| --- | --- | --- | --- |
| Unerklärtes Fehlen | FK-07 R6 | Sekretariat | Erklärung eingeht |
| Zugangsbrief drucken | Konto vorbereitet | Klassenleitung / Sekretariat | Brief gedruckt oder Konto aktiv |
| Pflichtmerkmal fehlt (Masernschutz) | Aufnahme, Nachtlauf | Sekretariat | Merkmal erfasst |
| Rücklauf offen nach Frist | Frist der Nachricht | Absender | alle Kinder erfüllt oder Rücklauf geschlossen |
| Entschuldigung zu prüfen | Entschuldigung eingereicht | Klassenleitung | entschieden |
| Beurlaubung zu entscheiden | Antrag | zuständige Rolle | entschieden |
| Neue Wünsche prüfen | Regel bestätigt (FK-05) | Vertretungs-/Stundenplanung | angenommen/verworfen |
| Vertretung ohne Kenntnisnahme | 15 min vor Stunde | Vertretungsplanung | Kenntnisnahme |
| Kontaktänderung übernehmen | Antrag der Eltern | Sekretariat | entschieden |
| Ereignisverarbeitung gescheitert | FK-00 R9 | Systemverwaltung | erneut verarbeitet |

Ab Phase 3 kommen ohne neues Aufgabenmodell hinzu: **Prüf-/Wartungsfrist fällig** (Auslöser Frist je Objekt, Korb Sammlungsleitung, Eskalation an Schulleitung, schließt sich mit Prüfprotokoll; bei überfälliger Frist optional Sperre des Objekts als Automatik), **Reparatur verfolgen** (Defektmeldung, schließt sich mit Freigabe nach Reparatur), **Auslage freigeben** (Freigabeweg nach Grenzbetrag) und **Geldeingang bestätigen** (Erinnerung an die einreichende Person nach Frist, FA-1616). Fristen je Objekt sind wiederkehrende Fristen (Intervall ab letzter Erledigung oder fester Termin); der Nachtlauf erzeugt daraus Aufgaben mit Schlüssel `Frist:<Objekt>:<Fristart>:<Fälligkeit>`.

Regeln:

- **R1** Eine Aufgabe ist für alle sichtbar, die Rolle und Bereich des Korbs haben; der Bereich wird aus dem Bezug abgeleitet (Aufgabe zu einem Kind der 7b → Klassenleitung 7b).
- **R2** Die Prüfbedingung wird nach jedem relevanten Ereignis und im Nachtlauf erneut ausgewertet; jede automatische Schließung ist ein Automatikeintrag.
- **R3** Abwesenheitsvertretung (UC-2003): Während der Abwesenheit sieht die Vertretung persönliche Aufgaben und Körbe; Vorgänge tragen „im Auftrag von“.
- **R4** Aufgaben enthalten nie mehr Personendaten als der Korb sehen darf; Bezug wird beim Öffnen nach Rechten aufgelöst.

## „Heute automatisch erledigt“ (FA-2002, UC-2004)

Startseite für Sekretariat und Schulleitung: Automatik des Tages gruppiert nach Regel („14 Nachfragen an Eltern versendet, 11 durch
Krankmeldung erledigt“, „3 Erinnerungen an Rückläufer“). Je Eintrag:

| Umkehrbarkeit (FK-00) | Anzeige |
| --- | --- |
| umkehrbar | Schaltfläche „Rückgängig“ (erzeugt Gegenvorgang) |
| nur korrigierbar | Sprung zur Korrektur |
| nach außen wirksam | Hinweis „bereits versendet“, kein Rückgängig |

## Zeitplaner (FA-2003)

Nachtläufe in Phase 0–1: Fristen und Eskalationen, Volljährigkeit, Geschwister mit auslaufendem Nachweis, Erinnerungen (Rückläufer,
Entschuldigungen), Abgleich Landesprogramm (wenn eingerichtet), Konten sperren nach Übergangsfrist, Löschvorschläge (Archiv).
Jeder Lauf hat ein Laufprotokoll; ein gescheiterter Lauf erzeugt eine Aufgabe für die Systemverwaltung. Löschläufe laufen zuerst als
Trockenlauf mit Bericht und brauchen eine Freigabe (Querschnitt „Trockenlauf als allgemeines Muster“).

## Dokumente

Stichtagsregeln (wie VhsPerfekt Baustein 3):

| Dokumentart (Phase 1) | Inhalt zum Stichtag | Versandanschrift |
| --- | --- | --- |
| Schulbescheinigung | Ausstellungsdatum (Klasse, Schuljahr) | aktuell |
| Bescheid Beurlaubung | Entscheidungsdatum | aktuell, an alle Zustellberechtigten |
| Elternbrief (Papier) | Versanddatum der Nachricht | aktuell je Haushalt |
| Zugangsbrief | Erzeugungsdatum | – (wird ausgehändigt) |
| Bericht Trockenlauf | Laufzeitpunkt | – |
| Beleg (Auslage, ab Phase 3) | eingereichtes Original (Foto/PDF/E-Rechnung) unverändert, erkannte und bestätigte Angaben getrennt | – |
| Prüfprotokoll (Sammlung, ab Phase 3) | Prüfdatum, mit Foto | – |

Regeln:

- **R5** Ein Dokument wird einmal erzeugt und archiviert (PDF, aufgelöste Daten, SHA-256); ein Nachdruck liefert das Original. Neuausstellung nur bewusst, mit Grund und Vermerk „Neuausstellung vom …“.
- **R6** Jeder Brief an Familien trägt den QR-Code „Translate this letter in your language“, der auf eine Übersetzungsseite für genau dieses Dokument führt (Zugang über Prüfwert, ohne Anmeldung, befristet); jede Mail einen Übersetzungslink (FA-2102).
- **R7** Platzhalter lösen gegen die Daten zum Stichtag auf (bitemporale Abfrage); die Briefkopfdaten der Schule (Leitung, Anschrift, Logo) sind ebenfalls versioniert.
- **R8** Archivfristen je Dokumentart kommen aus dem Landesprofil (⚑ prüfen); abgelaufene Dokumente werden zur Löschung vorgeschlagen, nicht automatisch gelöscht.
- **R9** Serienbriefe (UC-2102) sind Massenvorgänge mit Vorschau (FK-00 R11), je Haushalt zusammengefasst (FK-02).
- **R10** Belege werden wie Dokumente archiviert (Original, SHA-256, Aufbewahrungsfrist nach Vorgabe des Trägers ⚑ prüfen, FA-1617); die Prüfsumme dient zugleich der Dublettenerkennung „gleicher Beleg zweimal“. Bankverbindungen für Erstattungen sind keine Dokumentangaben, sondern getrennt gespeicherte Personenangaben der Kategorie „sensibel“ (FA-1618).

## Signatur

Vorgabe Klaus (22.11.2026): **Alles, was nach außen geht, ist kryptografisch signiert** (FA-2107). Technik siehe
[`architektur.md`](../architektur.md#signatur-und-zertifikate).

| Gegenstand | Wichtige Angaben | Zeitlichkeit |
| --- | --- | --- |
| Zertifizierungsstelle | Schule (oder Träger), Stamm- und Ausstellerzertifikat, Gültigkeit | bitemporal |
| Nutzerzertifikat | Person, Gerät/Browser-Bezeichnung, öffentlicher Schlüssel, Zertifikat, gültig von/bis, Status (aktiv, gesperrt mit Grund) | bitemporal (Status) |
| Schulsiegel | Schule, Zertifikat, Schlüssel nur auf dem Server | bitemporal |
| Signatur | Dokument bzw. Nachricht, Zertifikat, Zeitpunkt, Art (persönlich, Schulsiegel, Übung), Prüfwert | Ereignis (Teil des eingefrorenen Dokuments) |

- **R11** Der Postausgang (FK-00) nimmt nur signierte Ausgänge an. Persönlich signiert wird, was eine Person verantwortet (Bescheid, Bescheinigung, Elternbrief, Zeugnis); automatische Ausgänge ohne handelnde Person tragen das Schulsiegel (FA-2111).
- **R12** Der private Schlüssel einer Person entsteht im Browser und verlässt ihn nie (FA-2109); SchulPerfekt speichert nur Zertifikat und öffentlichen Schlüssel. Je Gerät und Browser gibt es ein eigenes Zertifikat.
- **R13** Ein Zertifikat beantragt die Person selbst (UC-2105); ausgestellt wird es nach Prüfung der Rolle automatisch für Beschäftigte mit Versandrechten, für andere nur durch Schulleitung oder Systemverwaltung. Sperren kann die Person selbst, die Schulleitung und die Systemverwaltung; jede Ausstellung und Sperrung ist ein Vorgang im Protokoll.
- **R14** Wer kein gültiges Zertifikat auf dem aktuellen Gerät hat, sieht „Senden“ gesperrt mit Grund und Abhilfe („Bitte zuerst auf diesem Gerät ein Signaturzertifikat erzeugen – 1 Minute“), nicht einen Fehler nach dem Klick (FK-00 R12).
- **R15** Eine Signatur bezieht sich auf das eingefrorene Dokument (R5); eine Neuausstellung wird neu signiert. Sperrt man ein Zertifikat später, bleiben vorher erstellte Signaturen gültig (Zeitpunkt der Signatur vor der Sperrung).
- **R16** Jedes signierte Dokument trägt QR-Code und Prüfadresse (FA-2112); die Prüfseite zeigt ohne Anmeldung nur: gültig ja/nein, ausstellende Schule, Rolle bzw. Funktion der signierenden Person (Name nach Schulregel), Zeitpunkt, unverändert ja/nein; keine weiteren Personendaten.
- **R17** Die Oberfläche erklärt die Grenze: keine qualifizierte elektronische Signatur, kein Ersatz der Schriftform (FA-2113).

Folgeschritt nach dem Erzeugen des Zertifikats: „Probesignatur ausführen“; nach dem Signieren: „Versand freigeben“ (UC-2106).
Signieren wird Teil der Touren für Sekretariat, Klassenleitung und Schulleitung (FK-11).

## Rollen und Rechte

| Tätigkeit | Sekretariat | Schulleitung | Klassenleitung | Lehrkraft | Systemverwaltung |
| --- | --- | --- | --- | --- | --- |
| Körbe | Sekretariat | Schulleitung + Eskalation | Klasse | persönlich | Systemverwaltung |
| Aufgabenregeln konfigurieren | nein | Fristen (Schulregel) | nein | nein | technisch |
| Automatik rückgängig | eigener Bereich | ja | nein | nein | nein |
| Dokumentvorlagen pflegen | ja | ja | nein | nein | nein |
| Dokumente erzeugen | ja | ja | Klasse (Briefe) | eigene Lerngruppen (Briefe) | nein |

## Bedienung

- Körbe mit Zählern im Menü; Aufgaben mit Sprung ins Ziel und Folgeschritt „nächste Aufgabe“ (UC-2002).
- Aufgaben speisen „Was als Nächstes?“ (FK-11).
- Leerer Korb: „Alles erledigt. Heute automatisch erledigt: 25 Vorgänge“ mit Link.

## Grenzfälle und Beispiele

- Krankmeldung und Nachfrage kreuzen sich (Krankmeldung um 9:31, Nachfrage um 9:30): Aufgabe schließt sich automatisch, die Nachfrage ist versendet (nach außen wirksam); die Eltern sehen in der App „Danke, Ihre Krankmeldung ist da“ statt der offenen Frage.
- Sekretariatskraft im Urlaub: Vertretung sieht den Korb (R3), Eskalation läuft unverändert.
- Schulleitung wechselt am 01.02.: Bescheinigungen vom Januar zeigen im Nachdruck die alte Leitung (R7), neue die neue.

## Entscheidungen und offene Punkte

- Genehmigungsketten und Formular-Baukasten (FA-2004, FA-2005) folgen in Phase 2; Aufgabenregeln sind bis dahin fest programmiert und nur in Fristen einstellbar.
- Bestätigt (Klaus, 22.11.2026): Schulsiegel als Server-Schlüssel für automatische Ausgänge (FA-2111), weil dort keine Person im Browser signieren kann.
- ⚑ prüfen: Aufbewahrungsfristen je Dokumentart (Pilot NRW: VO-DV I; BW: VwV Datenschutz an Schulen ⚑).
