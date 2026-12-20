# FK-00 Grundlagen: Mandanten, Zeit, Ereignisse, Protokoll, Trockenlauf

Stand: 22.11.2026 · Entwurf 1

## Kurzfassung

Alle Fachkonzepte stehen auf fünf gemeinsamen Grundsätzen: Eine Installation trägt mehrere Schulen, Personen gibt es je Installation
nur einmal. Daten haben genau eine von vier Zeitlichkeiten (bitemporal, Ereignis, Planstand, eingefroren). Jede schreibende Aktion ist
ein Vorgang mit wer, wann, warum und Kanal; Automatik ist ein Vorgang ohne Mensch, aber mit Protokoll. Wirkungen nach außen gehen über
eine einzige Stelle, den Postausgang, und darum lässt sich jeder Ablauf als Trockenlauf oder Übung ausführen. Jede Prüfung liefert
neben Ja/Nein einen Grund; daraus entstehen erklärte Sperren und Folgeschritte.

## Bezug

- Querschnittsanforderungen „Zeitliche Gültigkeit und Nachvollziehbarkeit“, „Datenschutz“, „Landesprofile“; FA-104, FA-105, FA-201,
  FA-2002, FA-2003, FA-220, FA-3207, FA-3214; NFA-03, NFA-08, NFA-13, NFA-14
- Alle Wirkungsketten W1–W17 nutzen das Ereignismodell dieses Konzepts.
- Übernommen aus VhsPerfekt: Bausteine 1–3 der zeitlichen Gültigkeit, Änderungsvorgang, Protokoll, `Freigabe` mit Grund, `NaechsteSchritte`.

## Begriffe

| Begriff | Bedeutung |
| --- | --- |
| Installation | ein Betrieb von SchulPerfekt, meist je Schulträger oder Rechenzentrum; enthält Schulen, Personen, Konten |
| Schule (Mandant) | eine Schule mit Schulnummer, Schulform(en), Landesprofil und Standorten; die Grenze für Sichtbarkeit und Konfiguration |
| Standort | Gebäude bzw. Teilstandort einer Schule (für Räume, Lagebild, Monitore) |
| Zugehörigkeit | Beziehung einer Person zu einer Schule (angemeldet, Schüler/in, Beschäftigte/r, Sorgeberechtigte/r, Kontaktperson, Externe/r) mit Gültigkeit |
| Vorgang | eine schreibende Aktion: Art, Zeitpunkt, handelnde Person oder Automatik, Kanal, Grund, betroffene Gegenstände |
| Kanal | woher ein Vorgang kommt: Verwaltung, Lehrkräfte-App, Elternportal, Telefon (Sekretariat), Sprachagent, Import, Automatik |
| Ausführungskontext | Echtbetrieb, Trockenlauf oder Übung; bestimmt, ob Wirkungen nach außen tatsächlich passieren |
| Postausgang | die einzige Stelle, über die etwas das System verlässt (Mail, Push, SMS, Brief-Druckauftrag, Schnittstellenaufruf) |
| Ereignis | fachliche Tatsache, die andere Module auslöst („Krankmeldung eingegangen“) |
| Freigabe (Prüfergebnis) | Antwort einer Prüfung: erlaubt ja/nein, Grundcode, Text, wer es darf, was zuerst zu tun ist |
| Folgeschritte | nach einer Aktion angebotene nächste Schritte, einer davon als Hauptschritt markiert |
| Landesprofil | versionierte Schlüsseltabellen und Regeln eines Bundeslandes (Pilot NRW, Baden-Württemberg als zweites Profil vorbereitet) |
| Schulregel | Einstellung einer Schule innerhalb des Rahmens, den das Landesprofil lässt |

## Mandantenmodell

```mermaid
flowchart TB
    I["Installation (Träger)"] --> S1["Schule A"] & S2["Schule B"]
    I --> P["Personen (einmal je Installation)"]
    I --> K["Konten (einmal je Person)"]
    S1 --> Z1["Zugehörigkeiten zu A<br/>Schüler/in, Beschäftigte, Sorgeberechtigte"]
    S2 --> Z2["Zugehörigkeiten zu B"]
    P --- Z1 & Z2
```

