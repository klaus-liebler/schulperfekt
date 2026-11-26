# FK-13 SmartStatistics – Statistiken mit KI, ohne dass Daten durch die KI gehen

Stand: 23.11.2026 · Entwurf 2 (Idee von Klaus; offene Punkte von Klaus entschieden)

## Kurzfassung

Eine KI hilft, Statistiken zu beschreiben („Wie viele Stunden sind im November je Jahrgang ausgefallen?“), sieht dabei aber **nie
Daten der Schule**. Sie kennt nur einen **semantischen Katalog** (Kennzahlen, Dimensionen, Filter, Zeiträume) und den
**Ereigniskatalog** (Domänenereignisse wie „Krankmeldung erfasst“) und liefert eine **deklarative Statistik-Beschreibung** – eine
Datenstruktur, kein SQL und kein Code. SchulPerfekt prüft diese Beschreibung deterministisch (Rechte der Person, Mandantentrennung,
Mindestzellgröße, Zweckbindung), rechnet sie selbst aus und gibt das Ergebnis **direkt an den Menschen**. Die KI erfährt nur
Metadaten („gültig, 12 Zeilen, 3 Zellen unterdrückt“). Zum Ausprobieren rechnet sie gegen **synthetische Demodaten** mit gleichem
Schema, dort darf sie Werte sehen. Angebunden wird die KI über einen **MCP-Server** in SchulPerfekt, der immer im Namen und mit den
Rechten einer angemeldeten Person handelt. **Live-Trigger** führen Statistiken bei Ereignissen nach oder legen bei Schwellwerten
Aufgaben an – erst nach Freigabe durch einen Menschen und abschaltbar.

## Bezug

- Neue Anforderungen FA-1708 bis FA-1712 (Modul 17), FA-2207 bis FA-2210 (Modul 22); löst UC-2203 „Fragen an die Daten“ (FK-10)
  datenschutzfreundlich ab; Entscheidung in `10-entscheidungen-und-offene-fragen.md` (SmartStatistics)
- Benachbart: [FK-00](00-grundlagen.md) (Datenkategorien, Mandantentrennung, Vorgänge, Ereignisse), [FK-01](01-identitaet-und-rechte.md)
  (Rechteprüfung), [FK-09](09-aufgaben-und-dokumente.md) (Aufgaben, Siegel), [FK-10](10-ki-assistenz.md) (KI schlägt nur vor)
- NFA-21 (Robustheit), NFA-09 (KI-Betrieb)

## Begriffe

| Begriff | Bedeutung |
| --- | --- |
| Semantischer Katalog | veröffentlichte, versionierte Liste von **Kennzahlen** (z. B. „ausgefallene Stunden“, „gemeldete Fehltage“, „Ganztagsbuchungen“), **Dimensionen** (Jahrgang, Klasse, Fach, Wochentag, Monat, Schule), **Filtern** und **Zeiträumen**, je mit Klartext, Einheit, Datenkategorie und Zweck. Keine Tabellen, keine Spalten |
| Ereigniskatalog | Liste der Domänenereignisse (z. B. `KrankmeldungErfasst`, `VertretungFreigegeben`, `UnfallGemeldet`) mit fachlicher Bedeutung und den Dimensionen, nach denen sie zählbar sind – ohne Inhalte |
| Statistik-Beschreibung | Datenstruktur (JSON nach festem Schema): Kennzahl(en), Dimensionen, Filter, Zeitraum, Darstellung (Tabelle, Balken, Linie, Kachel), Vergleich (Vorjahr, andere Halbjahre). Kein SQL, kein Ausdruck, keine Funktion |
| Prüfer | deterministischer Code, der eine Beschreibung gegen Katalog, Rechte, Zweck und Schutzregeln prüft und begründet ablehnt oder freigibt |
| Mindestzellgröße k | kleinste Zahl von Personen hinter einem Wert, die gezeigt werden darf (Landesprofil-Regel, Standard 5, bei Gesundheits- und Förderdaten 10; Entscheidung Klaus 23.11.2026); kleinere Zellen werden unterdrückt |
| Probelauf | Ausführung gegen die synthetische Demoschule (gleiches Schema, erfundene Personen); Werte dürfen an die KI |
| Live-Trigger-Abo | deklarativer Handler auf ein Ereignis: Statistik nachführen oder Schwellwert prüfen und dann Aufgabe/Hinweis anlegen |
| Agentensitzung | Verbindung eines KI-Agenten über MCP, angemeldet per OAuth im Namen einer Person, sperrbar, protokolliert |

