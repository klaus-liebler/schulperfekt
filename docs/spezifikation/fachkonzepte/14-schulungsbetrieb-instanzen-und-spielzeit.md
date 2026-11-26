# FK-14 Schulungsbetrieb: Mehrfach-Instanzen und Spielzeit

Stand: 24.11.2026 · Entwurf 1 (Auftrag von Klaus, 24.11.2026)

## Kurzfassung

Für Schulungen, Workshops und Vorführungen bekommt jede teilnehmende Person (bis 20) eine **eigene, vollständige SchulPerfekt-Instanz mit
eigener Datenbank** – in Sekunden aufgesetzt, weil jede Instanz eine Kopie einer fertigen **Vorlage** ist (PostgreSQL
`CREATE DATABASE … TEMPLATE …` im selben Docker-Container). Jede Instanz hat eine eigene **Spielzeit**: Die Kursleitung (oder die
Person selbst) **springt zu benannten Zeitpunkten** der „turbulenten Schulwoche“ – etwa „Montag 7:30, Krankmeldungen eingegangen,
Vertretung freigegeben“ –, lässt die Zeit **weiterlaufen**, **hält sie an** oder **verlangsamt** sie stark. Interaktive Abläufe, die echte
Sekunden brauchen (Countdown einer Podium-Runde, Anmeldung, Tokens für Videokonferenz und Werkzeuge), laufen davon unberührt in
**Realzeit**. Der Schulungsbetrieb ist ein eigener Betriebsmodus und arbeitet nur mit erfundenen Daten.

## Bezug

- Neue Anforderungen FA-3219 bis FA-3226 (Modul 32 „Bedienhilfen und integriertes Lernprogramm“), ergänzt FA-3204 (Übungsumgebung)
- Baut auf: [FK-00](00-grundlagen.md) (Zeitlichkeit der Daten, Vorgänge mit Erfassungszeit, Ausführungskontext), [FK-11](11-bedienhilfen.md)
  (Übungsumgebung, Touren), Vorführung „Eine turbulente Schulwoche“ (`docs/praesentation/schulwoche`)
- Technik: [`architektur.md`](../architektur.md) Abschnitt „Schulungsbetrieb“

## Begriffe

| Begriff | Bedeutung |
| --- | --- |
| Instanz | ein laufender SchulPerfekt-Server mit eigener Datenbank, eigener Spielzeit und eigenem Port; Name `i01` … `i20` |
| Kursleitung | wer die Schulung leitet; steuert alle Instanzen gemeinsam über das Werkzeug `werkzeuge/instanzen.ps1` |
| Spielzeit | die Uhr, nach der SchulPerfekt fachlich lebt („heute“, „jetzt“, Fristen, Zeitplaner); je Instanz eigen |
| Realzeit | die echte Uhr; gilt für alles, was mit der Außenwelt oder mit Menschen in Echtzeit zu tun hat (siehe R6) |
| Tempo | Faktor, mit dem die Spielzeit gegenüber der Realzeit läuft: 1 normal, 0,1 Zeitlupe, 60 Zeitraffer, 0 angehalten |
| Drehbuch | die zeitlich geordneten Szenen der Vorführungswoche (Montag 23.11.2026 bis Freitag 27.11.2026), jede mit Spielzeitpunkt |
| Szene | ein Schritt des Drehbuchs (z. B. „Montag 7:20: Herr Hansen und Noah krank, Vertretung freigegeben“), läuft über die echten Dienste |
| Alltag | der gewöhnliche Hintergrund eines Schultags der Demoschule (weitere Krankmeldungen, Buchungen, Ganztag …), je Schultag einmal |
| Sprungmarke | ein benannter Spielzeitpunkt mit Beschreibung des Systemzustands; Zustand = Startdaten + alle Szenen und Alltage bis zu diesem Zeitpunkt |
| Vorlage | eine fertige Datenbank je Sprungmarke (`schulperfekt_vorlage_<marke>`); wird einmal gebaut und von allen Instanzen kopiert |
| Weltstand | Zähler je Instanz, der bei jedem Sprung steigt; geöffnete Seiten laden dann neu |

## Fachliches Datenmodell