**Festlegung F1:** Personen gehören der Installation. Eine Schule sieht eine Person nur, solange eine Zugehörigkeit zu ihr gilt (oder
für die Dauer der Aufbewahrungsfrist danach). Was eine Schule über eine Person speichert (Klassenzugehörigkeit, Anwesenheit, Noten),
gehört dieser Schule und ist für andere Schulen unsichtbar. Schulübergreifend geteilt werden nur: Personenkern (Name, Geburtsdatum,
Anschrift, Kontakt), Familienbeziehungen und das Konto. Ändert ein Elternteil die Anschrift, gilt das für alle Schulen seiner Kinder;
jede betroffene Schule sieht die Änderung als Vorgang mit Kanal „Elternportal“.

Warum: Ein Elternkonto für Kinder an mehreren Schulen (FA-106, FA-216) und die automatische Geschwistererkennung (FA-212) brauchen eine
gemeinsame Person. Kopien je Schule würden auseinanderlaufen.

Schulwechsel innerhalb der Installation: Die Zugehörigkeit zur alten Schule endet, eine neue beginnt; die Laufbahn der alten Schule
bleibt dort (Aufbewahrung), die neue Schule erhält das Übergabepaket wie bei einem Wechsel von außen (UC-205), nicht automatisch Einsicht.

## Zeitlichkeit der Daten

Jeder Gegenstand hat genau eine der vier Zeitlichkeiten. Das Datenmodell muss sie je Tabelle ausweisen (Architekturtest wie in VhsPerfekt).

| Art | Bedeutung | Korrektur | Beispiele |
| --- | --- | --- | --- |
| **Bitemporal** | Gültigkeitszeit (von/bis, halboffen) und Wissenszeit (erfasst/ersetzt); Versionen werden nie geändert | „Änderung ab Datum“ oder „Korrektur (war schon immer so)“, je mit Grund | Personendaten, Merkmale, Familienbeziehungen, Rollen, Klassenzugehörigkeit, Schulregeln, Restriktionen |
| **Ereignis** | Tatsache mit Zeitpunkt, unveränderlich | nur durch Gegen- oder Korrekturereignis mit Grund | Anwesenheitserfassung, Krankmeldung, Bestätigung, Zustellung, Aufgabenstatuswechsel |
| **Planstand** | Fassung eines Plans mit Status Entwurf → freigegeben → abgelöst; freigegebene Fassungen sind unveränderlich | neue Fassung, die die alte ab Datum ablöst | Stundenplan, Vertretungsplan eines Tages, Schuljahreskalender, Planungsmodell |
| **Eingefroren** | erzeugtes Dokument mit aufgelösten Daten, PDF und SHA-256 | nur bewusste Neuausstellung mit Vermerk | Bescheid, Zeugnis, Bescheinigung, Elternbrief-PDF, Bericht eines Trockenlaufs |

Regeln:

- **R1** Gültigkeit ist in Tagen (Stammdaten) oder in Zeitpunkten mit Zeitzone (Abwesenheiten, Ereignisse) angegeben; Zeitpunkte werden in UTC gespeichert und in der Zeitzone der Schule angezeigt.
- **R2** Eine Änderung ab Datum in der Vergangenheit ist erlaubt, braucht aber einen Grund; liegt sie vor einem eingefrorenen Dokument, zeigt das System, welche Dokumente betroffen wären (sie bleiben, wie sie sind).
- **R3** Abgeleitete Angaben (Klassenleitung einer Person, Geschwisterstatus, Fehlstunden, Alter, Volljährigkeit) werden nie gespeichert, sondern zur Laufzeit zum gefragten Stichtag berechnet (Normalisierung wie VhsPerfekt).
- **R4** Jede gehaltene Unterrichtsstunde verweist auf den Planstand, aus dem sie entstand (Querschnittsanforderung).

## Vorgang und Protokoll

Jede schreibende Aktion erzeugt genau einen Vorgang. Gegenstände verweisen auf den Vorgang, der sie angelegt bzw. ersetzt hat.

| Angabe | Inhalt |
| --- | --- |
| Art | z. B. „Krankmeldung erfasst“, „Klassenwechsel ab Datum“, „Vertretungsplan freigegeben“ |
| Zeitpunkt | Erfassungszeit (UTC) |
| Handelnde | Konto, bei Vertretung zusätzlich „im Auftrag von“; bei Automatik die Regel |
| Kanal | siehe Begriffe |
| Grund | Pflicht bei Korrektur, Rückdatierung, Sperrenübergehung, Notfallzugriff; sonst optional |
| Ausführungskontext | Echtbetrieb, Trockenlauf, Übung |
| Bezug | betroffene Gegenstände; Personen im Systemlog nur pseudonym |
| Umkehrbarkeit | umkehrbar (Rückgängig erzeugt Gegenvorgang), nur korrigierbar, nach außen wirksam (nicht rückholbar) |