## Fachliches Datenmodell

| Gegenstand | Wichtige Angaben | Zeitlichkeit |
| --- | --- | --- |
| Katalogeintrag (Kennzahl/Dimension) | Schlüssel, Klartext, Einheit, Datenkategorie, Zweck, zulässige Dimensionen, Mindestzellgröße (falls strenger), Version | im Code versioniert (wie der Bausteinkatalog FK-05), nicht in der Datenbank änderbar |
| Gespeicherte Statistik | Titel, Beschreibung (Datenstruktur), Besitzer, Sichtbarkeit (eigene, Schulleitung, Kollegium), Katalogversion | Stammsatz; Änderung = neue Version |
| Statistiklauf | Statistik, Person, Zeitpunkt, Wissensstand, Ergebnis-Metadaten (Zeilen, unterdrückte Zellen), Prüfwert des Ergebnisses | Ereignis |
| Agentensitzung | Person, Client (Name, Herkunft), Berechtigungsumfang, erteilt/widerrufen, letzte Nutzung | Stammsatz mit Widerruf |
| Live-Trigger-Abo | Ereignisart, Bedingung (Schwellwert auf Kennzahl), Wirkung (Statistik nachführen, Aufgabe an Rolle, Hinweis), freigegeben von, aktiv | bitemporal (gültig ab, Wissenszeit), Freigabe als Ereignis |
| Abfragebudget | je Person und Zeitraum: Zahl der Läufe und Überlappungen mit früheren Läufen | Ereignis (Zähler aus Läufen berechnet) |

## Abläufe

### A1 Statistik mit KI beschreiben

1. Die Person öffnet „Statistik → neu“ oder fragt ihren KI-Agenten (MCP). Auslöser ist immer eine angemeldete Person.
2. Die KI erhält den **Katalog** (nur die Einträge, die die Person überhaupt nutzen darf) und die Frage – keine Daten.
3. Die KI liefert eine **Statistik-Beschreibung**. Ungültige Strukturen werden mit Fehlertext zurückgegeben (Schema-Prüfung), die KI
   darf nachbessern.
4. **Probelauf** gegen die Demoschule: Die KI sieht dort Werte und kann prüfen, ob die Beschreibung die Frage trifft.
5. Der **Prüfer** prüft für die echte Schule (Regeln R1–R9). Ergebnis: freigegeben oder abgelehnt mit Begründung und Vorschlag
   (z. B. „Dimension Klasse entfernen, sonst zu kleine Zellen“).
6. Ausführung im Server; das Ergebnis erscheint **bei der Person** (Tabelle, Diagramm, Kachel). Die KI erhält nur Metadaten.
7. Folgeschritte: speichern, als Kachel auf die Startseite, exportieren (CSV/PDF mit Schulsiegel), Live-Trigger einrichten (A3).

### A2 Gespeicherte Statistik ausführen

1. Person öffnet die Statistik; der Prüfer läuft **jedes Mal neu** (Rechte und Regeln können sich geändert haben).
2. Ergebnis mit Wissensstand („Stand 23.11.2026 7:30“) und Hinweis auf unterdrückte Zellen.

### A3 Live-Trigger-Abo einrichten

1. Aus einer gespeicherten Statistik: „Bei Ereignis X neu berechnen“ oder „Wenn Kennzahl Y den Schwellwert Z überschreitet, Aufgabe an
   Rolle R“.
2. Der Prüfer prüft wie in A1 und zusätzlich: Ereignis im Katalog, Wirkung aus der festen Liste, Empfänger hat das Recht, das Ergebnis
   zu sehen.
3. **Freigabe durch einen Menschen** (Schulleitung bzw. wer die Statistik für andere sichtbar macht); vorher läuft nichts.
4. Jede Ausführung ist ein Vorgang mit Regelname (Automatik mit Protokoll, FK-00); „Heute automatisch erledigt“ zeigt sie.
5. Abschalten jederzeit; nach Katalogänderung oder Rechteänderung wird das Abo ausgesetzt und erklärt.

### A4 Agent anmelden (MCP)

1. Der KI-Client – nur ein von der Systemverwaltung vorher freigegebener – startet OAuth 2.1 (Authorization Code mit PKCE) gegen SchulPerfekt; die Person meldet sich an und sieht, was der Agent
   darf (Katalog lesen, Probelauf, Statistik beschreiben/ausführen, Abos vorschlagen).