Der Schulungsbetrieb führt **keine neuen Tabellen** ein. Zustand ist ausschließlich, was die Datenbank einer Instanz enthält; Spielzeit,
Tempo und Weltstand leben im Arbeitsspeicher der Instanz (nach einem Neustart steht die Uhr wieder auf der Startmarke bzw. dem
konfigurierten Zeitpunkt). Drehbuch und Sprungmarken sind Code (versioniert mit der Vorführung), nicht Daten.

| Gegenstand | Wo | Zeitlichkeit |
| --- | --- | --- |
| Vorlage je Sprungmarke | eigene Datenbank im PostgreSQL-Container, Kommentar `SchulPerfekt-Vorlage …` mit Marke und Bauzeit | eingefroren |
| Instanzdatenbank | eigene Datenbank `schulperfekt_iNN`, Kommentar `SchulPerfekt-Schulungsinstanz` | wie Echtbetrieb (FK-00) |
| Spielzeit (Anker Realzeit, Anker Spielzeit, Tempo) | Arbeitsspeicher der Instanz | flüchtig |
| Erledigte Szenen | Vorgang „Schulwoche: <Szene>“ bzw. „Alltag: JJJJ-MM-TT“ in der Instanzdatenbank (wie bisher) | Ereignis |

## Abläufe

### A1 Vorlagen bauen (einmal je Softwarestand)

Auslöser: Kursleitung ruft `instanzen.ps1 vorlagen` auf (oder das Werkzeug stellt beim Anlegen fest, dass Vorlagen fehlen oder zu einem
anderen Schema gehören).

1. Eine Bau-Instanz startet ohne Webserver und ohne Hintergrunddienste auf einer leeren Datenbank `schulperfekt_vorlage_bau`.
2. Die Spielzeit steht auf dem Beginn des Drehbuchs (Montag, 23.11.2026, 6:40); die Startdaten beider Demoschulen entstehen.
3. Für jede Sprungmarke in zeitlicher Reihenfolge: alle Szenen und Alltage bis zur Marke laufen (Uhr je Szene auf deren Zeitpunkt),
   dann wird die Uhr auf die Marke gestellt und die Datenbank als Vorlage `schulperfekt_vorlage_<marke>` kopiert.
4. Ergebnis: eine Vorlage je Sprungmarke und ein Bauprotokoll (jede Szene ✓/✗). Folgeschritt: Instanzen anlegen.

### A2 Instanzen anlegen und starten

1. `instanzen.ps1 starten -Anzahl 12 -Marke mo-0715` veröffentlicht den Server einmal (`dotnet publish`) und startet zwölf Prozesse auf den
   Ports 5301–5312.
2. Jede Instanz prüft beim Start ihre Datenbank: Fehlt sie, kopiert sie die Vorlage der Startmarke (wenige Sekunden). Gibt es sie, prüft sie
   die Kennzeichnung (R2) und übernimmt den Stand.
3. Spielzeit = Zeitpunkt der Startmarke, **angehalten**. Die Kursleitung gibt die Adressen aus (`instanzen.ps1 liste`).

### A3 Springen

Auslöser: Kursleitung (`instanzen.ps1 springen di-1010`, alle oder ausgewählte Instanzen) oder eine Person in ihrer Instanz (Seite
„Spielzeit“, wenn die Kursleitung das nicht gesperrt hat).

1. Die Instanz geht in **Wartung**: neue Anfragen erhalten „Zeitsprung läuft …“ und laden nach zwei Sekunden neu; Zeitplaner und
   Drehbuch pausieren.
2. Alle Verbindungen der Instanz werden geschlossen, die Instanzdatenbank wird gelöscht und aus der Vorlage der Marke neu kopiert.
3. Spielzeit = Zeitpunkt der Marke, angehalten; Weltstand + 1; Zwischenspeicher im Arbeitsspeicher (laufende Podium-Runden,
   Bildschirmpuffer) werden verworfen.
4. Wartung endet; alle geöffneten Seiten der Instanz laden neu (Weltstand geändert) und zeigen den Zustand der Marke.

Ein Sprung geht vorwärts wie rückwärts gleich, weil der Zustand nie „nachgespielt“, sondern immer aus der Vorlage kopiert wird.