- **R5** Das Protokoll ist nur anhängend und verkettet (jeder Eintrag trägt die Prüfsumme des vorigen, NFA-14).
- **R6** Lesende Zugriffe werden protokolliert, wenn die Datenkategorie „sensibel“ oder „besonders“ ist (siehe unten).
- **R7** Eine Automatik ist ein Vorgang mit Handelnder = Regel. Sie erscheint in „Heute automatisch erledigt“ (FA-2002), gruppiert nach Regel, mit Rückgängig, wenn umkehrbar.

## Ereignisse und Wirkungsketten

Module rufen sich nicht gegenseitig auf, um Daten zu kopieren; sie reagieren auf Ereignisse und lesen bei Bedarf zur Laufzeit.
Das hält die Wirkungsketten erweiterbar (ein neues Modul abonniert, statt dass alte geändert werden).

| Ereignis | Auslöser (FK) | Empfänger (Beispiele) |
| --- | --- | --- |
| Schülerabwesenheit gemeldet / geändert / zurückgezogen | FK-08 | Klassenbuch (Vorbelegung), Mensa (Phase 3), Lagebild (Phase 2), Aufgaben |
| Beschäftigtenabwesenheit gemeldet / geändert | FK-06 | Vertretung (offene Fälle), Aufsichtsplan (Phase 3) |
| Planstand freigegeben (Stundenplan, Vertretungsplan) | FK-04, FK-06 | Klassenbuch, Anzeigen, Benachrichtigung, Kalenderabo |
| Anwesenheit erfasst | FK-07 | Nachfrageregel, Lagebild, Statistik |
| Fehlen unerklärt bis Schwelle | FK-07 | Nachfrage an Eltern, Aufgabe Sekretariat |
| Familienbeziehung geändert | FK-02 | Rechte, offene Bestätigungen, Zustellwege |
| Zugehörigkeit begonnen / beendet | FK-02, FK-03 | Konten, Gruppen, Geräte (Phase 3) |
| Nachricht versendet / bestätigt | FK-08 | Aufgaben (Erinnerung), Einsammlungen (Phase 2) |
| Frist erreicht | FK-09 | Aufgaben, Eskalation |
| Objekt gesperrt / freigegeben (ab Phase 3) | Sammlungen (Modul 10) | Tagesplan-Hinweis in der Stunde (FK-04 R8), Reservierungen, Raumbuchung |

- **R8** Ein Ereignis wird nach dem Speichern des Vorgangs veröffentlicht (gleiche Transaktion wie das Speichern in einer Ausgangstabelle), Empfänger verarbeiten es mindestens einmal und erkennen Wiederholungen über die Ereignis-Id.
- **R9** Ein Empfänger, der scheitert, erzeugt eine Aufgabe für die Systemverwaltung; der Auslöser wird nicht zurückgerollt.

## Ausführungskontext, Postausgang und Trockenlauf

**Festlegung F5:** Echtbetrieb, Trockenlauf und Übung laufen durch denselben Code. Sie unterscheiden sich nur darin, was der
Postausgang mit einer Wirkung nach außen tut:

| Kontext | Daten | Postausgang | Kennzeichnung |
| --- | --- | --- | --- |
| Echtbetrieb | echte Daten | versendet | – |
| Trockenlauf | abgeschottete Probekopie der Schule (FK-03) | sammelt alle Wirkungen als Liste „würde versendet“ für den Bericht | Banner „Trockenlauf Nr. …“, Wasserzeichen auf Dokumenten |
| Übung | Beispielschule (FK-11) | sammelt, zeigt sie in einer Übungs-Postbox an | Banner „Übung“, abweichende Farbe |

- **R10** Kein Modul darf an der Postausgangsstelle vorbei nach außen wirken (Architekturtest). Der Postausgang nimmt nur kryptografisch signierte Ausgänge an (Vorgabe Klaus, FA-2107, FK-09 „Signatur“).
- **R11** Jeder Massenvorgang (mehr als eine Zielperson oder ein Import) bietet vor dem Ausführen eine Vorschau im Trockenlauf-Muster an: Was würde sich ändern, was würde versendet (FA-3214).

## Prüfergebnis, erklärte Sperren und Folgeschritte

Jede fachliche Prüfung (Recht, Zustand, Frist, Regel) liefert ein **Prüfergebnis**:

| Angabe | Beispiel |
| --- | --- |
| erlaubt | nein |
| Grundcode | `KLASSE_FEHLT` |
| Text | „Bitte zuerst eine Klasse zuordnen.“ |
| Wer darf | „Sekretariat oder Schulleitung“ |
| Abhilfe | Sprungziel „Klasse zuordnen“ |