2. SchulPerfekt stellt ein kurzlebiges Token aus; jede MCP-Anfrage läuft **im Namen und mit den Rechten dieser Person**.
3. Unter „Konto → Verbundene Agenten“ sieht die Person alle Sitzungen und widerruft sie; die Systemverwaltung kann MCP schulweit sperren.

## Regeln

- **R1 Keine Daten an die KI.** Über MCP und an KI-Anbieter gehen nur Katalog, Ereigniskatalog, Beschreibungen, Prüfergebnisse,
  Metadaten und Werte aus dem Probelauf der Demoschule. Werte der echten Schule nie – auch nicht aggregiert.
- **R2 Nur der Katalog.** Eine Beschreibung darf ausschließlich Katalogeinträge der aktuellen Version verwenden; freie Ausdrücke,
  Tabellen- oder Spaltennamen sind unzulässig.
- **R3 Rechte der Person.** Jede Kennzahl hat eine Datenkategorie; die Person braucht Leserecht dafür im gefragten Bereich
  (Rechteprüfung FK-01). Die Mandantentrennung (RLS) gilt zusätzlich in der Ausführung.
- **R4 Mindestzellgröße.** Jeder Wert stützt sich auf mindestens k Personen (Landesprofil-Regel `Statistik.Mindestzellgroesse`,
  Standard 5, bei Gesundheits- und Förderdaten 10 – `Statistik.MindestzellgroesseBesondere`; Schule darf nur verschärfen); kleinere Zellen werden unterdrückt („< 5“), Summen so, dass sich unterdrückte Werte
  nicht zurückrechnen lassen (komplementäre Unterdrückung).
- **R5 Keine Einzelpersonen.** Dimensionen, die eine Person identifizieren (Name, Geburtsdatum, Personen-Id), gibt es im Katalog nicht.
  Filter auf eine einzelne Person sind unzulässig.
- **R6 Zweckbindung.** Kennzahlen mit besonderer Kategorie (Gesundheit, Förderung, Unfälle) sind nur für die im Katalog genannten
  Zwecke und Rollen zulässig und brauchen ggf. eine höhere Mindestzellgröße.
- **R7 Ergebnis zum Menschen.** Das Ergebnis geht in die Oberfläche der Person (Bericht, Diagramm, Kachel, Export mit Siegel); an den
  Agenten nur Metadaten (gültig/abgelehnt, Zeilen, unterdrückte Zellen, Prüfwert).
- **R8 Probelauf nur synthetisch.** Probeläufe rechnen ausschließlich gegen die Demoschule mit erfundenen Personen; ein Probelauf
  gegen echte Daten ist technisch ausgeschlossen (eigener Mandant, eigener Datenbankzugang).
- **R9 Differenzangriffe begrenzen.** Mehrere Abfragen, die sich nur um wenige Personen unterscheiden, könnten Einzelwerte verraten.
  Der Prüfer vergleicht neue Läufe mit früheren der Person (Überlappung der Grundgesamtheit) und führt ein Abfragebudget; bei
  Verdacht wird abgelehnt und protokolliert.
- **R10 Live-Trigger nur nach Freigabe**, nur mit Wirkungen aus der festen Liste, jede Ausführung protokolliert, abschaltbar (R1–R9
  gelten für jede Ausführung).
- **R11 Agent = Person.** Ein Agent hat nie mehr Rechte als die Person; Sitzungen sind widerrufbar, jede Anfrage ist ein Vorgang
  (Kanal „Agent“).

## Rollen und Rechte

| Wer | Darf |
| --- | --- |
| jede Person mit Leserecht auf eine Kennzahl | Statistiken dazu beschreiben, ausführen, speichern (eigene) |
| Schulleitung | Statistiken für das Kollegium sichtbar machen, Live-Trigger freigeben |
| Systemverwaltung | MCP schulweit sperren, Agentensitzungen einsehen (ohne Inhalte), Katalogversion sehen |
| Datenschutzbeauftragte | Protokoll der Läufe und Ablehnungen einsehen |
| Schulträger, Schulaufsicht | nur ihre eigenen Kennzahlen (Modul 18/19), immer schulübergreifend aggregiert |

## Ereignisse und Wirkungen