### A4 Weiterspielen, Anhalten, Zeitlupe, Zeitraffer

1. „Weiter“ setzt das Tempo auf den zuletzt gewählten Wert (Standard 1). Die Spielzeit läuft ab dem angezeigten Zeitpunkt weiter.
2. Ist das **Drehbuch an** (Standard), laufen Szenen automatisch, sobald die Spielzeit ihren Zeitpunkt überschreitet – die Woche „passiert“
   also weiter wie in der Vorführung. Ist es **aus**, geschieht nur, was die Teilnehmenden selbst tun (plus Automatik nach R5).
3. Jeder Schultag bekommt seinen Alltag, sobald die Spielzeit 7:00 überschreitet (Drehbuch an).
4. „Anhalten“ friert die Spielzeit ein; alles, was Menschen tun, trägt dann denselben Zeitpunkt (eindeutig gemacht wie bisher, FK-00).
5. Tempo frei zwischen 0,01 (Zeitlupe: eine Spielminute dauert 100 Minuten) und 100 (Zeitraffer).

## Regeln

- **R1 Ein Prozess, eine Datenbank, eine Spielzeit je Instanz.** Instanzen teilen nur den PostgreSQL-Container und den Feldschlüssel
  (R7); kein Zustand im Arbeitsspeicher wird zwischen Instanzen geteilt. Begründung: SchulPerfekt hält bewusst Zustand im Arbeitsspeicher
  (Podium-Runden, Bildschirmpuffer, Echtzeitkanäle); eine Instanz je Prozess ist ohne Umbau sicher getrennt, ein Absturz trifft eine Person.
- **R2 Löschen nur gekennzeichneter Datenbanken.** Eine Instanz startet im Schulungsbetrieb nur auf einer Datenbank mit dem Kommentar
  `SchulPerfekt-Schulungsinstanz` (oder legt sie selbst an). Ein Sprung löscht nur eine so gekennzeichnete Datenbank. Damit kann der
  Schulungsbetrieb nie eine Datenbank des Echtbetriebs löschen, auch nicht bei falscher Konfiguration.
- **R3 Zustand nur aus Vorlagen.** Sprünge kopieren immer eine Vorlage; die Uhr wird nie ohne Sprung zurückgestellt (sonst lägen Vorgänge
  in der Zukunft). Vorwärts stellen ohne Sprung ist erlaubt („Spielzeit auf 9:00 stellen“) und wirkt wie Zeitraffer.
- **R4 Vorlagen gehören zum Softwarestand.** Jede Vorlage trägt das Schema, mit dem sie gebaut wurde. Passt das Schema der Instanz nicht,
  meldet der Start „Vorlagen neu bauen“ (A1), statt still eine veraltete Kopie zu nutzen.
- **R5 Fachliche Zeit ist Spielzeit.** „Heute“, „jetzt“, Gültigkeit, Fristen, Erfassungszeit von Vorgängen, Startseite, Tagespläne, Vorschlagswerte
  in Formularen und die zeitgesteuerten Läufe des Zeitplaners (FA-2003) richten sich nach der Spielzeit. Der Zeitplaner prüft im
  Schulungsbetrieb jede Sekunde, welche Ausführungszeitpunkte die Spielzeit seit der letzten Prüfung überschritten hat, und startet jeden
  betroffenen Lauf **einmal** (nach Sprüngen und im Zeitraffer werden übersprungene Zeitpunkte nicht einzeln nachgeholt).
- **R6 Realzeit-Ausnahmen.** Unabhängig von Spielzeit und Tempo laufen in echter Zeit: Spielphasen und Countdowns von Podium-Runden,
  Anmeldesitzung und Cookies, Schutz gegen Fälschung von Formularen, Echtzeitverbindungen (SignalR, Wartezeiten, Wiederholungen),
  Gültigkeit von Tokens für Videokonferenz (Jitsi), Werkzeuge (LTI 1.3) und Web-Push (VAPID), Wartezeiten und Abrufintervalle der
  Hintergrunddienste. Faustregel: Was ein Mensch mit der Stoppuhr erlebt oder ein fremdes System prüft, ist Realzeit; was in der Akte steht, ist Spielzeit.