- **R12** Die Prüfung findet im Dienst statt; die Oberfläche zeigt nur das Ergebnis (gesperrte Schaltfläche mit Grund, FA-3207). Eine Aktion, die die Oberfläche erlaubt, der Dienst aber ablehnt, ist ein Fehler, der getestet wird.
- **R13** Jede erfolgreiche Aktion liefert Folgeschritte (FA-3206); welche, steht im Anwendungsfall („Angebotener Folgeschritt“).

## Datenkategorien und Schutzstufen

Rechte werden je Datenkategorie vergeben (FK-01). Jede Kategorie hat eine Schutzstufe.

| Schutzstufe | Kategorien (Beispiele) | Zugriff | Protokoll |
| --- | --- | --- | --- |
| Öffentlich in der Schule | Name, Klasse, Kürzel, Stundenplan, Vertretungen (ohne Grund) | alle Angehörigen nach Rolle | Änderungen |
| Intern | Kontaktdaten, Anwesenheit, Klassenbucheinträge, Hausaufgaben, Nachrichten | nach Rolle und Bereich | Änderungen |
| Sensibel | Familienbeziehungen und Sperren, Abwesenheitsgründe von Beschäftigten, Fehlzeiten mit Gründen, Beurlaubungsgründe, Einwilligungen | eng nach Bereich und Aufgabe | Änderungen und Lesezugriffe |
| Besonders (Art. 9 DSGVO und Kinderschutz) | Gesundheit und Notfallinformation, Förderbedarf, Religion, Beratungsnotizen, Kinderschutzfälle | nur nach Notwendigkeit und Kontext, Feldverschlüsselung | jeder Zugriff, Auswertung für Datenschutzbeauftragte |

- **R14** Eine Sperre aus dem Familienmodell (Auskunfts-, Kontakt-, Abholsperre) wird überall als Warnung ohne Details gezeigt; die Details liegen in Kategorie „sensibel“.
- **R15** Cloud-KI erhält nie Daten der Stufen „sensibel“ und „besonders“ und keine Klarnamen (FK-10).

## Feldverschlüsselung: Technik und Schlüssel

> Technischer Abschnitt für IT-Betrieb und Datenschutz. Fachlich genügt: Angaben der Stufe „besonders“ liegen in der Datenbank
> nur verschlüsselt vor; wer nur die Datenbank oder eine Sicherung in die Hände bekommt, kann sie nicht lesen.

**Was verschlüsselt wird (Stand 26.11.2026, aus dem Code):**

| Daten | Dienst | Stufe |
| --- | --- | --- |
| Gesundheits- und Notfallangaben (Bezeichnung, Handlungsplan, Medikament, Aufbewahrungsort) | `Notfall/GesundheitDienst` | besonders |
| Unfälle und Verbandbuch | `Notfall/UnfallDienst` | besonders |
| Texte der Förderplanung | `Foerderung/FoerderDienst` | besonders |
| Beratungsnotizen | `Wohlbefinden/BeratungDienst` | besonders |
| TOTP-Geheimnis des zweiten Faktors | `Identitaet/KontoDienst` | (Zugangsdaten) |

Nicht verschlüsselt sind Krankmeldungen von Kindern: Sie gehören als „Fehlzeiten mit Gründen“ zur Stufe „sensibel“
(Zugriff eng nach Bereich, Lesezugriffe protokolliert), nicht zu „besonders“. Ebenfalls noch im Klartext liegen die Angaben des
`SonderpaedagogikDienst`; das widerspricht der Tabelle oben (Förderbedarf = besonders) und ist als offener Punkt vermerkt.

**Verfahren:**

- **AES-256-GCM** in der Anwendung (`Schluesseldienst` in `SchulPerfekt.Infrastructure/Betrieb/Grunddienste.cs`), also
  authentifizierte Verschlüsselung: Eine veränderte Spalte fällt beim Entschlüsseln auf, statt falsche Daten zu liefern.
- Je Wert eine neue **zufällige Nonce** (12 Byte), dazu ein 16-Byte-Prüfwert. Gespeichert wird `Nonce ‖ Prüfwert ‖ Geheimtext`
  als `bytea`. Gleiche Klartexte ergeben deshalb nie gleiche Spalteninhalte.
