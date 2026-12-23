# Modul 32 – Bedienhilfen und integriertes Lernprogramm ★

Modul 32 der [Anforderungen](../README.md). Anwendungsfälle (UC-32nn) und funktionale Anforderungen (FA-32nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-3201 | Beim ersten Anmelden startet ein rollenpassender Einarbeitungspfad („Ihre ersten 15 Minuten als Klassenleitung“) | alle | erste Tour starten | 1 |
| UC-3202 | Geführte Tour durchlaufen: Sprechblasen zeigen an der echten Oberfläche, was anzuklicken oder einzutragen ist; es geht weiter, sobald es getan ist | alle | nächste Tour im Pfad | 1 |
| UC-3203 | In der Übungsumgebung mit Beispielschule üben, ohne echte Daten zu verändern oder Nachrichten zu versenden | alle | zurück in den Echtbetrieb | 1 |
| UC-3204 | „Was als Nächstes?“ öffnen: das System zeigt die anstehenden Schritte der Person in sinnvoller Reihenfolge mit Begründung | alle | Schritt mit einem Klick öffnen | 0 |
| UC-3205 | Kontexthilfe zu einer Seite oder einem Feld aufrufen („Was bedeutet Änderung ab Datum?“) mit Link zur passenden Tour | alle | Tour starten | 1 |
| UC-3206 | Hilfe-Assistent fragen („Wie beantrage ich eine Fortbildung?“) und direkt zur Funktion oder Tour springen | alle | Funktion öffnen | 2 |
| UC-3207 | Neue Funktion nach einem Update kennenlernen (kurzer Hinweis, Mini-Tour, „Was ist neu?“) | alle | Mini-Tour | 1 |
| UC-3208 | Schulung für das Kollegium organisieren: Touren zuweisen, Lernstand der Gruppe sehen (ohne Einzelauswertung, wenn nicht freigegeben) | Schulleitung / Systemverwaltung | Erinnerung an offene Touren | 2 |
| UC-3209 | Unklarheit melden („Hier komme ich nicht weiter“) mit automatischem Kontext (Seite, Schritt, keine Personendaten) | alle | Rückmeldung an Systemverwaltung/Projekt | 1 |
| UC-3210 | Schulung mit bis zu 20 Teilnehmenden vorbereiten: jede Person bekommt eine eigene Instanz der Demoschule mit eigener Datenbank, alle starten am selben Zeitpunkt der Vorführungswoche ([FK-14](../../fachkonzepte/14-schulungsbetrieb-instanzen-und-spielzeit.md)) | Kursleitung | Adressen verteilen, Spielzeit starten | 1 |
| UC-3211 | Während der Schulung zu einem benannten Zeitpunkt springen („Dienstag 10:10 – Räumungsübung läuft“), weiterspielen, anhalten oder in Zeitlupe laufen lassen | Kursleitung, Teilnehmende | Weiter / nächste Szene | 1 |

## Funktionale Anforderungen



Übernommen und erweitert aus VhsPerfekt (QA-10, QA-11, QA-46, QA-56, QA-57, Touren in `wwwroot/touren/*.json`, automatische Tourprüfung).

| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-3201 | **Integriertes Lernprogramm:** geführte Touren für alle wesentlichen Bedienabfolgen jeder Rolle (Lehrkraft, Klassenleitung, Sekretariat, Schulleitung, Stundenplaner, Hausmeister, Eltern, Schüler/innen, Systemverwaltung), mit Sprechblasen direkt an der echten Oberfläche; weiter, sobald der Schritt getan ist; Zurück, Überspringen, Pause, Beenden | Muss | 1 |
| FA-3202 | Touren sind Daten (deklarativ, z. B. JSON) mit Ziel über sichtbaren Text bzw. Feldbeschriftung statt technischer Selektoren; sie werden mit der Oberfläche versioniert und **automatisch in der Testpipeline durchgespielt**, damit keine Tour veraltet | Muss | 1 |
| FA-3203 | Einarbeitungspfade je Rolle (Abfolge von Touren mit Richtzeit), Fortschritt je Person gespeichert und jederzeit fortsetzbar; Abschluss mit kurzer Zusammenfassung „Das können Sie jetzt“ | Muss | 1 |
| FA-3204 | **Übungsumgebung** mit vollständiger Beispielschule (Klassen, Stundenplan, Familien, Notfallinformationen fiktiv), zurücksetzbar, ohne Wirkung nach außen (keine Mails, Anrufe, Schnittstellen), deutlich gekennzeichnet; auch im Echtbetrieb je Person erreichbar | Muss | 1 |
| FA-3205 | **„Was als Nächstes?“** als feste Schaltfläche überall: zeigt die anstehenden Schritte der angemeldeten Person geordnet nach Dringlichkeit und Ablauf (offene Aufgaben, fehlende Klassenbucheinträge, Bestätigungen, Fristen, unterbrochene Assistenten), jeweils mit Begründung und Direktsprung | Muss | 0 |
| FA-3206 | **Folgeschritte anbieten:** nach jeder abgeschlossenen Aktion passende nächste Schritte als Schaltflächen, Hauptschritt hervorgehoben (aus den Use Cases dieses Dokuments) | Muss | 0 |
| FA-3207 | **Gesperrte Aktionen erklären:** jede deaktivierte Schaltfläche und jedes gesperrte Feld nennt den Grund und, wenn möglich, was zu tun ist und wer es darf („Bitte zuerst Klasse zuordnen“, „Nur Schulleitung“) | Muss | 0 |
| FA-3208 | Assistenten für mehrschrittige Vorgänge (Schuljahreswechsel, Einsammlung, Klassenfahrt, Unfallanzeige, Neuaufnahme) mit Schrittanzeige, Zwischenspeichern und Wiederaufnahme; unterbrochene Assistenten erscheinen in „Was als Nächstes?“ | Muss | 1 |
| FA-3209 | Kontexthilfe je Seite und Feld (Fragezeichen, Tastenkürzel), Fachbegriffe im Glossar, Beispiele; Hilfetexte in einfacher Sprache und in den Portalsprachen | Muss | 1 |
| FA-3210 | Hilfeseite mit Grundprinzipien und häufigsten Abläufen je Rolle Schritt für Schritt, aus derselben Quelle wie die Touren erzeugt; Suche über Hilfe, Touren und Funktionen | Muss | 1 |
| FA-3211 | Hilfe-Assistent (KI, FA-2205) beantwortet Bedienfragen nur aus der Hilfe und der Spezifikation, nennt die Quelle und bietet die passende Tour oder Funktion an; keine Personendaten im Prompt | Soll | 2 |
| FA-3212 | „Was ist neu?“ nach Updates je Rolle, mit Mini-Touren für geänderte Abläufe; abschaltbar | Soll | 1 |
| FA-3213 | Leere Zustände erklären („Noch keine Einsammlung. So legen Sie eine an …“) und bieten den ersten Schritt an | Muss | 1 |
| FA-3214 | Rückgängig für einfache Aktionen und Vorschau vor Massenaktionen (Trockenlauf-Muster), damit Ausprobieren keine Angst macht | Muss | 1 |
| FA-3215 | Schulungsverwaltung: Touren und Pfade Gruppen zuweisen, Fortschritt nur aggregiert für Schulleitung (Einzelstand nur für die Person selbst oder mit deren Freigabe) | Soll | 2 |
| FA-3216 | Rückmeldung zur Bedienung („Hier komme ich nicht weiter“, Daumen hoch/runter je Tour) mit Seiten- und Schrittkontext ohne Personendaten; Auswertung zeigt, wo Nutzer hängen bleiben | Soll | 1 |
| FA-3217 | Dokumentation und Spezifikation in der Anwendung lesbar und je Abschnitt kommentierbar (Antworten, Status offen/erledigt, Export als Markdown), für Projekt- und Pilotphase | Soll | 1 |
| FA-3218 | Barrierearme Touren: Tastaturbedienung, Bildschirmleser-Texte, keine Zeitlimits, mobil nutzbar (Touren auch in Eltern- und Schüler-App) | Muss | 1 |
| FA-3219 | **Schulungsbetrieb mit Mehrfach-Instanzen** (Klaus, 24.11.2026): bis zu 20 Instanzen, je eigener Prozess und eigene Datenbank im gemeinsamen PostgreSQL-Container; Aufsetzen in Sekunden durch Kopie einer Vorlage; Werkzeug der Kursleitung zum Starten, Stoppen, Entfernen und gemeinsamen Steuern ([FK-14](../../fachkonzepte/14-schulungsbetrieb-instanzen-und-spielzeit.md)) | Muss | 1 |
| FA-3220 | **Spielzeit je Instanz:** anhalten, weiterlaufen, Zeitlupe (bis 0,01) und Zeitraffer (bis 100), vorwärts stellen; fachliches „heute“/„jetzt“, Fristen und zeitgesteuerte Läufe folgen der Spielzeit (FK-14 R5) | Muss | 1 |
| FA-3221 | **Sprungmarken:** benannte Zeitpunkte der Vorführungswoche mit beschriebenem Systemzustand (Krankmeldungen eingegangen, Vertretung geplant, Räumungsübung läuft …); ein Sprung ersetzt den Datenstand der Instanz durch die Vorlage der Marke, vorwärts wie rückwärts, und hält die Zeit an | Muss | 1 |
| FA-3222 | **Drehbuch läuft mit:** Szenen der Woche und der Alltag jedes Schultags entstehen automatisch, sobald die Spielzeit ihren Zeitpunkt erreicht; abschaltbar, damit Teilnehmende selbst handeln | Soll | 1 |
| FA-3223 | **Realzeit-Ausnahmen:** Countdowns und Spielphasen von Podium-Runden, Anmeldung, Formularschutz, Echtzeitverbindungen und Tokens für fremde Systeme (Videokonferenz, Werkzeuge, Web-Push) laufen unabhängig von Spielzeit und Tempo in echter Zeit (FK-14 R6) | Muss | 1 |
| FA-3224 | Spielzeitleiste auf jeder Seite (Instanz, Spielzeit, Tempo) und Seite „Spielzeit“ mit Steuerung, Sprungmarken (Sprung mit Rückfrage) und Drehbuch; geöffnete Seiten laden nach einem Sprung selbst neu | Muss | 1 |
| FA-3225 | Kursleitung kann die Steuerung der Teilnehmenden sperren; gesperrte Schaltflächen nennen den Grund (FK-14 R10) | Soll | 1 |
| FA-3227 | **Fehlertolerante Eingabeunterstützung** (Klaus, 24.11.2026): Zuordnungen von Personen und Suchen finden trotz Tippfehlern (ein Fehler, ab 8 Buchstaben zwei), Umlauten (ä = ae = a), ß/ss, Akzenten, Groß-/Kleinschreibung und Anfängen; Vorschläge erscheinen beim Tippen, <kbd>↑</kbd> <kbd>↓</kbd> und <kbd>Enter</kbd> wählen; beste Treffer zuerst | Muss | 1 |
| FA-3228 | Zuordnungsdialoge suchen nur im passenden Kreis (z. B. Schlüssel an Beschäftigte) und nur mit dem Recht der jeweiligen Verwaltung; fehlt das Recht, erklärt der Dialog warum | Muss | 1 |
| FA-3229 | **Einheitliches Anlegen:** Schaltfläche „+ ‹Objekt› hinzufügen“ öffnet einen modalen Dialog mit OK und Abbrechen; OK nennt, was fehlt, solange es nicht geht; bei Fehlern bleibt die Eingabe erhalten | Muss | 1 |
| FA-3230 | **Löschen nur nach Rückfrage:** Löschen, Entfernen, Sperren, Stornieren, Zurücknehmen und Beenden mit Wirkung für andere fragen vorher nach, nennen das betroffene Objekt und die Folge; die Schaltfläche heißt wie die Folge („Löschen“, nicht „OK“) | Muss | 1 |
| FA-3231 | **Alles-Suche** in der Kopfzeile (wie VhsPerfekt QA-12/QA-55): Personen, Klassen, Räume, Schlüssel, Mängel und Funktionen in einem Feld, fehlertolerant, <kbd>Strg</kbd>+<kbd>K</kbd>; **streng nur Treffer mit Leserecht** – dieselbe Prüfung wie beim Öffnen, Gesperrtes erscheint weder als Treffer noch als Anzahl | Muss | 1 |
| FA-3232 | **Schnellauswahl** für Anrufe und Anliegen am Tresen (Klaus, 24.11.2026, [FK-16](../../fachkonzepte/16-schnellauswahl-und-hilferuf.md)): Schaltfläche „⚡ Schnell“ und Taste <kbd>F8</kbd> auf jeder Seite der Verwaltung (Sekretariat, Schulleitung), Tastenkürzel beim Darüberfahren sichtbar; nummerierte Punkte, Ziffer wählt | Muss | 1 |
| FA-3233 | Krankmeldung in der Schnellauswahl für Kinder, Lehrkräfte und Personal mit einer Eingabe; SchulPerfekt erkennt die Art an der Zugehörigkeit; fehlertolerante Personensuche (FA-3227) | Muss | 1 |
| FA-3234 | **Letzte Sicherheitsabfrage** vor Notfällen mit automatischen Folgen: Vollbild, roter Hintergrund, Frage mit Ort und Folgen, große „Ja“-, kleine „Nein“-Schaltfläche, <kbd>Esc</kbd> = Nein | Muss | 1 |
| FA-3236 | **Tastenkürzel als `<kbd>`** (Klaus, 24.11.2026): Jeder Hinweis auf eine Taste oder Tastenkombination in Oberfläche, Hilfe, Touren und Dokumentation steht in `<kbd>` (z. B. <kbd>Strg</kbd>+<kbd>K</kbd>); Dialoge nennen <kbd>Esc</kbd>, Vorschlagslisten <kbd>↑</kbd> <kbd>↓</kbd> <kbd>Enter</kbd>; die Hilfeseite listet alle Kürzel | Muss | 1 |
| FA-3237 | **Befehle und Tastaturbefehle** (Klaus, 01.12.2026; gemeinsamer Baustein coreperfect): Die Alles-Suche (FA-3231) zeigt zuerst die Gruppe „Befehle“ – alle Ansichten und Formulare, unscharf, nur mit derselben Freigabe wie im Menü. Jede Ansicht hat eine **feste Nummer** (Klaus, 01.12.2026): <kbd>Alt</kbd> gedrückt halten, Nummer auf der oberen Ziffernreihe tippen, <kbd>Alt</kbd> loslassen öffnet sie (Anzeige „Ansicht 62: Mängel und Prüffristen“, <kbd>Esc</kbd> bricht ab, Ziffernblock ausgenommen); 1–10 die häufigsten Ansichten, danach Blöcke je Menügruppe; Nummern werden nie umnummeriert. Die Nummer steht im Tooltip der Navigation und in den Suchtreffern; <kbd>?</kbd> und die Hilfe-Seite listen alle Kürzel. Kürzel greifen nicht, solange ein Eingabefeld den Fokus hat (außer <kbd>Strg</kbd>+<kbd>K</kbd>). Jede Seite hat einen Befehl mit Nummer oder ist bewusst ausgenommen (Test) | Soll | 1 |
| FA-3235 | **Fehleingaben korrigierbar** (Klaus, 24.11.2026): Wer einen Eintrag erfasst hat, kann ihn 30 Minuten lang ohne Begründung zurückziehen bzw. berichtigen (⚑ Schulregel), danach – und die zuständige Verwaltung jederzeit – nur mit Begründung. Der ursprüngliche Eintrag bleibt als Storno bzw. Gegenbuchung nachvollziehbar erhalten; Folgen (Aufgaben, Unfallanzeigen) werden mit aufgehoben, Nachrichten nach außen lassen sich nicht zurückholen | Muss | 1 |
| FA-3226 | Schutz: Der Schulungsbetrieb startet nur auf als Schulungsinstanz gekennzeichneten Datenbanken und löscht nie eine andere (FK-14 R2); Vorlagen passen zum Softwarestand, sonst klare Meldung (R4) | Muss | 1 |

## Umsetzungsstand (24.11.2026)

- **FA-3215 Schulungsverwaltung:** Schulleitung oder Systemverwaltung weisen auf der Hilfeseite Touren mit Frist zu. Eine Zuweisung gilt für alle
  Beschäftigten mit einer Rolle der Tour und erscheint bei ihnen in „Was als Nächstes?“, bis die Tour abgeschlossen ist. Die Schulleitung sieht je
  Zuweisung nur „x von n abgeschlossen“ und erst ab k Personen (Schulregel `Statistik.Mindestzellgroesse`); wer welche Tour gemacht hat, sieht nur
  die Person selbst. Zuweisungen lassen sich nach Rückfrage aufheben.
- Noch offen: Hilfe-Assistent (FA-3211), Gruppen außerhalb der Rollen (z. B. „neu im Kollegium“), Erinnerung kurz vor der Frist.
- **FA-3227 systemweit (24.11.2026):** Die letzten Suchfelder mit „Suchen“-Schaltfläche und Ergebnisliste (Schulbescheinigung, Krankmeldung am Telefon,
  Ausleihe, „Warum darf X das?“, Verbandbuch) nutzen jetzt die fehlertolerante Personenauswahl; Kinder-Suchen sind auf Schülerinnen und Schüler beschränkt.
- **FA-3235 Korrekturregel (24.11.2026):** gemeinsame Regel `Korrekturregel` und Baustein „Zurückziehen …“; umgesetzt für Verbandbuch (Berichtigen und
  Zurückziehen), Mensa-Aufladungen (Storno als Gegenbuchung), Fundstücke, Förderverein-Beiträge, Sportnachweise, Gefährdungsbeurteilungen (offene
  Maßnahmen entfallen), Teilnahmen an Unterweisungen, Unterrichtsbesuche (absagen mit Grund), Fortbildungsbedarf und Beschlüsse (entfernen, solange das
  Protokoll offen ist). Bereits vorher korrigierbar: Noten (Korrektur mit Grund), Klassenbuch, Kasse und Zahlungen (Storno), Entscheidungen.