- **R7 Gemeinsamer Feldschlüssel.** Vorlagen enthalten verschlüsselte Felder; alle Instanzen und der Vorlagenbau nutzen denselben
  Feldschlüssel aus dem Arbeitsverzeichnis des Werkzeugs (nie im Repository).
- **R8 Getrennte Anmeldungen.** Cookies tragen den Instanznamen, damit ein Browser mehrere Instanzen auf demselben Rechner (andere Ports)
  gleichzeitig offen halten kann.
- **R9 Nur erfundene Daten.** Der Schulungsbetrieb lädt keine Importe aus Echtsystemen; Zustellungen gehen wie in der Entwicklung an die
  Mock-Kanäle (keine Mails, kein Push nach außen), sofern nicht ausdrücklich konfiguriert.
- **R10 Kursleitung vor Teilnehmenden.** Die Kursleitung kann die Spielzeitsteuerung der Teilnehmenden sperren („Kursleitung steuert“);
  dann zeigt die Seite „Spielzeit“ den Grund und wer steuert (gesperrte Aktion erklärt).

## Rollen und Rechte

| Wer | Darf |
| --- | --- |
| Kursleitung (Werkzeug mit Leitstandschlüssel) | alle Instanzen starten, stoppen, springen, Tempo setzen, anhalten, Teilnehmersteuerung sperren |
| angemeldete Person in einer Instanz | Spielzeit sehen; springen und Tempo setzen nur, wenn die Kursleitung das nicht gesperrt hat |
| nicht angemeldet | Spielzeit in der Kopfzeile sehen (Anmeldeseite) |

Der Leitstandschlüssel wird vom Werkzeug zufällig erzeugt und liegt nur in dessen Arbeitsverzeichnis.

## Ereignisse und Wirkungen

- Sprung: Weltstand ändert sich → geöffnete Seiten laden neu; Planmelder (Echtzeit) informiert Monitore.
- Szenen des Drehbuchs erzeugen dieselben Vorgänge und Ereignisse wie in der Vorführung (Krankmeldung → Klassenbuch, Vertretung → Monitore …).

## Bedienung

- **Spielzeitleiste** oben auf jeder Seite (nur im Schulungsbetrieb): Instanzname, Wochentag und Uhrzeit der Spielzeit, Tempo bzw. „angehalten“,
  Schaltfläche zur Seite „Spielzeit“.
- **Seite „Spielzeit“** (`/spielzeit`): Anhalten/Weiter, Tempo (0,1 · 0,5 · 1 · 10 · 60), vorwärts stellen, Drehbuch an/aus, Liste der Sprungmarken mit
  Beschreibung des Zustands und „Hierhin springen“ (mit Rückfrage, weil der aktuelle Stand verloren geht), Drehbuch mit erledigten und
  kommenden Szenen. Gesperrte Schaltflächen nennen den Grund (R3, R10).
- **Werkzeug der Kursleitung** `werkzeuge/instanzen.ps1`: `vorlagen`, `starten`, `liste`, `springen`, `tempo`, `anhalten`, `weiter`, `sperren`,
  `freigeben`, `stoppen`, `entfernen`.

## Sprungmarken der Vorführungswoche

| Marke | Spielzeit | Zustand |
| --- | --- | --- |
| `ausgangslage` | Mo 23.11., 6:40 | nur Startdaten der Grundschule am Lindenhof und des Gymnasiums |
| `mo-0715` | Mo 7:15 | Vorgeschichte (Anmeldungen 2027/28, Schuljahreswechsel im Trockenlauf, Stundenplanvariante, Geräte) und Alltag des Montags; die Krankmeldungen von Herrn Hansen und Noah fehlen noch |
| `mo-0730` | Mo 7:30 | Herr Hansen und Noah krank gemeldet, Vertretung freigegeben, Tablets der 2b ausgegeben, Elternbrief verschickt |
| `mo-0815` | Mo 8:15 | Anwesenheit der 1. Stunde erfasst, Unterrichtsprofil aktiv |
| `di-0745` | Di 7:45 | Dienstagmorgen mit Alltag |
| `di-1010` | Di 10:10 | Unfall in der Pause gemeldet, **Räumungsübung läuft** (Lagebild live) |
| `di-1430` | Di 14:30 | Übung beendet, Fluchttür als Mangel gemeldet, Bücher ausgeliehen, Raum gebucht |
| `mi-0800` | Mi 8:00 | Lernzielkontrolle mit Nachteilsausgleich, Material, Zooausflug genehmigt, Einsammlung läuft |
| `do-0955` | Do 9:55 | kurz vor der Podium-Runde der 2b |
| `do-1030` | Do 10:30 | Podium-Runde ausgewertet und übernommen |
| `do-1400` | Do 14:00 | Werkzeug im Unterricht, Elternsprechtag, Klassenpflegschaft, Beurlaubung, Fortbildung, Klassenkasse |
| `fr-0935` | Fr 9:35 | Mangel beim Träger, Auftrag vergeben, Meldung an die Schulaufsicht, Fortbildung genehmigt |
| `fr-1030` | Fr 10:30 | Zeugnisse der 4d freigegeben und ausgegeben – Ende der Woche |