- Ver- und entschlüsselt wird **nur im Anwendungsdienst, nach der Rechteprüfung** (`rechte.SicherstellenAsync(…, Datenkategorie.Gesundheit, …)`).
  Die Datenbank sieht nie Klartext; Suchen und Sortieren über diese Felder ist bewusst nicht möglich.
- Auswertungen, die ohne Inhalt auskommen (z. B. „Notfallinformation fehlt“), lesen nur unverschlüsselte Metadaten wie Art und Schweregrad.

**Wie der Schlüssel geheim bleibt:**

| Maßnahme | Umsetzung |
| --- | --- |
| Schlüssel nie in der Datenbank | Er kommt aus der Konfiguration `Sicherheit:Feldschluessel` (32 Byte, Base64). Ein Datenbank-Abzug oder eine `pg_dump`-Sicherung allein ist damit wertlos. |
| Zufällig erzeugt | `02-einrichten.sh` erzeugt ihn mit `openssl rand -base64 32` beim ersten Einrichten. |
| Ablage auf dem Server | Nur in `/opt/schulperfekt/.env` (Rechte `0600`, Besitzer root). Compose reicht ihn als Umgebungsvariable an den Container durch. |
| Nie im Repository, nie im Abbild | Das Container-Abbild enthält keinen Schlüssel; `.env` ist nicht versioniert. |
| Nicht überschreibbar | Eine vorhandene `.env` lässt `02-einrichten.sh` unverändert, damit Schlüssel und Daten zusammenpassen. |
| Zweitablage | Pflicht laut Runbook: zusätzlich im Passwortsafe des Trägers, sonst ist eine Rücksicherung nicht lesbar. |
| Entwicklung | Ohne Konfiguration erzeugt die Anwendung `feldschluessel.txt` im Datenverzeichnis (nur lokal, nie im Repository). |

**Grenzen (ehrlich):**

- Wer **root** auf dem Server ist, kann den Schlüssel lesen (`.env`, `docker inspect`, Prozessumgebung). Die Feldverschlüsselung
  schützt gegen Datenbank- und Sicherungsdiebstahl, nicht gegen einen kompromittierten Server.
- **Ein Schlüssel** für alle Felder und alle Schulen einer Installation; im Schulungsbetrieb teilen sich alle Instanzen einen Schlüssel (FK-14 R7).
- Es gibt **keine Schlüsselversion** im Geheimtext und daher keine Rotation ohne Neuverschlüsselung aller Felder.
- Der Fallback auf `feldschluessel.txt` greift auch außerhalb der Entwicklung, wenn die Variable fehlt; dann läge der Schlüssel im
  Datenvolume neben den Daten.

**Nächste Schritte:** Schlüsselversion voranstellen (Rotation), Fallback außerhalb der Entwicklung abschalten, Schlüssel als
Docker Secret bzw. systemd-Credential statt Umgebungsvariable, optional je Schule ein abgeleiteter Schlüssel (HKDF), Sonderpädagogik
ergänzen.

## Landesprofil und Schulregeln

| Ebene | Inhalt | Wer pflegt |
| --- | --- | --- |
| Landesprofil (versioniert, gültig ab) | Schlüsseltabellen (Schulformen, Abgangsgründe, Fächer, Statistikmerkmale), Bundesland (für die berechneten Feiertage), Stundentafeln, Rahmenregeln mit Grenzen (z. B. Beurlaubung an Ferienrändern nur durch Schulleitung ⚑ prüfen) | Projekt bzw. Community |
| Schulregel (bitemporal) | Werte innerhalb des Rahmens (Nachfrage ab Stunde 2, Attestpflicht ab Tag 4 ⚑ prüfen, Bestätigungsfrist 7 Tage) | Schulleitung |

- **R16** Eine Schulregel kann eine Landesregel nur verschärfen oder innerhalb der erlaubten Spanne einstellen; das Landesprofil legt für jede Regel fest, was erlaubt ist.
- **R17** Jede Regel, die eine Entscheidung beeinflusst, nennt in der Begründung ihre Quelle („Schulregel ‚Nachfrage ab Stunde 2‘, gültig seit 01.08.2027“).

## Entscheidungen und offene Punkte

- Festlegungen F1 (Personen je Installation) und F5 (Ausführungskontext) siehe [Übersicht](README.md#festlegungen).
- Offen für die Architektur: Ereignisübertragung (Ausgangstabelle im selben Datenbankschema, Verarbeitung im Hintergrunddienst) und die Frage, ob der Trockenlauf eine Kopie der Datenbank oder eine Überlagerung (Schattendaten) nutzt; fachlich ist beides gleich (FK-03).