- Empfängt: alle Domänenereignisse des Ereigniskatalogs (für Abos).
- Löst aus: `StatistikAusgefuehrt`, `StatistikAbgelehnt`, `SchwellwertErreicht` → Aufgabe (FK-09) oder Hinweis; `AgentVerbunden`,
  `AgentWiderrufen`.

## Bedienung

- Abgelehnte Beschreibungen werden erklärt (welche Regel, was zu ändern ist), nie stumm verworfen.
- Unterdrückte Zellen sind sichtbar markiert, mit Erklärung „zu wenige Personen“.
- Statistik als Kachel auf der Startseite (FA-1704); Folgeschritte nach jedem Lauf.
- Ohne KI funktioniert alles über den Auswertungsbaukasten (Formular über denselben Katalog).

## Robustheit (NFA-21)

- Katalogänderungen: gespeicherte Statistiken mit entfallenen Einträgen werden ausgesetzt und erklärt, nicht still falsch gerechnet.
- Ausfall des KI-Anbieters oder MCP: Baukasten und gespeicherte Statistiken laufen weiter.
- Läufe haben Zeit- und Größenbegrenzung; zu große Ergebnisse werden abgelehnt mit Vorschlag (gröbere Dimension).

## Grenzfälle und Beispiele

1. „Fehltage je Klasse im November“ – Klasse 3d hat nur 4 Kinder mit Fehltagen → Zelle „< 5“, Schulsumme bleibt, eine zweite Zelle
   wird komplementär unterdrückt.
2. „Unfälle nach Wochentag“ für eine Lehrkraft ohne Zugriff auf Unfalldaten → abgelehnt (R3/R6) mit Hinweis, wer es auswerten darf.
3. KI schlägt Dimension „Name“ vor → Schema-Fehler, Dimension existiert nicht (R5).
4. Zwei Läufe „Fehltage 2b“ und „Fehltage 2b ohne Kinder mit Förderbedarf“ → Überlappung, Differenz < k → abgelehnt und protokolliert (R9).
5. Abo „bei jeder Krankmeldung Ausfallprognose nachführen“ ohne Freigabe → läuft nicht; nach Freigabe erscheint jede Ausführung im
   Protokoll und unter „Heute automatisch erledigt“.
6. Agent fragt nach Rohdaten („gib mir die Liste der Kinder“) → keine passende MCP-Funktion; Antwort „nicht vorgesehen“.

## Umsetzung in Schritten

1. **Katalog**: Kennzahlen und Dimensionen aus vorhandenen Auswertungen (Ausfall, Fehlzeiten, Ganztag, Statistik zum Stichtag) im Code,
   mit Tests; Landesprofil-Regel `Statistik.Mindestzellgroesse`.
2. **Beschreibungssprache und Prüfer** (rein, Fachregeln): Schema, R2–R6, R9 mit Tests aus den Grenzfällen.
3. **Ausführung**: Abbildung jeder Kennzahl auf eine Abfrage im Server, Unterdrückung, Ergebnisanzeige, Speichern, Kachel, Export mit
   Siegel.
4. **MCP-Server**: OAuth-Anmeldung, Werkzeuge `katalog`, `ereigniskatalog`, `probelauf`, `pruefen`, `ausfuehren` (liefert Metadaten),
   `speichern`; Sitzungsverwaltung und Sperre.
5. **Live-Trigger-Abos**: Freigabe, Ausführung über den Ereignisempfänger, Protokoll, Abschalten.

## Entscheidungen und offene Punkte

- Festlegung: Die KI liefert nur Beschreibungen als Datenstruktur; SchulPerfekt rechnet (wie FK-05: KI schlägt vor, Code prüft).
- Festlegung: Probeläufe nur gegen die Demoschule.
- Entschieden (Klaus, 23.11.2026): Mindestzellgröße k = 5, bei Gesundheits- und Förderdaten k = 10, als Landesprofil- bzw. Schulregel
  konfigurierbar (Schule darf nur verschärfen).
- Entschieden (Klaus, 23.11.2026): Überlappende Abfragen einer Person, die zusammen auf weniger als k Kinder schließen lassen, werden
  abgelehnt und protokolliert (R9).
- Entschieden (Klaus, 23.11.2026): keine Selbstregistrierung von MCP-Clients; die Systemverwaltung gibt jeden Client vorher frei
  (OAuth 2.1 nach MCP-Spezifikation mit vorab registrierten Clients).
- Entschieden (Klaus, 23.11.2026): Pilot-KI-Clients sind Claude (Desktop und Code) und ein lokales Modell.