## Grenzfälle und Beispiele

- **Sprung zurück** von Freitag auf `mo-0730`: Datenbank wird aus der Vorlage kopiert; die Zeugnisse sind wieder weg, die Krankmeldungen da.
  Vorgänge, die danach entstehen, tragen Montagszeiten – kein Widerspruch, weil der Freitag dieser Instanz nicht mehr existiert.
- **Zeitlupe 0,1 während der Räumungsübung**: Die Rückmeldungen vom Sammelplatz tragen Spielzeit (10 Minuten Spielzeit = 100 Minuten echt);
  die Podium-Runde, die gleichzeitig in einer anderen Instanz läuft, zählt ihre 20 Sekunden in echten Sekunden.
- **Angehalten um 7:25**: Teilnehmende erfassen Krankmeldungen und planen die Vertretung selbst; alle Vorgänge tragen 7:25 (eindeutig gemacht).
  „Nachfrage bei unerklärtem Fehlen“ läuft nicht, bis die Zeit weiterläuft.
- **Zeitraffer 60 über Nacht**: Der Zeitplaner führt jeden Lauf, dessen Zeitpunkt überschritten wurde, einmal aus; der Alltag des nächsten
  Schultags entsteht um 7:00.
- **Falsche Verbindung** auf eine Datenbank des Echtbetriebs mit `Schulung:Aktiv`: Start bricht ab (R2), nichts wird gelöscht.
- **20 Instanzen springen gleichzeitig**: Die Vorlage wird 20-mal kopiert (je 35–45 MB); das Werkzeug springt parallel, alles in wenigen Sekunden.
- **Instanz neu gestartet**: Datenbank bleibt, Spielzeit steht auf der zuletzt angesprungenen Marke (Werkzeug merkt sie sich), angehalten.

## Entscheidungen und offene Punkte

- **Festlegung F10:** Mehrfach-Instanzen sind **getrennte Prozesse mit je eigener Datenbank** in einem gemeinsamen PostgreSQL-Container, nicht
  Mandanten in einem Prozess (R1). Speicherbedarf rund 300 MB je Instanz; 20 Instanzen brauchen etwa 6 GB Arbeitsspeicher.
- **Festlegung F11:** Systemzustand zu einem Zeitpunkt entsteht **nur durch Kopie einer Vorlage**, nie durch Nachspielen beim Sprung (schnell,
  deterministisch, rückwärts wie vorwärts).
- Feinere Marken innerhalb des Montagmorgens (Krankmeldungen da, **Vertretung noch nicht geplant**) brauchen eine Aufteilung der Szene „montag“
  der Vorführung; die Marke `mo-0715` erlaubt es schon jetzt, beides von Hand zu tun.
- Standard ist der Betrieb als Prozesse auf dem Rechner der Kursleitung (gemessen: 20 Instanzen ≈ 5,3 GB Arbeitsspeicher, Sprung aller 20 unter
  10 Sekunden). Teilnehmende im selben Netz erreichen ihre Instanz über `-Rechner <Name oder IP>` (Ports 5301–5320 in der Firewall freigeben).
  Ein Schulungsserver unter Linux nutzt dasselbe Werkzeug mit PowerShell 7; ein Container je Instanz (Docker Compose) ist möglich, aber noch nicht umgesetzt.
