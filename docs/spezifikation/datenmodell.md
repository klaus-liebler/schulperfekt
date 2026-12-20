# SchulPerfekt – Datenmodell

Stand: 22.11.2026 · Entwurf 1 · Ansprechpartner: Klaus

Dieses Dokument beschreibt die Tabellen von SchulPerfekt. Es setzt die [Fachkonzepte](fachkonzepte/README.md) (vor allem FK-00
„Grundlagen“) und die Regeln aus der [Architektur](architektur.md#datenbank) um. Der **Tabellenteil wird aus dem Code erzeugt**
(`python werkzeuge/datenmodell.py`, liest `src/SchulPerfekt.Domain`) und kann deshalb nicht vom Code abweichen. Führend für die
fachlichen Regeln bleiben die Fachkonzepte; ändert sich das Modell, wird der Tabellenteil im selben Commit neu erzeugt.

## Grundregeln

| Regel | Umsetzung |
| --- | --- |
| Normalisiert, möglichst stabil (Vorgabe Klaus, 22.11.2026) | keine Kopien von Namen oder Anzeigetexten, keine JSON-Spalten für Listen (Listen sind eigene Tabellen, z. B. `Merkmalauswahl`, `Gruppenmitgliedschaft`), abgeleitete Werte zur Laufzeit (Befugnisse, Geschwister, Klassenleitungen der Klasse, Richtlinie eines Geräts) |
| Zeitlichkeit je Tabelle (FK-00) | jede Tabelle trägt genau eine der fünf Zeitlichkeiten (siehe unten), im Code als Attribut `[Zeitlichkeit]`; ein Architekturtest prüft das |
| Ids | 16 Byte, UUIDv7 (`Ids.Neu`); Kurzkennungen nie als Präfix der Id, sondern über `Pseudonym.Kurz` (NFA-20) |
| Zeiten | Tage als `date`, Zeitpunkte als `timestamptz` in UTC; Anzeige in Schulzeit (Europe/Berlin) |
| Fremdschlüssel | aus dem Spaltennamen abgeleitet (`KindId` → Person, `KlasseId` → Lerngruppe; Regeln in `Fremdschluessel`, `SchulPerfekt.Application/Daten/Datenbank.cs`). Bewusst polymorphe Spalten (`BezugId`, `GegenstandId`, `BereichId`, `ZielId` …) verweisen je nach Art auf verschiedene Tabellen und haben keinen Fremdschlüssel |
| Mandanten | schulbezogene Tabellen tragen die Schule (direkt oder über den Gegenstand); Personen gehören der Installation (Festlegung F1) und sind über `Zugehoerigkeit` mit Schulen verbunden |
| Schutzstufen | Tabelle oder Spalte mit `[Schutzstufe]` (Intern, Sensibel, Besonders); Lesen ab „sensibel“ wird protokolliert, „besonders“ wird in der Anwendung verschlüsselt (NFA-07) |
| Namen sortieren | ICU-Collation `de-DE-u-co-phonebk` (DIN 5007-2) auf den Namensspalten |
| Schema | in der Entwicklungsphase aus dem Modell erzeugt und gegen eine Schemaversion geprüft; bei Änderungen keine Altlasten und vorher fragen, ob Migrationscode gewünscht ist; ab dem ersten Produktivbetrieb EF-Migrationen (NFA-17) |

## Zeitlichkeiten

| Zeitlichkeit | Bedeutung | Ändern heißt | Beispiele |
| --- | --- | --- | --- |
| Stammsatz | stabile Identität ohne veränderliche Angaben | nie ändern; Angaben stehen in bitemporalen Versionen | `Person`, `Lerngruppe`, `Sorgebeziehung`, `Geraet` |
| bitemporal | Gültigkeit (fachlich, Tage, `[von, bis)`) und Wissen (vom erfassenden bis zum ersetzenden `Vorgang`) | neue Version, alte wird über `ErsetztDurchId` ersetzt: „Änderung ab Datum“ oder „Korrektur“, immer mit Vorgang | `Personenname`, `Sorgebeziehungsversion`, `Klassenleitung`, `Rollenvergabe` |
| Ereignis | Tatsache mit Zeitpunkt | nie; Korrektur nur durch Gegen- oder Korrekturereignis | `Anwesenheitserfassung`, `Schuelerabwesenheit` (Krankmeldung), `Protokolleintrag` |
| Planstand | Fassung eines Plans: Entwurf → freigegeben → abgelöst | Entwurf ja, freigegebene Fassung nie; neue Fassung statt Änderung | `Kalenderstand`, `Planstand` (Stundenplan), `Vertretungsplanstand` |
| eingefroren | erzeugtes Dokument mit aufgelösten Daten und Prüfsumme | nie; Neuausstellung verweist auf das alte Dokument | `Dokument`, Bescheide, Berichte |

Bei bitemporalen Tabellen nennt das Attribut die Spalten, die den Gegenstand bilden. Darüber legt PostgreSQL eine
Ausschlussbedingung: Für einen Gegenstand gibt es nie zwei nicht ersetzte Versionen mit überlappender Gültigkeit
(`EXCLUDE USING gist (…, daterange("GueltigVon", "GueltigBis", '[)') WITH &&) WHERE ("ErsetztDurchId" IS NULL)`).

**Vorgang.** Jede Änderung gehört zu genau einem `Vorgang` (wer, wann, warum, Ausführungskontext Echtbetrieb/Trockenlauf/Übung).
Vorgänge sind die Einheit für Protokoll, Rücknahme und „Was hat sich geändert?“. Die Spalten `ErfasstDurchId` und `ErsetztDurchId`
jeder bitemporalen Version zeigen auf Vorgänge; sie stehen in den Tabellen unten nur einmal als Sammelzeile.

## Tabellen

<!-- generiert:anfang -->
Stand: erzeugt aus `src/SchulPerfekt.Domain` · 342 Tabellen (Ereignis 134, Stammsatz 105, bitemporal 84, eingefroren 11, Planstand 8)

| Bereich | Tabellen |
| --- | --- |
| [Mandanten und Schulen](#mandanten-und-schulen) | Schule, Schulangaben, Standort, Schulregel |
| [Vorgang und Zeitachse](#vorgang-und-zeitachse) | Vorgang, VorgangBezug |
| [Querschnitt (KI-Aufrufe, Lernstand, Rückmeldungen, Übung, Kalender)](#querschnitt-ki-aufrufe-lernstand-rückmeldungen-übung-kalender) | KiAufruf, Lernstand, Rueckmeldung, Uebungsidentitaet, Kalenderabo, Tourzuweisung |
| [Identität und Rechte](#identität-und-rechte) | Konto, KontoStatusVersion, Zugangscode, Rollenvergabe, ManuelleGruppe, Gruppenmitgliedschaft, Pushabonnement |
| [Personen und Familie](#personen-und-familie) | Person, Personenname, Personenkern, Merkmalart, Merkmalauswahl, Merkmal, Haushalt, Anschrift, Wechselrhythmus, Wechselabschnitt, Wechselausnahme, Haushaltsmitgliedschaft, Kontaktweg, Zugehoerigkeit, Beschaeftigung, Lehrbefaehigung, Organisation, Organisationsangaben, Ansprechperson, Sorgebeziehung, Sorgebeziehungsversion, Befugnisabweichung, Sperre, Bezugsperson, Geschwisterbeziehung, ExterneSchulzugehoerigkeit, Dublettenausschluss |
| [Schuljahreswechsel](#schuljahreswechsel) | Wechselvorhaben, Wechselstatuswechsel, Wechselschritt, WechselNeuaufnahme, WechselAbgang, Versetzungsentscheidung, Klassenvorgabe, Klassenzuteilung, Freundeswunsch, Trennungswunsch, Wechsellauf, Befund, Befundquittung, WechselFreigabe, Pruefauftrag, Klassenvorgabeleitung |
| [Schuljahr und Stundenplan](#schuljahr-und-stundenplan) | Schuljahr, Schuljahresabschnitt, Kalenderstand, Kalendereintrag, KalendereintragLerngruppe, Zeitraster, Zeitfenster, Rasterzuordnung, Fach, Fachangaben, Raum, Raumangaben, Raummerkmal, Raumverfuegbarkeit, Faechergruppe, Faechergruppenangaben, Faechergruppenfach, Lagerort, Lerngruppe, Lerngruppenangaben, Lerngruppenmitgliedschaft, Lerngruppenableitung, Klassenleitung, Unterricht, Unterrichtsumfang, UnterrichtLerngruppe, UnterrichtLehrkraft, Planstand, Planeintrag, Stundeninstanz, Importzuordnung |
| [Planungsmodell und Optimierer](#planungsmodell-und-optimierer) | Regel, Regelversion, Regelparameter, Wunsch, Planungslauf, Laufregel, Vorschlagsentscheidung, Verletzung |
| [Vertretungsplanung](#vertretungsplanung) | Abwesenheit, Abwesenheitszeitraum, Abwesenheitsentscheidung, Vertretungsplanstand, Massnahme, Vertretungskenntnisnahme, Arbeitsauftrag |
| [Klassenbuch und Anwesenheit](#klassenbuch-und-anwesenheit) | Stundeneintrag, AufgabeAnLerngruppe, Zwischenstand, Anwesenheitserfassung, Beobachtung, Entschuldigung, Entschuldigungsentscheidung, Abzeichnung, Befreiung, SchulischeVeranstaltung, Veranstaltungsbegleitung, Veranstaltungsteilnahme |
| [Krankmeldung und Elternkommunikation](#krankmeldung-und-elternkommunikation) | Schuelerabwesenheit, Schuelerabwesenheitszeitraum, Meldungskenntnisnahme, Beurlaubungsantrag, Beurlaubungsentscheidung, Nachricht, Nachrichtenziel, Antwortoption, Empfaengerzuordnung, Zustellung, ZustellungEmpfaenger, Zustellstatuswechsel, Bestaetigung, Einwilligungszweck, Einwilligungstext, Einwilligung, Kontaktaenderungsantrag, Feedzugang, Neuigkeit, Infoveranstaltung, Infoanmeldung, Telefonnotiz |
| [Aufgaben](#aufgaben) | Aufgabe, Aufgabenstatuswechsel, Abwesenheitsvertretung, Zeitplanerlauf |
| [Dokumente und Signatur](#dokumente-und-signatur) | Dokumentvorlage, Dokumentvorlagenversion, Dokument, Zertifizierungsstelle, Nutzerzertifikat, Zertifikatsperre, Schulsiegel, Signatur |
| [Schulanmeldung und Aufnahme](#schulanmeldung-und-aufnahme) | Aufnahmeverfahren, Verfahrensstatuswechsel, Kapazitaetsvorgabe, Wiederholerprognose, Aufnahmekriterium, Anmeldung, Anmeldestatuswechsel, Profilwunsch, Nachweis, Entscheidungslauf, Laufergebnis, Losprotokoll, LaufFreigabe |
| [Geräteverwaltung](#geräteverwaltung) | Geraet, Geraetepool, Geraetezuordnung, Einrichtungscode, Geraetelieferung, Geraeteerwartung, Massenauftrag, Massenauftragsgeraet, Geraetebefehl, Geraetemeldung, Bildschirmuebertragung, Bildschirmteilnahme, Unterrichtsprofil, Profilapp, Grundprofil, Profilaktivierung |
| [Betrieb (Postausgang, Ereignisse, Protokoll)](#betrieb-postausgang-ereignisse-protokoll) | Postausgangseintrag, AusgehendesEreignis, Ereignisverarbeitung, Protokolleintrag, Sicherungslauf |

## Mandanten und Schulen

Fachkonzept: FK-00 · Code: `src/SchulPerfekt.Domain/Mandanten/`

```mermaid
erDiagram
    Schule ||--o{ Schulangaben : SchuleId
    Schule ||--o{ Standort : SchuleId
    Schule ||--o{ Schulregel : SchuleId
```

### Schule

**Stammsatz**

Eine Schule (Mandant) der Installation (FK-00 „Mandantenmodell“). Name und Anschrift sind versioniert (`Schulangaben`).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| Schulnummer | `string` |  | Amtliche Schulnummer (Landesprofil). |
| Landesprofil | `string` |  | Kürzel des Landesprofils, z. B. „nrw“ oder „bw“. |
| Schulform | `string` |  | Schulform-Schlüssel aus dem Landesprofil, z. B. „GS“. |
| Kontext | `Ausfuehrungskontext` |  | Ausführungskontext dieser Schule: Echtbetrieb oder Übung (Übungsschule, FK-11). |

### Schulangaben

**bitemporal** · Gegenstand: SchuleId (keine überlappenden gültigen Versionen)

Briefkopfdaten der Schule, versioniert (FK-09 R7: Nachdrucke zeigen die damalige Leitung und Anschrift).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| SchuleId | `Guid` | → Schule |  |
| Name | `string` |  |  |
| Strasse | `string` |  |  |
| Postleitzahl | `string` |  |  |
| Ort | `string` |  |  |
| Telefon | `string` |  |  |
| Mail | `string` |  |  |
| Schulleitung | `string` |  | Name der Schulleitung für den Briefkopf (Anzeigetext, die Rolle selbst steht in der Rollenvergabe). |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Standort

**Stammsatz**

Gebäude bzw. Teilstandort einer Schule.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Name | `string` |  |  |

### Schulregel

**bitemporal** · Gegenstand: SchuleId, Schluessel (keine überlappenden gültigen Versionen)

Schulregel: Wert einer Regel innerhalb des Rahmens, den das Landesprofil lässt (FK-00 R16). Bitemporal, damit Begründungen die Gültigkeit nennen können (R17: „Schulregel ‚Nachfrage ab Stunde 2‘, gültig seit 01.08.2027“).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| SchuleId | `Guid` | → Schule |  |
| Schluessel | `string` |  | Schlüssel der Regel aus dem Landesprofil, z. B. „Nachfrage.Schwelle“. |
| Wert | `string` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |


## Vorgang und Zeitachse

Fachkonzept: FK-00 · Code: `src/SchulPerfekt.Domain/Gemeinsam/`

```mermaid
erDiagram
    Schule |o--o{ Vorgang : SchuleId
    Konto |o--o{ Vorgang : KontoId
    Konto |o--o{ Vorgang : ImAuftragVonKontoId
```

### Vorgang

**Ereignis**

Eine schreibende Aktion (FK-00): Art, Zeitpunkt, Handelnde (Konto oder Regel), Kanal, Grund, Kontext, Umkehrbarkeit. Jede Version und jedes Ereignis verweist auf den Vorgang, der es angelegt hat; Zeitpunkt und Grund stehen nur hier.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid?` | → Schule | Schule, in deren Rahmen der Vorgang stattfand; `null` bei installationsweiten Vorgängen (Personenkern, Konto). |
| Art | `string` |  | Fachliche Art, z. B. „Krankmeldung erfasst“, „Vertretungsplan freigegeben“. |
| Zeitpunkt | `DateTimeOffset` |  | Erfassungszeit (UTC) = Wissenszeit aller Versionen dieses Vorgangs. |
| KontoId | `Guid?` | → Konto | Handelndes Konto; `null` bei Automatik. |
| ImAuftragVonKontoId | `Guid?` | → Konto | Bei Abwesenheitsvertretung (FK-09 R3): Konto, in dessen Auftrag gehandelt wurde. |
| Regel | `string?` |  | Bei Automatik: die Regel, die gehandelt hat (FK-00 R7). |
| Kanal | `Kanal` |  |  |
| Grund | `string?` |  | Pflicht bei Korrektur, Rückdatierung, Sperrenübergehung, Notfallzugriff. |
| Kontext | `Ausfuehrungskontext` |  |  |
| Umkehrbarkeit | `Umkehrbarkeit` |  |  |
| MachtRueckgaengigId | `Guid?` | → Vorgang | Gegenvorgang: dieser Vorgang macht den genannten rückgängig. |

### VorgangBezug

**Ereignis**

Betroffener Gegenstand eines Vorgangs (normalisiert statt Liste in einer Spalte).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| VorgangId | `Guid` | → Vorgang |  |
| Gegenstandsart | `string` |  | Art des Gegenstands, z. B. „Person“, „Nachricht“, „Abwesenheit“. |
| GegenstandId | `Guid` | polymorph |  |


## Querschnitt (KI-Aufrufe, Lernstand, Rückmeldungen, Übung, Kalender)

Fachkonzept: FK-10, FK-11 · Code: `src/SchulPerfekt.Domain/Querschnitt/`

```mermaid
erDiagram
    Schule ||--o{ KiAufruf : SchuleId
    Konto |o--o{ KiAufruf : KontoId
    Person ||--o{ Lernstand : PersonId
    Konto ||--o{ Uebungsidentitaet : KontoId
    Person ||--o{ Uebungsidentitaet : UebungsPersonId
    Person ||--o{ Kalenderabo : PersonId
    Schule ||--o{ Kalenderabo : SchuleId
    Schule ||--o{ Tourzuweisung : SchuleId
```

### KiAufruf

**Ereignis**

Protokolleintrag eines KI-Aufrufs (FK-10): Prüfwert der Eingabe, nicht die Eingabe selbst (R8).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Funktion | `string` |  |  |
| Anbieter | `string` |  |  |
| Modell | `string` |  |  |
| Zeitpunkt | `DateTimeOffset` |  |  |
| EingabePruefwert | `string` |  |  |
| Ergebnis | `string` |  | „geprüft“, „Prüfung fehlgeschlagen“, „Fallback“, „aus“. |
| KostenEuro | `decimal` |  |  |
| KontoId | `Guid?` | → Konto |  |

### Lernstand

**Ereignis**

Lernstand je Person und Tour (FK-11), gehört der Person.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| PersonId | `Guid` | → Person |  |
| TourId | `string` |  |  |
| Status | `Tourstatus` |  |  |
| Zeitpunkt | `DateTimeOffset` |  |  |

### Rueckmeldung

**Ereignis**

„Hier komme ich nicht weiter“ – Seite, Tourschritt, Rolle, ohne Seiteninhalte (FA-3216).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| Seite | `string` |  |  |
| TourId | `string?` |  |  |
| Tourschritt | `int?` |  |  |
| Rolle | `string` |  |  |
| Daumen | `int?` |  |  |
| Text | `string?` |  |  |
| Zeitpunkt | `DateTimeOffset` |  |  |

### Uebungsidentitaet

**Stammsatz**

Verknüpfung echtes Konto ↔ Übungsidentität in der Übungsschule (FK-11 R13).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| KontoId | `Guid` | → Konto |  |
| UebungsPersonId | `Guid` | → Person |  |

### Kalenderabo

**Ereignis**

Persönliches, widerrufbares Kalenderabo (UC-307): nur der Prüfwert des Tokens wird gespeichert.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| PersonId | `Guid` | → Person |  |
| SchuleId | `Guid` | → Schule |  |
| Pruefwert | `string` |  |  |
| ErstelltAm | `DateTimeOffset` |  |  |
| WiderrufenAm | `DateTimeOffset?` |  |  |

### Tourzuweisung

**Stammsatz**

Von der Schulleitung zugewiesene Tour (FA-3215): gilt für alle Personen mit einer Rolle der Tour, mit Frist. Der Fortschritt wird nur zusammengefasst gezeigt (ab Mindestgröße), der Einzelstand gehört der Person.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| TourId | `string` |  |  |
| ZugewiesenAm | `DateOnly` |  |  |
| Frist | `DateOnly` |  |  |
| AufgehobenAm | `DateOnly?` |  |  |


## Identität und Rechte

Fachkonzept: FK-01 · Code: `src/SchulPerfekt.Domain/Identitaet/`

```mermaid
erDiagram
    Person ||--o{ Konto : PersonId
    Konto ||--o{ KontoStatusVersion : KontoId
    Konto |o--o{ Zugangscode : KontoId
    Sorgebeziehung |o--o{ Zugangscode : SorgebeziehungId
    Person ||--o{ Rollenvergabe : PersonId
    Schule ||--o{ Rollenvergabe : SchuleId
    Schule ||--o{ ManuelleGruppe : SchuleId
    ManuelleGruppe ||--o{ Gruppenmitgliedschaft : GruppeId
    Person ||--o{ Gruppenmitgliedschaft : PersonId
    Konto ||--o{ Pushabonnement : KontoId
```

### Konto

**Stammsatz**

Zugang einer Person zur Installation; genau eins je Person (FK-01).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| PersonId | `Guid` | → Person |  |
| Art | `Kontoart` |  |  |
| Benutzername | `string` |  |  |
| Sprache | `string` |  |  |
| Dienstbezeichnung | `string?` |  | Für Dienstkonten (Monitor): angezeigter Name; Personenkonten haben den Namen der Person. |

### KontoStatusVersion

**bitemporal** · Gegenstand: KontoId (keine überlappenden gültigen Versionen)

Status des Kontos, versioniert (vorbereitet, aktiv, gesperrt, gelöscht).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| KontoId | `Guid` | → Konto |  |
| Status | `Kontostatus` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Zugangscode

**Ereignis**

Einmaliger Zugangscode (Zugangsbrief, Elterneinladung je Sorgebeziehung, UC-102). Gespeichert wird nur der Prüfwert.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| KontoId | `Guid?` | → Konto |  |
| SorgebeziehungId | `Guid?` | → Sorgebeziehung | Bei Eltern: die Sorgebeziehung, für die eingeladen wird (nicht je Kind). |
| Pruefwert | `string` |  |  |
| Ablauf | `DateTimeOffset` |  |  |
| EingeloestAm | `DateTimeOffset?` |  |  |
| ErzeugtDurchId | `Guid` | → Vorgang |  |

### Rollenvergabe

**bitemporal** · Gegenstand: PersonId, SchuleId, Rolle, Bereichsart, BereichId (keine überlappenden gültigen Versionen)

Von Hand vergebene Rolle mit Gültigkeit und Grund (UC-104).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| PersonId | `Guid` | → Person |  |
| SchuleId | `Guid` | → Schule |  |
| Rolle | `Rolle` |  |  |
| Bereichsart | `Bereichsart` |  |  |
| BereichId | `Guid` | polymorph | Id von Jahrgang (als Zahl in `Jahrgang`), Lerngruppe, Fach oder Person; bei Schule = SchuleId. |
| Jahrgang | `int?` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### ManuelleGruppe

**Stammsatz**

Manuelle Gruppe für Kommunikation (FK-01); abgeleitete Gruppen werden berechnet.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Name | `string` |  |  |
| Zweck | `string` |  |  |

### Gruppenmitgliedschaft

**bitemporal** · Gegenstand: GruppeId, PersonId (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| GruppeId | `Guid` | → ManuelleGruppe |  |
| PersonId | `Guid` | → Person |  |
| Verantwortlich | `bool` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Pushabonnement

**Ereignis**

Web-Push-Abonnement eines Kontos auf einem Gerät bzw. Browser (Fahrplan I6, RFC 8030/8291). Der Endpunkt gehört dem Push-Dienst des Browsers; die Nutzlast ist Ende-zu-Ende verschlüsselt. Beendet beim Abmelden oder wenn der Push-Dienst das Abo nicht mehr kennt.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| KontoId | `Guid` | → Konto |  |
| Endpunkt | `string` |  |  |
| P256dh | `string` |  | Öffentlicher Schlüssel des Browsers (P-256, unkomprimiert, Base64url). |
| Auth | `string` |  | Authentisierungsgeheimnis des Browsers (16 Byte, Base64url). |
| Angelegt | `DateTimeOffset` |  |  |
| BeendetUm | `DateTimeOffset?` |  |  |
| Endegrund | `string?` |  |  |


## Personen und Familie

Fachkonzept: FK-02 · Code: `src/SchulPerfekt.Domain/Personen/`

```mermaid
erDiagram
    Person ||--o{ Personenname : PersonId
    Person ||--o{ Personenkern : PersonId
    Merkmalart ||--o{ Merkmalauswahl : MerkmalartId
    Person ||--o{ Merkmal : PersonId
    Merkmalart ||--o{ Merkmal : MerkmalartId
    Haushalt |o--o{ Anschrift : HaushaltId
    Organisation |o--o{ Anschrift : OrganisationId
    Person ||--o{ Wechselrhythmus : KindId
    Person ||--o{ Wechselabschnitt : KindId
    Haushalt ||--o{ Wechselabschnitt : HaushaltId
    Person ||--o{ Wechselausnahme : KindId
    Haushalt ||--o{ Wechselausnahme : HaushaltId
    Haushalt ||--o{ Haushaltsmitgliedschaft : HaushaltId
    Person ||--o{ Haushaltsmitgliedschaft : PersonId
    Person ||--o{ Kontaktweg : PersonId
    Person ||--o{ Zugehoerigkeit : PersonId
    Schule ||--o{ Zugehoerigkeit : SchuleId
    Aufnahmeverfahren |o--o{ Zugehoerigkeit : AufnahmeverfahrenId
    Person ||--o{ Beschaeftigung : PersonId
    Schule ||--o{ Beschaeftigung : SchuleId
    Person ||--o{ Lehrbefaehigung : PersonId
    Fach ||--o{ Lehrbefaehigung : FachId
    Organisation ||--o{ Organisationsangaben : OrganisationId
    Organisation ||--o{ Ansprechperson : OrganisationId
    Person ||--o{ Ansprechperson : PersonId
    Person ||--o{ Sorgebeziehung : KindId
    Person |o--o{ Sorgebeziehung : PersonId
    Organisation |o--o{ Sorgebeziehung : OrganisationId
    Sorgebeziehung ||--o{ Sorgebeziehungsversion : SorgebeziehungId
    Sorgebeziehung ||--o{ Befugnisabweichung : SorgebeziehungId
    Person ||--o{ Sperre : KindId
    Person ||--o{ Sperre : GesperrtePersonId
    Person ||--o{ Bezugsperson : KindId
    Person ||--o{ Bezugsperson : PersonId
    Person ||--o{ Geschwisterbeziehung : KindAId
    Person ||--o{ Geschwisterbeziehung : KindBId
    Person ||--o{ ExterneSchulzugehoerigkeit : PersonId
    Person ||--o{ Dublettenausschluss : PersonAId
    Person ||--o{ Dublettenausschluss : PersonBId
```

### Person

**Stammsatz**

Mensch der Installation (Festlegung F1): nur stabile Id; alle Angaben sind versionierte Merkmale.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |

### Personenname

**bitemporal** · Gegenstand: PersonId (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| PersonId | `Guid` | → Person |  |
| Vorname | `string` |  |  |
| Rufname | `string?` |  |  |
| Nachname | `string` |  |  |
| Geburtsname | `string?` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Personenkern

**bitemporal** · Gegenstand: PersonId (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| PersonId | `Guid` | → Person |  |
| Geburtsdatum | `DateOnly` |  |  |
| Geburtsort | `string?` |  |  |
| Geschlecht | `Geschlecht` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Merkmalart

**Stammsatz**

Art eines Merkmals aus dem Katalog (Landesprofil oder Schule): Staatsangehörigkeit, Religion, Masernschutz …

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| Schluessel | `string` |  |  |
| Name | `string` |  |  |
| Werttyp | `Werttyp` |  |  |
| Herkunft | `string` |  | Herkunft: Landesprofil-Kürzel oder SchuleId als Text. |
| PflichtFuerSchueler | `bool` |  | Pflichtmerkmal für Schüler/innen (fehlend → Aufgabe, kein Blocker, UC-201 Schritt 5). |
| Schutzstufe | `Schutzstufe` |  |  |

### Merkmalauswahl

**Stammsatz**

Zulässiger Wert einer Auswahl-Merkmalart (normalisiert statt Liste in einer Spalte).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| MerkmalartId | `Guid` | → Merkmalart |  |
| Schluessel | `string` |  |  |
| Text | `string` |  |  |

### Merkmal

**bitemporal** · Gegenstand: PersonId, MerkmalartId (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| PersonId | `Guid` | → Person |  |
| MerkmalartId | `Guid` | → Merkmalart |  |
| Wert | `string` |  |  |
| Nachweis | `string?` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Haushalt

**Stammsatz**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| Bezeichnung | `string` |  |  |

### Anschrift

**bitemporal** · Gegenstand: HaushaltId, OrganisationId (keine überlappenden gültigen Versionen)

Anschrift eines Haushalts oder einer Organisation.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| HaushaltId | `Guid?` | → Haushalt |  |
| OrganisationId | `Guid?` | → Organisation |  |
| Strasse | `string` |  |  |
| Postleitzahl | `string` |  |  |
| Ort | `string` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Wechselrhythmus

**bitemporal** · Gegenstand: KindId (keine überlappenden gültigen Versionen)

Rhythmus des Wechselmodells (FK-02, Klaus 22.11.2026): ein Zyklus von `Zyklustage` Tagen, der am `Bezugstag` beginnt und sich wiederholt (z. B. 14 Tage: eine Woche hier, eine Woche dort). Die Abschnitte stehen in `Wechselabschnitt`, Abweichungen in `Wechselausnahme`. Wer heute zuständig ist, wird zur Laufzeit abgeleitet und nur hervorgehoben, nie als Filter verwendet (NFA-21).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| KindId | `Guid` | → Person |  |
| Bezugstag | `DateOnly` |  | Erster Tag eines Zyklus (Wochentag = Wechseltag bei wochenweisem Wechsel). |
| Zyklustage | `int` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Wechselabschnitt

**bitemporal** · Gegenstand: KindId, Zyklustag (keine überlappenden gültigen Versionen)

Ab Tag `Zyklustag` (0-basiert) im Zyklus lebt das Kind im Haushalt – bis zum nächsten Abschnitt.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| KindId | `Guid` | → Person |  |
| Zyklustag | `int` |  |  |
| HaushaltId | `Guid` | → Haushalt |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Wechselausnahme

**bitemporal** · Gegenstand: KindId (keine überlappenden gültigen Versionen)

Abweichung vom Rhythmus für den Gültigkeitszeitraum (z. B. Ferienregelung, Tausch); geht dem Rhythmus vor.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| KindId | `Guid` | → Person |  |
| HaushaltId | `Guid` | → Haushalt |  |
| Grund | `string?` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Haushaltsmitgliedschaft

**bitemporal** · Gegenstand: HaushaltId, PersonId (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| HaushaltId | `Guid` | → Haushalt |  |
| PersonId | `Guid` | → Person |  |
| Rolle | `Haushaltsrolle` |  |  |
| Hauptwohnung | `bool` |  | Wechselmodell: Hauptwohnung ja/nein. |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Kontaktweg

**bitemporal** · Gegenstand: PersonId, Art, Reihenfolge (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| PersonId | `Guid` | → Person |  |
| Art | `Kontaktart` |  |  |
| Wert | `string` |  |  |
| Verwendung | `Kontaktverwendung` |  |  |
| Reihenfolge | `int` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Zugehoerigkeit

**bitemporal** · Gegenstand: PersonId, SchuleId, Art (keine überlappenden gültigen Versionen)

Person ↔ Schule mit Art und Gültigkeit (FK-00, FK-02). Sorgeberechtigte werden nicht gespeichert, sondern abgeleitet.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| PersonId | `Guid` | → Person |  |
| SchuleId | `Guid` | → Schule |  |
| Art | `Zugehoerigkeitsart` |  |  |
| Abgangsgrund | `string?` |  | Abgangsgrund (Schlüssel des Landesprofils), gesetzt auf der beendenden Version. |
| AufnahmeverfahrenId | `Guid?` | → Aufnahmeverfahren | Bei „angemeldet“: das Aufnahmeverfahren (F8). |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Beschaeftigung

**bitemporal** · Gegenstand: PersonId, SchuleId (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| PersonId | `Guid` | → Person |  |
| SchuleId | `Guid` | → Schule |  |
| Art | `Beschaeftigungsart` |  |  |
| Kuerzel | `string` |  | Kürzel an dieser Schule (Stundenplan, Vertretungsplan), z. B. „BRA“. |
| Wochenstunden | `decimal` |  | Soll-Wochenstunden (Deputat) für Soll/Ist der Unterrichtsverteilung (FK-04 R6). |
| Teilzeit | `bool` |  | Teilzeit (für Baustein TeilzeitSchonen). |
| AbordnungVon | `string?` |  |  |
| AbordnungAn | `string?` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Lehrbefaehigung

**bitemporal** · Gegenstand: PersonId, FachId (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| PersonId | `Guid` | → Person |  |
| FachId | `Guid` | → Fach |  |
| Art | `Lehrbefaehigungsart` |  |  |
| Nachweis | `string?` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Organisation

**Stammsatz**

Organisation im Familienmodell (E5), z. B. Jugendamt als Amtsvormund.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |

### Organisationsangaben

**bitemporal** · Gegenstand: OrganisationId (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| OrganisationId | `Guid` | → Organisation |  |
| Name | `string` |  |  |
| Art | `Organisationsart` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Ansprechperson

**bitemporal** · Gegenstand: OrganisationId, PersonId (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| OrganisationId | `Guid` | → Organisation |  |
| PersonId | `Guid` | → Person |  |
| Funktion | `string` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Sorgebeziehung

**Stammsatz**

Sorgebeziehung Kind ↔ Person oder Organisation (FK-02). Stammsatz, damit Zugangscodes und Abweichungen darauf zeigen können.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| KindId | `Guid` | → Person |  |
| PersonId | `Guid?` | → Person |  |
| OrganisationId | `Guid?` | → Organisation |  |

### Sorgebeziehungsversion

**bitemporal** · Gegenstand: SorgebeziehungId (keine überlappenden gültigen Versionen)

Art und Gültigkeit der Sorgebeziehung, versioniert (Sorgerechtsänderung UC-210 ist eine Änderung ab Datum).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| SorgebeziehungId | `Guid` | → Sorgebeziehung |  |
| Art | `Sorgeart` |  |  |
| Nachweis | `string?` |  | (Schutzstufe Sensibel) |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Befugnisabweichung

**bitemporal** · Gegenstand: SorgebeziehungId, Befugnis (keine überlappenden gültigen Versionen)

Einzelne Abweichung von den Standardbefugnissen (R1: keine Kopie der Befugnisliste).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| SorgebeziehungId | `Guid` | → Sorgebeziehung |  |
| Befugnis | `Befugnis` |  |  |
| Erteilt | `bool` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Sperre

**bitemporal** · Gegenstand: KindId, GesperrtePersonId, Art (keine überlappenden gültigen Versionen) · Schutzstufe Sensibel

Gerichtliche oder behördliche Sperre gegen eine Person in Bezug auf ein Kind (FK-02 R2, Kategorie „sensibel“).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| KindId | `Guid` | → Person |  |
| GesperrtePersonId | `Guid` | → Person |  |
| Art | `Sperrart` |  |  |
| Aktenzeichen | `string?` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Bezugsperson

**bitemporal** · Gegenstand: KindId, PersonId, Funktion (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| KindId | `Guid` | → Person |  |
| PersonId | `Guid` | → Person |  |
| Funktion | `Bezugsfunktion` |  |  |
| Reihenfolge | `int` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Geschwisterbeziehung

**bitemporal** · Gegenstand: KindAId, KindBId (keine überlappenden gültigen Versionen)

Kind A ↔ Kind B (A hat die kleinere Id, damit jedes Paar nur einmal vorkommt).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| KindAId | `Guid` | → Person |  |
| KindBId | `Guid` | → Person |  |
| Art | `Geschwisterart` |  |  |
| Herkunft | `Geschwisterherkunft` |  |  |
| Nachweis | `string?` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### ExterneSchulzugehoerigkeit

**bitemporal** · Gegenstand: PersonId (keine überlappenden gültigen Versionen)

Schulzugehörigkeit außerhalb der Installation, nur für Geschwister mit Nachweis (FA-212, FK-02 R4).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| PersonId | `Guid` | → Person |  |
| Schulname | `string` |  |  |
| Schulnummer | `string?` |  |  |
| Nachweis | `string` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Dublettenausschluss

**Ereignis**

Bewusste Entscheidung „andere Person“ bei der Dublettenprüfung (UC-201), bleibt als Ausschluss gespeichert.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| PersonAId | `Guid` | → Person |  |
| PersonBId | `Guid` | → Person |  |
| VorgangId | `Guid` | → Vorgang |  |


## Schuljahreswechsel

Fachkonzept: FK-03 · Code: `src/SchulPerfekt.Domain/Schuljahreswechsel/`

```mermaid
erDiagram
    Schule ||--o{ Wechselvorhaben : SchuleId
    Schuljahr ||--o{ Wechselvorhaben : VonSchuljahrId
    Schuljahr ||--o{ Wechselvorhaben : NachSchuljahrId
    Wechselvorhaben ||--o{ Wechselstatuswechsel : VorhabenId
    Wechselvorhaben ||--o{ Wechselschritt : VorhabenId
    Wechselvorhaben ||--o{ WechselNeuaufnahme : VorhabenId
    Person ||--o{ WechselNeuaufnahme : PersonId
    Wechselvorhaben ||--o{ WechselAbgang : VorhabenId
    Person ||--o{ WechselAbgang : PersonId
    Wechselvorhaben ||--o{ Versetzungsentscheidung : VorhabenId
    Person ||--o{ Versetzungsentscheidung : PersonId
    Wechselvorhaben ||--o{ Klassenvorgabe : VorhabenId
    Raum |o--o{ Klassenvorgabe : RaumId
    Lerngruppe |o--o{ Klassenvorgabe : VorgaengerKlasseId
    Wechselvorhaben ||--o{ Klassenzuteilung : VorhabenId
    Person ||--o{ Klassenzuteilung : PersonId
    Person ||--o{ Freundeswunsch : KindId
    Person |o--o{ Freundeswunsch : GewuenschtesKindId
    Person ||--o{ Trennungswunsch : KindAId
    Person ||--o{ Trennungswunsch : KindBId
    Wechselvorhaben ||--o{ Wechsellauf : VorhabenId
    Dokument |o--o{ Wechsellauf : BerichtId
    Wechsellauf ||--o{ Befund : LaufId
    Wechselvorhaben ||--o{ Befundquittung : VorhabenId
    Wechsellauf ||--o{ WechselFreigabe : LaufId
    Person ||--o{ WechselFreigabe : PersonId
    Wechsellauf ||--o{ Pruefauftrag : LaufId
    Person ||--o{ Pruefauftrag : PersonId
    Wechselvorhaben ||--o{ Klassenvorgabeleitung : VorhabenId
    Person ||--o{ Klassenvorgabeleitung : PersonId
```

### Wechselvorhaben

**Stammsatz**

Ein Schuljahreswechsel einer Schule von Schuljahr A nach B (FK-03).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| VonSchuljahrId | `Guid` | → Schuljahr |  |
| NachSchuljahrId | `Guid` | → Schuljahr |  |
| Stichtag | `DateOnly` |  | Stichtag (01.08.): ab hier gelten die neuen Klassenzugehörigkeiten. |
| MindestensEinWunschHart | `bool` |  | Ziel „jedes Kind mit mindestens einem erfüllten Freundeswunsch“ hart (R5). |
| HoechstensWiederholerJeKlasse | `int` |  | Höchstzahl Wiederholer je Klasse (R7). |

### Wechselstatuswechsel

**Ereignis**

Statuswechsel des Vorhabens (scharf geschaltet, zurückgenommen) als Ereignis.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| VorhabenId | `Guid` | → Wechselvorhaben |  |
| Status | `Wechselstatus` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Wechselschritt

**Ereignis**

Stand eines der neun Schritte (Ereignis: jede Änderung macht den letzten Lauf veraltet, R2).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| VorhabenId | `Guid` | → Wechselvorhaben |  |
| Nummer | `int` |  |  |
| Stand | `Schrittstand` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### WechselNeuaufnahme

**bitemporal** · Gegenstand: VorhabenId, PersonId (keine überlappenden gültigen Versionen)

Neuaufnahme im Wechsel (Schritt 1): Person aus Aufnahmeverfahren oder Import, Zielklasse folgt in Schritt 4.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| VorhabenId | `Guid` | → Wechselvorhaben |  |
| PersonId | `Guid` | → Person |  |
| Jahrgang | `int` |  |  |
| Quelle | `string` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### WechselAbgang

**bitemporal** · Gegenstand: VorhabenId, PersonId (keine überlappenden gültigen Versionen)

Abgang zum Stichtag − 1 mit Grund (Schritt 2).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| VorhabenId | `Guid` | → Wechselvorhaben |  |
| PersonId | `Guid` | → Person |  |
| Abgangsgrund | `string` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Versetzungsentscheidung

**bitemporal** · Gegenstand: VorhabenId, PersonId (keine überlappenden gültigen Versionen)

Versetzungsentscheidung je Schüler/in (Schritt 3).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| VorhabenId | `Guid` | → Wechselvorhaben |  |
| PersonId | `Guid` | → Person |  |
| Ergebnis | `Versetzungsergebnis` |  |  |
| ZielJahrgang | `int` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Klassenvorgabe

**bitemporal** · Gegenstand: VorhabenId, Name (keine überlappenden gültigen Versionen)

Klasse des neuen Schuljahres mit Kapazität, Klassenleitung und Raum (Schritte 4 und 5).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| VorhabenId | `Guid` | → Wechselvorhaben |  |
| Name | `string` |  |  |
| Jahrgang | `int` |  |  |
| Kapazitaet | `int` |  |  |
| RaumId | `Guid?` | → Raum |  |
| VorgaengerKlasseId | `Guid?` | → Lerngruppe | Klasse des alten Jahres, die hierher wandert (2a → 3a). |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Klassenzuteilung

**bitemporal** · Gegenstand: VorhabenId, PersonId (keine überlappenden gültigen Versionen)

Zuteilung eines Kindes zu einer Klassenvorgabe (Schritt 4), aus Optimierer oder Hand.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| VorhabenId | `Guid` | → Wechselvorhaben |  |
| PersonId | `Guid` | → Person |  |
| Klassenname | `string` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Freundeswunsch

**bitemporal** · Gegenstand: KindId, Rang (keine überlappenden gültigen Versionen)

Freundeswunsch (FK-03, Quelle Anmeldung oder Elterngespräch); Name, solange nicht zuordenbar.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| KindId | `Guid` | → Person |  |
| GewuenschtesKindId | `Guid?` | → Person |  |
| Name | `string?` |  |  |
| Rang | `int` |  |  |
| Quelle | `string` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Trennungswunsch

**bitemporal** · Gegenstand: KindAId, KindBId (keine überlappenden gültigen Versionen) · Schutzstufe Sensibel

Trennungswunsch – immer hart und vertraulich (R6), Kategorie „sensibel“.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| KindAId | `Guid` | → Person |  |
| KindBId | `Guid` | → Person |  |
| Quelle | `string` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Wechsellauf

**eingefroren**

Trockenlauf bzw. Scharfschaltung des Wechsels mit Laufnummer und Bericht (UC-213).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| VorhabenId | `Guid` | → Wechselvorhaben |  |
| Nummer | `int` |  |  |
| Kontext | `Ausfuehrungskontext` |  |  |
| Zeitpunkt | `DateTimeOffset` |  |  |
| Eingabestand | `string` |  | Prüfwert des Eingabestands; weicht er vom aktuellen ab, ist der Lauf veraltet (R2, R3). |
| Startwert | `int` |  |  |
| BerichtId | `Guid?` | → Dokument |  |
| AnzahlAenderungen | `int` |  |  |
| AnzahlPostausgang | `int` |  |  |
| Dauer | `TimeSpan` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Befund

**eingefroren**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| LaufId | `Guid` | → Wechsellauf |  |
| Stufe | `Befundstufe` |  |  |
| Code | `string` |  |  |
| Text | `string` |  |  |
| Schritt | `int` |  |  |

### Befundquittung

**Ereignis**

Quittierung einer Warnung („bewusst so“, nur Warnungen, nicht blockierende Befunde).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| VorhabenId | `Guid` | → Wechselvorhaben |  |
| Code | `string` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### WechselFreigabe

**Ereignis**

Freigabe zur Scharfschaltung (zwei verschiedene Personen mit zweitem Faktor, FA-223).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| LaufId | `Guid` | → Wechsellauf |  |
| PersonId | `Guid` | → Person |  |
| VorgangId | `Guid` | → Vorgang |  |

### Pruefauftrag

**Ereignis**

Prüfauftrag an die künftige Klassenleitung (UC-214).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| LaufId | `Guid` | → Wechsellauf |  |
| Klassenname | `string` |  |  |
| PersonId | `Guid` | → Person |  |
| Passt | `bool?` |  |  |
| Anmerkung | `string?` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Klassenvorgabeleitung

**bitemporal** · Gegenstand: VorhabenId, Klassenname, PersonId (keine überlappenden gültigen Versionen)

Klassenleitung der geplanten Klasse im Vorhaben; mehrere Einträge mit „Leitung“ = Teamklassenleitung.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| VorhabenId | `Guid` | → Wechselvorhaben |  |
| Klassenname | `string` |  |  |
| PersonId | `Guid` | → Person |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |


## Schuljahr und Stundenplan

Fachkonzept: FK-04 · Code: `src/SchulPerfekt.Domain/Stundenplan/`

```mermaid
erDiagram
    Schule ||--o{ Schuljahr : SchuleId
    Schuljahr ||--o{ Schuljahresabschnitt : SchuljahrId
    Schuljahr ||--o{ Kalenderstand : SchuljahrId
    Kalenderstand ||--o{ Kalendereintrag : KalenderstandId
    Kalendereintrag ||--o{ KalendereintragLerngruppe : KalendereintragId
    Lerngruppe ||--o{ KalendereintragLerngruppe : LerngruppeId
    Schule ||--o{ Zeitraster : SchuleId
    Zeitraster ||--o{ Zeitfenster : ZeitrasterId
    Schule ||--o{ Rasterzuordnung : SchuleId
    Zeitraster ||--o{ Rasterzuordnung : ZeitrasterId
    Lerngruppe |o--o{ Rasterzuordnung : LerngruppeId
    Schule ||--o{ Fach : SchuleId
    Fach ||--o{ Fachangaben : FachId
    Schule ||--o{ Raum : SchuleId
    Raum ||--o{ Raumangaben : RaumId
    Standort |o--o{ Raumangaben : StandortId
    Raum ||--o{ Raummerkmal : RaumId
    Raum ||--o{ Raumverfuegbarkeit : RaumId
    Schule ||--o{ Faechergruppe : SchuleId
    Faechergruppe ||--o{ Faechergruppenangaben : FaechergruppeId
    Faechergruppe ||--o{ Faechergruppenfach : FaechergruppeId
    Fach ||--o{ Faechergruppenfach : FachId
    Raum ||--o{ Lagerort : RaumId
    Schule ||--o{ Lerngruppe : SchuleId
    Schuljahr ||--o{ Lerngruppe : SchuljahrId
    Lerngruppe ||--o{ Lerngruppenangaben : LerngruppeId
    Standort |o--o{ Lerngruppenangaben : StandortId
    Raum |o--o{ Lerngruppenangaben : KlassenraumId
    Lerngruppe ||--o{ Lerngruppenmitgliedschaft : LerngruppeId
    Person ||--o{ Lerngruppenmitgliedschaft : PersonId
    Lerngruppe ||--o{ Lerngruppenableitung : LerngruppeId
    Lerngruppe ||--o{ Lerngruppenableitung : QuellKlasseId
    Lerngruppe ||--o{ Klassenleitung : KlasseId
    Person ||--o{ Klassenleitung : PersonId
    Schule ||--o{ Unterricht : SchuleId
    Schuljahr ||--o{ Unterricht : SchuljahrId
    Fach ||--o{ Unterricht : FachId
    Unterricht ||--o{ Unterrichtsumfang : UnterrichtId
    Unterricht ||--o{ UnterrichtLerngruppe : UnterrichtId
    Lerngruppe ||--o{ UnterrichtLerngruppe : LerngruppeId
    Unterricht ||--o{ UnterrichtLehrkraft : UnterrichtId
    Person ||--o{ UnterrichtLehrkraft : PersonId
    Schule ||--o{ Planstand : SchuleId
    Schuljahr ||--o{ Planstand : SchuljahrId
    Planstand |o--o{ Planstand : VorgaengerId
    Planstand ||--o{ Planeintrag : PlanstandId
    Unterricht ||--o{ Planeintrag : UnterrichtId
    Raum |o--o{ Planeintrag : RaumId
    Schule ||--o{ Stundeninstanz : SchuleId
    Unterricht ||--o{ Stundeninstanz : UnterrichtId
    Planstand ||--o{ Stundeninstanz : PlanstandId
    Schule ||--o{ Importzuordnung : SchuleId
```

### Schuljahr

**Stammsatz**

Schuljahr (in NRW und BW 01.08.–31.07.).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Name | `string` |  |  |
| Beginn | `DateOnly` |  |  |
| Ende | `DateOnly` |  | Letzter Tag (inklusive). |

### Schuljahresabschnitt

**Stammsatz**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuljahrId | `Guid` | → Schuljahr |  |
| Name | `string` |  |  |
| Beginn | `DateOnly` |  |  |
| Ende | `DateOnly` |  |  |

### Kalenderstand

**Planstand**

Fassung des Schuljahreskalenders (Planstand, UC-301).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuljahrId | `Guid` | → Schuljahr |  |
| Nummer | `int` |  |  |
| Status | `Planstatus` |  |  |
| ErstelltDurchId | `Guid` | → Vorgang |  |
| FreigegebenDurchId | `Guid?` | → Vorgang |  |

### Kalendereintrag

**Planstand**

Eintrag des Kalenderstands (Datum bzw. Zeitraum, Art, Bezeichnung, Herkunft).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| KalenderstandId | `Guid` | → Kalenderstand |  |
| Von | `DateOnly` |  |  |
| Bis | `DateOnly` |  | Letzter Tag (inklusive). |
| Art | `Kalendertagart` |  |  |
| Bezeichnung | `string` |  |  |
| Herkunft | `Kalenderherkunft` |  | Amtliche Kalenderdatei, Feiertagsberechnung oder Schule. |
| Kennung | `string?` |  | UID aus der Kalenderdatei, um den Zeitraum beim nächsten Import wiederzuerkennen; nur bei Herkunft Ferienkalender. |
| FuerAlle | `bool` |  | Sondertage gelten für alle Lerngruppen, außer es gibt Einträge in `KalendereintragLerngruppe`. |

### KalendereintragLerngruppe

**Planstand**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| KalendereintragId | `Guid` | → Kalendereintrag |  |
| LerngruppeId | `Guid` | → Lerngruppe |  |

### Zeitraster

**Stammsatz**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Name | `string` |  |  |

### Zeitfenster

**bitemporal** · Gegenstand: ZeitrasterId, Nummer, Art (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| ZeitrasterId | `Guid` | → Zeitraster |  |
| Nummer | `int` |  |  |
| Beginn | `TimeOnly` |  |  |
| Ende | `TimeOnly` |  |  |
| Art | `Zeitfensterart` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Rasterzuordnung

**bitemporal** · Gegenstand: SchuleId, Jahrgang, LerngruppeId, Wochentag (keine überlappenden gültigen Versionen)

Welches Raster für welchen Jahrgang bzw. welche Lerngruppe an welchem Wochentag gilt (E6).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| SchuleId | `Guid` | → Schule |  |
| ZeitrasterId | `Guid` | → Zeitraster |  |
| Jahrgang | `int?` |  | Jahrgang oder `null` = alle. |
| LerngruppeId | `Guid?` | → Lerngruppe |  |
| Wochentag | `DayOfWeek?` |  | Wochentag oder `null` = alle. |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Fach

**Stammsatz**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |

### Fachangaben

**bitemporal** · Gegenstand: FachId (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| FachId | `Guid` | → Fach |  |
| Kuerzel | `string` |  |  |
| Name | `string` |  |  |
| Landesschluessel | `string?` |  | Statistikschlüssel aus dem Landesprofil; `null` bei schulischen Fächern. |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Raum

**Stammsatz**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |

### Raumangaben

**bitemporal** · Gegenstand: RaumId (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| RaumId | `Guid` | → Raum |  |
| StandortId | `Guid?` | → Standort |  |
| Name | `string` |  |  |
| Art | `Raumart` |  |  |
| Plaetze | `int` |  |  |
| Barrierefrei | `bool` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Raummerkmal

**bitemporal** · Gegenstand: RaumId, Merkmal (keine überlappenden gültigen Versionen)

Merkmal eines Raums (Fachraum Musik …), normalisiert.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| RaumId | `Guid` | → Raum |  |
| Merkmal | `string` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Raumverfuegbarkeit

**bitemporal** · Gegenstand: RaumId, Wochentag, Beginn (keine überlappenden gültigen Versionen)

Nutzungszeit eines Raums für die Schule (FA-325): Hat ein Raum Einträge, ist er nur in diesen Zeitfenstern nutzbar – etwa eine städtische Sporthalle laut Hallenbelegungsplan des Schulträgers („Di ab 10:00“). Ohne Einträge ist der Raum immer nutzbar. Der Stundenplaner bildet die Uhrzeiten auf das Zeitraster ab.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| RaumId | `Guid` | → Raum |  |
| Wochentag | `DayOfWeek` |  |  |
| Beginn | `TimeOnly` |  |  |
| Ende | `TimeOnly` |  |  |
| Quelle | `string` |  | Herkunft, z. B. „Hallenbelegungsplan der Stadt 2026/27“. |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Faechergruppe

**Stammsatz**

Fächergruppe der Schule (z. B. „Hauptfächer“), auf die Stundenplanregeln verweisen (FA-326).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |

### Faechergruppenangaben

**bitemporal** · Gegenstand: FaechergruppeId (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| FaechergruppeId | `Guid` | → Faechergruppe |  |
| Name | `string` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Faechergruppenfach

**bitemporal** · Gegenstand: FaechergruppeId, FachId (keine überlappenden gültigen Versionen)

Fach in einer Fächergruppe (normalisiert, bitemporal).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| FaechergruppeId | `Guid` | → Faechergruppe |  |
| FachId | `Guid` | → Fach |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Lagerort

**bitemporal** · Gegenstand: LagerortId (keine überlappenden gültigen Versionen)

Lagerort unter einem Raum (vorbereitet für Sammlungen, Phase 3).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| LagerortId | `Guid` | polymorph |  |
| RaumId | `Guid` | → Raum |  |
| UebergeordnetId | `Guid?` | polymorph |  |
| Bezeichnung | `string` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Lerngruppe

**Stammsatz**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| SchuljahrId | `Guid` | → Schuljahr |  |
| Art | `Lerngruppenart` |  |  |

### Lerngruppenangaben

**bitemporal** · Gegenstand: LerngruppeId (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| LerngruppeId | `Guid` | → Lerngruppe |  |
| Name | `string` |  |  |
| Jahrgang | `int?` |  |  |
| StandortId | `Guid?` | → Standort |  |
| KlassenraumId | `Guid?` | → Raum |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Lerngruppenmitgliedschaft

**bitemporal** · Gegenstand: LerngruppeId, PersonId (keine überlappenden gültigen Versionen)

Ausdrückliche Mitgliedschaft in einer Lerngruppe; für Klassen = Klassenzugehörigkeit (FK-02).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| LerngruppeId | `Guid` | → Lerngruppe |  |
| PersonId | `Guid` | → Person |  |
| Anlass | `Mitgliedschaftsanlass` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Lerngruppenableitung

**bitemporal** · Gegenstand: LerngruppeId, QuellKlasseId (keine überlappenden gültigen Versionen)

Kurs nimmt eine Klasse geschlossen auf (abgeleitete Mitgliedschaft folgt Klassenwechseln, FK-04).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| LerngruppeId | `Guid` | → Lerngruppe |  |
| QuellKlasseId | `Guid` | → Lerngruppe |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Klassenleitung

**bitemporal** · Gegenstand: KlasseId, PersonId (keine überlappenden gültigen Versionen)

Klassenleitung einer Person für eine Klasse (FK-04); bei Jahrgangsstufen der Oberstufe (Lerngruppe „EF“, „Q1“, „Q2“) die Stufenleitung bzw. Beratung. Mehrere Personen mit Funktion „Leitung“ bilden eine Teamklassenleitung (Klaus, 22.11.2026); je Klasse und Person höchstens eine gültige Version.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| KlasseId | `Guid` | → Lerngruppe |  |
| PersonId | `Guid` | → Person |  |
| Funktion | `Klassenleitungsfunktion` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Unterricht

**Stammsatz**

Grundeinheit der Unterrichtsverteilung: Lerngruppe(n) × Fach × Lehrkraft/-kräfte × Wochenstunden.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| SchuljahrId | `Guid` | → Schuljahr |  |
| FachId | `Guid` | → Fach |  |
| Kopplung | `string?` |  | Kopplung (Religion/Ethik-Band): Unterrichte mit gleicher Kennung liegen zur selben Zeit. |

### Unterrichtsumfang

**bitemporal** · Gegenstand: UnterrichtId (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| UnterrichtId | `Guid` | → Unterricht |  |
| Wochenstunden | `decimal` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### UnterrichtLerngruppe

**bitemporal** · Gegenstand: UnterrichtId, LerngruppeId (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| UnterrichtId | `Guid` | → Unterricht |  |
| LerngruppeId | `Guid` | → Lerngruppe |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### UnterrichtLehrkraft

**bitemporal** · Gegenstand: UnterrichtId, PersonId (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| UnterrichtId | `Guid` | → Unterricht |  |
| PersonId | `Guid` | → Person |  |
| Anteil | `decimal` |  | Anteil an den Wochenstunden (Teamteaching 0,5). |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Planstand

**Planstand**

Fassung des Stundenplans (FK-04 R1).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| SchuljahrId | `Guid` | → Schuljahr |  |
| Nummer | `int` |  |  |
| GueltigAb | `DateOnly` |  |  |
| Status | `Planstatus` |  |  |
| Herkunft | `Planherkunft` |  |  |
| VorgaengerId | `Guid?` | → Planstand |  |
| ErstelltDurchId | `Guid` | → Vorgang |  |
| FreigegebenDurchId | `Guid?` | → Vorgang |  |

### Planeintrag

**Planstand**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| PlanstandId | `Guid` | → Planstand |  |
| UnterrichtId | `Guid` | → Unterricht |  |
| Wochentag | `DayOfWeek` |  |  |
| Stunde | `int` |  |  |
| RaumId | `Guid?` | → Raum |  |
| Wochenregel | `Wochenregel` |  |  |

### Stundeninstanz

**Ereignis**

Eine konkrete Stunde: Datum × Zeitfenster × Unterricht (FK-04 R2). Die Id ist deterministisch aus diesen drei Angaben; gespeichert wird die Instanz erst, wenn etwas auf sie verweist, und trägt dann den Planstand ihrer Entstehung (FK-00 R4).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Datum | `DateOnly` |  |  |
| Stunde | `int` |  |  |
| UnterrichtId | `Guid` | → Unterricht |  |
| PlanstandId | `Guid` | → Planstand |  |

### Importzuordnung

**Ereignis**

Gespeicherte Zuordnung eines Importschlüssels (Lehrkraftkürzel, Klassenname …) zu einem Gegenstand (UC-304 Schritt 2).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Art | `string` |  | „Lehrkraft“, „Lerngruppe“, „Fach“, „Raum“. |
| Schluessel | `string` |  |  |
| ZielId | `Guid` | polymorph |  |


## Planungsmodell und Optimierer

Fachkonzept: FK-05 · Code: `src/SchulPerfekt.Domain/Planung/`

```mermaid
erDiagram
    Schule ||--o{ Regel : SchuleId
    Person |o--o{ Regel : PersonId
    Wunsch |o--o{ Regel : WunschId
    KiAufruf |o--o{ Regel : KiAufrufId
    Regel ||--o{ Regelversion : RegelId
    Regelversion ||--o{ Regelparameter : RegelversionId
    Schule ||--o{ Wunsch : SchuleId
    Person ||--o{ Wunsch : PersonId
    Schule ||--o{ Planungslauf : SchuleId
    Planstand |o--o{ Planungslauf : PlanstandId
    Planungslauf ||--o{ Laufregel : LaufId
    Regelversion ||--o{ Laufregel : RegelversionId
    Planungslauf ||--o{ Vorschlagsentscheidung : LaufId
    Stundeninstanz ||--o{ Vorschlagsentscheidung : StundeninstanzId
    Person |o--o{ Vorschlagsentscheidung : LehrkraftId
    Raum |o--o{ Vorschlagsentscheidung : RaumId
    Planungslauf ||--o{ Verletzung : LaufId
    Regelversion |o--o{ Verletzung : RegelversionId
    Person |o--o{ Verletzung : PersonId
```

### Regel

**Stammsatz**

Eine Regel aus dem Bausteinkatalog mit Werten (FK-05). Stammsatz; Inhalt versioniert in `Regelversion`.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| PersonId | `Guid?` | → Person | Person, deren Wunsch die Regel ist (Lehrkraft) bzw. für die sie gilt. |
| WunschId | `Guid?` | → Wunsch | Wunsch, aus dem die Regel entstand. |
| KiAufrufId | `Guid?` | → KiAufruf | KI-Aufruf, der die Regel vorgeschlagen hat (FK-10 R5). |

### Regelversion

**bitemporal** · Gegenstand: RegelId (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| RegelId | `Guid` | → Regel |  |
| Baustein | `string` |  | Name des Bausteins aus dem Katalog, z. B. „NichtVerfuegbar“. |
| Haerte | `Haerte` |  |  |
| Gewicht | `Gewichtsstufe` |  |  |
| Status | `Regelstatus` |  |  |
| Quelle | `Regelquelle` |  |  |
| QuelleText | `string` |  | Lesbare Quelle („Wunsch von BRA vom 03.09.“, „Schulregel“). |
| Aufgabe | `Planungsaufgabe` |  |  |
| Klartext | `string` |  | Klartext der Regel („Dienstags in der 1. und 2. Stunde möglichst nicht“). |
| Vertraulich | `bool` |  | Vertrauliche Regel (Trennungswunsch, Abordnung): Begründungen gegenüber anderen nennen sie nicht. |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Regelparameter

**Ereignis**

Parameter einer Regelversion (normalisiert statt JSON).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| RegelversionId | `Guid` | → Regelversion |  |
| Name | `string` |  |  |
| Wert | `string` |  |  |

### Wunsch

**Ereignis** · Schutzstufe Sensibel

Natürlichsprachlicher Wunsch einer Lehrkraft (UC-403). Der Text ist sensibel; Gründe werden nicht als Regelinhalt gespeichert.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| PersonId | `Guid` | → Person |  |
| Text | `string` |  |  |
| NichtAbbildbar | `string?` |  | Hinweis für die planende Person, wenn ein Teil „nicht abbildbar“ war (F4). |
| VorgangId | `Guid` | → Vorgang |  |

### Planungslauf

**Ereignis**

Eine Ausführung der Planungsschicht (FK-05 R5): reproduzierbar über Modellfassung, Wissenszeit, Verfahren, Startwert.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Aufgabe | `Planungsaufgabe` |  |  |
| Datum | `DateOnly` |  | Planungstag (Vertretung) bzw. Stichtag. |
| Wissenszeit | `DateTimeOffset` |  |  |
| Verfahren | `string` |  |  |
| Startwert | `int` |  |  |
| Dauer | `TimeSpan` |  |  |
| Zielwert | `long` |  |  |
| Status | `Laufstatus` |  |  |
| PlanstandId | `Guid?` | → Planstand | Stundenplan: Entwurf, den dieser Lauf erzeugt hat (leer bei Vertretung, Klassenbildung oder Unlösbarkeit). |
| VorgangId | `Guid` | → Vorgang |  |

### Laufregel

**Ereignis**

Modellfassung des Laufs: welche Regelversionen aktiv waren.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| LaufId | `Guid` | → Planungslauf |  |
| RegelversionId | `Guid` | → Regelversion |  |

### Vorschlagsentscheidung

**Ereignis**

Vorschlag des Laufs je offenem Fall (Entwurf, wird erst durch Freigabe zur Maßnahme).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| LaufId | `Guid` | → Planungslauf |  |
| StundeninstanzId | `Guid` | → Stundeninstanz |  |
| LehrkraftId | `Guid?` | → Person |  |
| RaumId | `Guid?` | → Raum |  |
| Begruendung | `string` |  |  |
| GeaendertGegenueberFreigabe | `bool` |  | Gegenüber dem freigegebenen Stand geändert (FK-06 R5). |

### Verletzung

**Ereignis**

Nicht erfülltes weiches Ziel im Ergebnis eines Laufs.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| LaufId | `Guid` | → Planungslauf |  |
| RegelversionId | `Guid?` | → Regelversion |  |
| PersonId | `Guid?` | → Person |  |
| Gewicht | `Gewichtsstufe` |  |  |
| Text | `string` |  |  |


## Vertretungsplanung

Fachkonzept: FK-06 · Code: `src/SchulPerfekt.Domain/Vertretung/`

```mermaid
erDiagram
    Schule ||--o{ Abwesenheit : SchuleId
    Person |o--o{ Abwesenheit : PersonId
    Lerngruppe |o--o{ Abwesenheit : LerngruppeId
    Raum |o--o{ Abwesenheit : RaumId
    Abwesenheit ||--o{ Abwesenheitszeitraum : AbwesenheitId
    Abwesenheit ||--o{ Abwesenheitsentscheidung : AbwesenheitId
    Schule ||--o{ Vertretungsplanstand : SchuleId
    Planungslauf |o--o{ Vertretungsplanstand : LaufId
    Vertretungsplanstand ||--o{ Massnahme : VertretungsplanstandId
    Stundeninstanz ||--o{ Massnahme : StundeninstanzId
    Person |o--o{ Massnahme : LehrkraftId
    Raum |o--o{ Massnahme : RaumId
    Stundeninstanz |o--o{ Massnahme : ZielStundeninstanzId
    Massnahme ||--o{ Vertretungskenntnisnahme : MassnahmeId
    Person ||--o{ Vertretungskenntnisnahme : PersonId
    Stundeninstanz ||--o{ Arbeitsauftrag : StundeninstanzId
```

### Abwesenheit

**Stammsatz**

Abwesenheit von Person, Lerngruppe oder Raum (FK-06). Zeitraum und Art sind versioniert (früher gesund = Korrektur).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Betroffenenart | `Betroffenenart` |  |  |
| PersonId | `Guid?` | → Person |  |
| LerngruppeId | `Guid?` | → Lerngruppe |  |
| RaumId | `Guid?` | → Raum |  |
| GemeldetDurchId | `Guid` | → Vorgang |  |

### Abwesenheitszeitraum

**bitemporal** · Gegenstand: AbwesenheitId (keine überlappenden gültigen Versionen)

Zeitraum der Abwesenheit in Tagen [GueltigVon, GueltigBis), am ersten Tag optional ab Stunde, am letzten Tag optional bis Stunde.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| AbwesenheitId | `Guid` | → Abwesenheit |  |
| Art | `Abwesenheitsart` |  | (Schutzstufe Sensibel) |
| AbStunde | `int?` |  | Erste betroffene Stunde am ersten Tag (z. B. geht um 9:40 nach Hause → ab 3. Stunde). |
| BisStunde | `int?` |  | Letzte betroffene Stunde am letzten Tag. |
| Bemerkung | `string?` |  | (Schutzstufe Sensibel) |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Abwesenheitsentscheidung

**Ereignis**

Statuswechsel einer Abwesenheit (Genehmigung, Ablehnung, Zurückziehen) als Ereignis.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| AbwesenheitId | `Guid` | → Abwesenheit |  |
| Status | `Abwesenheitsstatus` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Vertretungsplanstand

**Planstand**

Freigegebene Fassung der Maßnahmen eines Tages (Stand 1 um 7:05, Stand 2 um 9:50).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Datum | `DateOnly` |  |  |
| Nummer | `int` |  |  |
| Status | `Planstatus` |  |  |
| LaufId | `Guid?` | → Planungslauf |  |
| ErstelltDurchId | `Guid` | → Vorgang |  |
| FreigegebenDurchId | `Guid?` | → Vorgang |  |

### Massnahme

**Planstand**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| VertretungsplanstandId | `Guid` | → Vertretungsplanstand |  |
| StundeninstanzId | `Guid` | → Stundeninstanz |  |
| Art | `Massnahmenart` |  |  |
| LehrkraftId | `Guid?` | → Person |  |
| RaumId | `Guid?` | → Raum |  |
| ZielStundeninstanzId | `Guid?` | → Stundeninstanz | Bei Verlegung oder Zusammenlegung: Ziel-Stundeninstanz. |
| Begruendung | `string` |  | Begründung aus den Regeln (FA-406), ohne Abwesenheitsgrund. |
| Statistikschluessel | `string` |  | Statistikschlüssel aus dem Landesprofil, beim Freigeben gespeichert (FK-06 R10). |
| Hinweis | `string?` |  | Hinweis an die Lerngruppe („Mathe entfällt“). |

### Vertretungskenntnisnahme

**Ereignis**

Kenntnisnahme einer Vertretung durch die Vertretungslehrkraft.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| MassnahmeId | `Guid` | → Massnahme |  |
| PersonId | `Guid` | → Person |  |
| Zeitpunkt | `DateTimeOffset` |  |  |

### Arbeitsauftrag

**Ereignis**

Material und Aufgabe der abwesenden Lehrkraft zu einer Stundeninstanz (UC-406).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| StundeninstanzId | `Guid` | → Stundeninstanz |  |
| Text | `string` |  |  |
| VorgangId | `Guid` | → Vorgang |  |


## Klassenbuch und Anwesenheit

Fachkonzept: FK-07 · Code: `src/SchulPerfekt.Domain/Klassenbuch/`

```mermaid
erDiagram
    Stundeninstanz ||--o{ Stundeneintrag : StundeninstanzId
    Person ||--o{ Stundeneintrag : PersonId
    Stundeneintrag |o--o{ Stundeneintrag : KorrigiertId
    Lerngruppe ||--o{ AufgabeAnLerngruppe : LerngruppeId
    Stundeninstanz |o--o{ AufgabeAnLerngruppe : StundeninstanzId
    AufgabeAnLerngruppe ||--o{ Zwischenstand : AufgabeId
    Person ||--o{ Zwischenstand : PersonId
    Stundeninstanz ||--o{ Anwesenheitserfassung : StundeninstanzId
    Person ||--o{ Anwesenheitserfassung : PersonId
    Anwesenheitserfassung ||--o{ Beobachtung : ErfassungId
    Person ||--o{ Beobachtung : PersonId
    Schule ||--o{ Entschuldigung : SchuleId
    Person ||--o{ Entschuldigung : KindId
    Entschuldigung ||--o{ Entschuldigungsentscheidung : EntschuldigungId
    Lerngruppe ||--o{ Abzeichnung : KlasseId
    Person ||--o{ Abzeichnung : PersonId
    Person ||--o{ Befreiung : KindId
    Fach |o--o{ Befreiung : FachId
    Schule ||--o{ SchulischeVeranstaltung : SchuleId
    Lerngruppe |o--o{ SchulischeVeranstaltung : LerngruppeId
    Nachricht |o--o{ SchulischeVeranstaltung : NachrichtId
    SchulischeVeranstaltung ||--o{ Veranstaltungsbegleitung : VeranstaltungId
    Person ||--o{ Veranstaltungsbegleitung : PersonId
    SchulischeVeranstaltung ||--o{ Veranstaltungsteilnahme : VeranstaltungId
    Person ||--o{ Veranstaltungsteilnahme : PersonId
```

### Stundeneintrag

**Ereignis**

Klassenbuchseite einer Stundeninstanz (FK-07). Korrektur = neuer Eintrag mit Verweis und Grund.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| StundeninstanzId | `Guid` | → Stundeninstanz |  |
| Thema | `string` |  |  |
| Material | `string?` |  |  |
| Bemerkung | `string?` |  |  |
| PersonId | `Guid` | → Person |  |
| VorgangId | `Guid` | → Vorgang |  |
| KorrigiertId | `Guid?` | → Stundeneintrag | Dieser Eintrag ersetzt den genannten (Korrektur mit Grund im Vorgang). |

### AufgabeAnLerngruppe

**Ereignis**

Hausaufgabe als eigener Gegenstand (FK-07, vorbereitet für Langzeit- und Lern-App-Aufgaben).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| LerngruppeId | `Guid` | → Lerngruppe |  |
| StundeninstanzId | `Guid?` | → Stundeninstanz |  |
| Art | `Aufgabenart` |  |  |
| Text | `string` |  |  |
| Frist | `DateOnly?` |  |  |
| AufwandMinuten | `int?` |  |  |
| Quelle | `string` |  |  |
| ExterneKennung | `string?` |  |  |
| Zielwert | `decimal?` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Zwischenstand

**Ereignis**

Zwischenstand einer Aufgabe je Person (Phase 2; Fortschritt wird berechnet, R10).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| AufgabeId | `Guid` | → AufgabeAnLerngruppe |  |
| PersonId | `Guid` | → Person |  |
| Wert | `decimal` |  |  |
| Quelle | `string` |  |  |
| Zeitpunkt | `DateTimeOffset` |  |  |

### Anwesenheitserfassung

**Ereignis**

Anwesenheitserfassung einer Stunde: Grundannahme „alle anwesend“ plus Beobachtungen (R1). Gerätezeit für Offline (R4).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| StundeninstanzId | `Guid` | → Stundeninstanz |  |
| PersonId | `Guid` | → Person |  |
| Geraet | `string?` |  |  |
| Geraetezeit | `DateTimeOffset` |  |  |
| Eingangszeit | `DateTimeOffset` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Beobachtung

**Ereignis**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| ErfassungId | `Guid` | → Anwesenheitserfassung |  |
| PersonId | `Guid` | → Person |  |
| Art | `Beobachtungsart` |  |  |
| Minuten | `int?` |  |  |
| Uhrzeit | `TimeOnly?` |  |  |

### Entschuldigung

**Ereignis**

Nachgereichte Entschuldigung (UC-505). Entscheidung der Klassenleitung als eigenes Ereignis.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| KindId | `Guid` | → Person |  |
| Von | `DateOnly` |  |  |
| Bis | `DateOnly` |  |  |
| Attest | `bool` |  |  |
| Bemerkung | `string?` |  | (Schutzstufe Sensibel) |
| VorgangId | `Guid` | → Vorgang |  |

### Entschuldigungsentscheidung

**Ereignis**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| EntschuldigungId | `Guid` | → Entschuldigung |  |
| Angenommen | `bool` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Abzeichnung

**Ereignis**

Wöchentliche Abzeichnung der Klassenleitung (UC-508).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| KlasseId | `Guid` | → Lerngruppe |  |
| Wochenbeginn | `DateOnly` |  |  |
| PersonId | `Guid` | → Person |  |
| VorgangId | `Guid` | → Vorgang |  |

### Befreiung

**bitemporal** · Gegenstand: KindId, Art (keine überlappenden gültigen Versionen)

Befreiung mit Zeitraum (z. B. Sport mit Attest) als Erklärung (UC-503).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| KindId | `Guid` | → Person |  |
| Art | `Befreiungsart` |  |  |
| FachId | `Guid?` | → Fach |  |
| Nachweis | `string?` |  | (Schutzstufe Sensibel) |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### SchulischeVeranstaltung

**Stammsatz**

Schulische Veranstaltung (Ausflug, Fahrt, Fest, Wettbewerb; FA-903, Wirkungskette W6) mit Teilnehmenden – Erklärung „schulisch veranlasst“ im Klassenbuch. Genehmigt die Schulleitung, gehen Elternbrief mit Zusage/Absage und die Abwesenheit der Begleitung (für die Vertretung) raus.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Bezeichnung | `string` |  |  |
| Von | `DateOnly` |  |  |
| Bis | `DateOnly` |  |  |
| Art | `Veranstaltungsart` |  |  |
| LerngruppeId | `Guid?` | → Lerngruppe | Lerngruppe, die teilnimmt (null: Teilnehmende einzeln). |
| Ort | `string` |  |  |
| KostenJeKind | `decimal?` |  | Kosten je Kind in Euro (Obergrenze laut Fahrtenkonzept ⚑). |
| NachrichtId | `Guid?` | → Nachricht | Elternbrief mit Zusage/Absage (entsteht mit der Genehmigung). |
| ErstelltDurchId | `Guid` | → Vorgang |  |
| GenehmigtDurchId | `Guid?` | → Vorgang |  |
| Oeffentlich | `bool` |  | Auf öffentlichen Monitoren (Foyer) unter „Demnächst“ zeigen (FA-911); sonst nur im Lehrerzimmer. |

### Veranstaltungsbegleitung

**bitemporal** · Gegenstand: VeranstaltungId, PersonId (keine überlappenden gültigen Versionen)

Begleitende Beschäftigte einer Veranstaltung (wirkt als Abwesenheit „Fahrt“ auf die Vertretungsplanung).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| VeranstaltungId | `Guid` | → SchulischeVeranstaltung |  |
| PersonId | `Guid` | → Person |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Veranstaltungsteilnahme

**bitemporal** · Gegenstand: VeranstaltungId, PersonId (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| VeranstaltungId | `Guid` | → SchulischeVeranstaltung |  |
| PersonId | `Guid` | → Person |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |


## Krankmeldung und Elternkommunikation

Fachkonzept: FK-08 · Code: `src/SchulPerfekt.Domain/Kommunikation/`

```mermaid
erDiagram
    Schule ||--o{ Schuelerabwesenheit : SchuleId
    Person ||--o{ Schuelerabwesenheit : KindId
    Schuelerabwesenheit ||--o{ Schuelerabwesenheitszeitraum : SchuelerabwesenheitId
    Schuelerabwesenheit ||--o{ Meldungskenntnisnahme : SchuelerabwesenheitId
    Person ||--o{ Meldungskenntnisnahme : PersonId
    Schule ||--o{ Beurlaubungsantrag : SchuleId
    Person ||--o{ Beurlaubungsantrag : KindId
    Beurlaubungsantrag ||--o{ Beurlaubungsentscheidung : AntragId
    Dokument |o--o{ Beurlaubungsentscheidung : BescheidId
    Schule ||--o{ Nachricht : SchuleId
    Person |o--o{ Nachricht : AbsenderPersonId
    Einwilligungstext |o--o{ Nachricht : EinwilligungstextId
    Nachricht ||--o{ Nachrichtenziel : NachrichtId
    Lerngruppe |o--o{ Nachrichtenziel : LerngruppeId
    Person |o--o{ Nachrichtenziel : KindId
    Nachricht ||--o{ Antwortoption : NachrichtId
    Nachricht ||--o{ Empfaengerzuordnung : NachrichtId
    Person ||--o{ Empfaengerzuordnung : KindId
    Person |o--o{ Empfaengerzuordnung : PersonId
    Organisation |o--o{ Empfaengerzuordnung : OrganisationId
    Haushalt |o--o{ Empfaengerzuordnung : HaushaltId
    Nachricht ||--o{ Zustellung : NachrichtId
    Person |o--o{ Zustellung : PersonId
    Organisation |o--o{ Zustellung : OrganisationId
    Postausgangseintrag |o--o{ Zustellung : PostausgangId
    Zustellung ||--o{ ZustellungEmpfaenger : ZustellungId
    Empfaengerzuordnung ||--o{ ZustellungEmpfaenger : EmpfaengerzuordnungId
    Zustellung ||--o{ Zustellstatuswechsel : ZustellungId
    Nachricht ||--o{ Bestaetigung : NachrichtId
    Person ||--o{ Bestaetigung : KindId
    Person ||--o{ Bestaetigung : PersonId
    Schule ||--o{ Einwilligungszweck : SchuleId
    Einwilligungszweck ||--o{ Einwilligungstext : ZweckId
    Person ||--o{ Einwilligung : KindId
    Einwilligungszweck ||--o{ Einwilligung : ZweckId
    Einwilligungstext ||--o{ Einwilligung : TextId
    Person ||--o{ Einwilligung : ErteiltDurchId
    Person ||--o{ Kontaktaenderungsantrag : PersonId
    Schule ||--o{ Feedzugang : SchuleId
    Schule ||--o{ Neuigkeit : SchuleId
    Person ||--o{ Neuigkeit : ErstelltVonId
    Schule ||--o{ Infoveranstaltung : SchuleId
    Infoveranstaltung ||--o{ Infoanmeldung : InfoveranstaltungId
    Schule ||--o{ Telefonnotiz : SchuleId
    Person |o--o{ Telefonnotiz : PersonId
```

### Schuelerabwesenheit

**Stammsatz**

Krankmeldung bzw. Abwesenheitsmeldung für ein Kind (FK-08) – eine Erklärung für das Klassenbuch.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| KindId | `Guid` | → Person |  |
| GemeldetDurchId | `Guid` | → Vorgang |  |

### Schuelerabwesenheitszeitraum

**bitemporal** · Gegenstand: SchuelerabwesenheitId (keine überlappenden gültigen Versionen)

Zeitraum und Art der Meldung, versioniert (verlängern, früher gesund, zurückziehen = beenden).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| SchuelerabwesenheitId | `Guid` | → Schuelerabwesenheit |  |
| Art | `Schuelerabwesenheitsart` |  |  |
| AbStunde | `int?` |  |  |
| Bemerkung | `string?` |  | (Schutzstufe Sensibel) |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Meldungskenntnisnahme

**Ereignis**

Kenntnisnahme einer Meldung durch Klassenleitung/Lehrkraft, für Eltern sichtbar (FA-818).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuelerabwesenheitId | `Guid` | → Schuelerabwesenheit |  |
| PersonId | `Guid` | → Person |  |
| Zeitpunkt | `DateTimeOffset` |  |  |

### Beurlaubungsantrag

**Ereignis**

Beurlaubungsantrag (UC-802). Zuständige Rolle wird beim Antrag berechnet und gespeichert (Begründung für die Zuständigkeit).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| KindId | `Guid` | → Person |  |
| Von | `DateOnly` |  |  |
| Bis | `DateOnly` |  | Letzter Tag (inklusive). |
| Anlass | `string` |  |  |
| Text | `string?` |  | (Schutzstufe Sensibel) |
| Zustaendigkeitsgrund | `string` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Beurlaubungsentscheidung

**Ereignis**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| AntragId | `Guid` | → Beurlaubungsantrag |  |
| Genehmigt | `bool` |  |  |
| Begruendung | `string` |  |  |
| BescheidId | `Guid?` | → Dokument |  |
| VorgangId | `Guid` | → Vorgang |  |

### Nachricht

**eingefroren**

Elternbrief oder Mitteilung; ab Versand eingefroren (F6).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| AbsenderPersonId | `Guid?` | → Person | Absender; `null` bei Automatik (Nachfrage, Erinnerung). |
| Titel | `string` |  |  |
| Inhalt | `string` |  |  |
| Wichtigkeit | `Wichtigkeit` |  |  |
| Bestaetigungsregel | `Bestaetigungsregel` |  |  |
| Bestaetigungsart | `Bestaetigungsart` |  |  |
| Frist | `DateOnly?` |  |  |
| ErinnerungNachTagen | `int?` |  | Erinnerung nach so vielen Tagen an Pflichtige mit offenem Stand (R9); `null` = keine. |
| EinwilligungstextId | `Guid?` | → Einwilligungstext | Bei Einwilligung: Zweck und Textversion. |
| IstNachfrage | `bool` |  | Automatische Nachfrage bei unerklärtem Fehlen (FK-07 R6) statt Elternbrief. |
| Versandzeitpunkt | `DateTimeOffset?` |  |  |
| VorgangId | `Guid` | → Vorgang |  |
| VersandVorgangId | `Guid?` | → Vorgang |  |
| Gestaltung | `Briefgestaltung` |  | Rahmen des Briefs; der Inhalt ist bereinigtes HTML aus dem Editor (ältere Nachrichten: reiner Text). |

### Nachrichtenziel

**eingefroren**

Zielgruppe einer Nachricht als Ausdruck über Kinder (normalisiert).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| NachrichtId | `Guid` | → Nachricht |  |
| Art | `Zielart` |  |  |
| LerngruppeId | `Guid?` | → Lerngruppe |  |
| Jahrgang | `int?` |  |  |
| KindId | `Guid?` | → Person |  |

### Antwortoption

**eingefroren**

Antwortmöglichkeit bei Bestätigungsart „Auswahl“ (z. B. Nachfrage: krank / unterwegs / weiß nicht).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| NachrichtId | `Guid` | → Nachricht |  |
| Nummer | `int` |  |  |
| Text | `string` |  |  |

### Empfaengerzuordnung

**eingefroren**

Beim Versand eingefrorene Zuordnung Nachricht × Kind × empfangende Person (F6). Bei Familienänderung werden nur offene Pflichten neu berechnet (R8): entfallene bekommen `EntfallenDurchId`, neu Befugte eine neue Zeile.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| NachrichtId | `Guid` | → Nachricht |  |
| KindId | `Guid` | → Person |  |
| PersonId | `Guid?` | → Person |  |
| OrganisationId | `Guid?` | → Organisation |  |
| Befugnisgrundlage | `string` |  | Befugnisgrundlage, z. B. „gemeinsames Sorgerecht“ oder „volljährig“. |
| HaushaltId | `Guid?` | → Haushalt |  |
| Pflichtig | `bool` |  |  |
| VorgangId | `Guid` | → Vorgang |  |
| EntfallenDurchId | `Guid?` | → Vorgang |  |

### Zustellung

**Ereignis**

Eine Zustellung an eine Person, ggf. für mehrere Kinder zusammengefasst (FA-815).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| NachrichtId | `Guid` | → Nachricht |  |
| PersonId | `Guid?` | → Person |  |
| OrganisationId | `Guid?` | → Organisation |  |
| Kanal | `Zustellkanal` |  |  |
| Zeitpunkt | `DateTimeOffset` |  |  |
| PostausgangId | `Guid?` | → Postausgangseintrag |  |

### ZustellungEmpfaenger

**Ereignis**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| ZustellungId | `Guid` | → Zustellung |  |
| EmpfaengerzuordnungId | `Guid` | → Empfaengerzuordnung |  |

### Zustellstatuswechsel

**Ereignis**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| ZustellungId | `Guid` | → Zustellung |  |
| Status | `Zustellstatus` |  |  |
| Zeitpunkt | `DateTimeOffset` |  |  |

### Bestaetigung

**Ereignis**

Bestätigung je Nachricht, Kind und Person (R6: Stand wird berechnet).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| NachrichtId | `Guid` | → Nachricht |  |
| KindId | `Guid` | → Person |  |
| PersonId | `Guid` | → Person |  |
| Antwort | `string` |  | Antwort: „gelesen“, „zusage“, „absage“, Nummer der Antwortoption oder „einwilligung“/„ablehnung“. |
| Kanal | `Rueckkanal` |  |  |
| Befugnisgrundlage | `string` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Einwilligungszweck

**Stammsatz**

Zweck einer Einwilligung (z. B. Fotos in der Klassenliste).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Schluessel | `string` |  |  |
| Name | `string` |  |  |
| Regel | `Bestaetigungsregel` |  |  |
| TelefonErlaubt | `bool` |  | Telefonische Einwilligung zulässig (R10 ⚑ prüfen). |

### Einwilligungstext

**eingefroren**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| ZweckId | `Guid` | → Einwilligungszweck |  |
| Version | `int` |  |  |
| Text | `string` |  |  |
| GueltigAb | `DateOnly` |  |  |

### Einwilligung

**bitemporal** · Gegenstand: KindId, ZweckId, ErteiltDurchId (keine überlappenden gültigen Versionen) · Schutzstufe Sensibel

Einwilligung bzw. Widerruf einer Person für ein Kind zu genau einer Textversion.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| KindId | `Guid` | → Person |  |
| ZweckId | `Guid` | → Einwilligungszweck |  |
| TextId | `Guid` | → Einwilligungstext |  |
| Erteilt | `bool` |  |  |
| ErteiltDurchId | `Guid` | → Person |  |
| Kanal | `Rueckkanal` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Kontaktaenderungsantrag

**Ereignis**

Kontaktänderung aus dem Elternportal als Antrag (UC-809, FA-810).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| PersonId | `Guid` | → Person |  |
| Art | `Kontaktart` |  |  |
| NeuerWert | `string` |  |  |
| Verwendung | `Kontaktverwendung` |  |  |
| VorgangId | `Guid` | → Vorgang |  |
| Uebernommen | `bool?` |  |  |
| EntscheidungVorgangId | `Guid?` | → Vorgang |  |

### Feedzugang

**Stammsatz**

Geheime Adresse der öffentlichen Feeds einer Schule (FA-3001), widerrufbar wie Monitoradressen.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Pruefwert | `string` |  | SHA-256 der Adresse; die Adresse selbst ist nur beim Anlegen sichtbar. |
| Erstellt | `DateTimeOffset` |  |  |
| Widerrufen | `DateTimeOffset?` |  |  |

### Neuigkeit

**Ereignis**

Neuigkeit für Website und Feed (FA-3001); ohne Personendaten, Fotos nur nach Einwilligungsprüfung (FA-3004, noch offen).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Titel | `string` |  |  |
| Text | `string` |  |  |
| Veroeffentlicht | `DateTimeOffset` |  |  |
| ErstelltVonId | `Guid` | → Person |  |
| Zurueckgezogen | `DateTimeOffset?` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Infoveranstaltung

**Ereignis**

Infoabend bzw. Tag der offenen Tür für künftige Familien (FA-3002) mit Plätzen und öffentlicher Anmeldung.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Titel | `string` |  |  |
| Beginn | `DateTimeOffset` |  |  |
| Ort | `string` |  |  |
| Plaetze | `int` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Infoanmeldung

**Ereignis**

Anmeldung einer Familie zum Infoabend; Daten nur für diesen Zweck, Löschung nach der Schulanmeldung ⚑.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| InfoveranstaltungId | `Guid` | → Infoveranstaltung |  |
| Name | `string` |  |  |
| Email | `string` |  |  |
| Personen | `int` |  |  |
| Zeitpunkt | `DateTimeOffset` |  |  |

### Telefonnotiz

**Ereignis**

Telefonnotiz (FA-3108) – vom Sekretariat oder als Zusammenfassung des Sprachagenten (FA-3104, ohne Tonaufnahme); mit Rückrufbitte bis zur Erledigung. Zusammenfassungen des Agenten haben eine kurze Löschfrist (FA-3107, 30 Tage ⚑).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Rufnummer | `string` |  |  |
| PersonId | `Guid?` | → Person | Zugeordnete Person, nur bei eindeutiger Rufnummer. |
| Zusammenfassung | `string` |  |  |
| Rueckruf | `bool` |  |  |
| VomSprachagenten | `bool` |  |  |
| Zeitpunkt | `DateTimeOffset` |  |  |
| ErledigtUm | `DateTimeOffset?` |  |  |
| LoeschenAb | `DateOnly` |  |  |


## Aufgaben

Fachkonzept: FK-09 · Code: `src/SchulPerfekt.Domain/Aufgaben/`

```mermaid
erDiagram
    Schule ||--o{ Aufgabe : SchuleId
    Person |o--o{ Aufgabe : KorbPersonId
    Aufgabe ||--o{ Aufgabenstatuswechsel : AufgabeId
    Person |o--o{ Aufgabenstatuswechsel : BearbeitendePersonId
    Person ||--o{ Abwesenheitsvertretung : PersonId
    Person ||--o{ Abwesenheitsvertretung : VertretungPersonId
```

### Aufgabe

**Ereignis**

Aufgabe im Korb einer Gruppe (FK-09). Entsteht einmal je Anlass (eindeutiger `Schluessel`), schließt sich selbst, wenn die Prüfbedingung entfällt, und eskaliert nach Frist. Der Status ergibt sich aus den Statuswechseln (Ereignisse).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Regel | `string` |  | Aufgabenregel (fest programmiert in Phase 0–1), z. B. „UnerklaertesFehlen“. |
| Schluessel | `string` |  | Schlüssel gegen Doppelanlage, z. B. „Nachfrage:2027-09-14:Person-…“. |
| Bezugsart | `string` |  |  |
| BezugId | `Guid` | polymorph |  |
| KorbRolle | `Rolle` |  | Korb: Rolle plus Bereich (Klassenleitung 7b = Rolle Klassenleitung, Bereich Lerngruppe 7b). |
| KorbBereichId | `Guid?` | polymorph |  |
| KorbPersonId | `Guid?` | → Person | Persönlicher Korb. |
| Titel | `string` |  | Titel ohne mehr Personendaten, als der Korb sehen darf (R4). |
| Faelligkeit | `DateTimeOffset` |  |  |
| EskalationAb | `DateTimeOffset?` |  |  |
| Sprungziel | `string` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Aufgabenstatuswechsel

**Ereignis**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| AufgabeId | `Guid` | → Aufgabe |  |
| Status | `Aufgabenstatus` |  |  |
| BearbeitendePersonId | `Guid?` | → Person |  |
| VorgangId | `Guid` | → Vorgang |  |
| Zeitpunkt | `DateTimeOffset` |  |  |

### Abwesenheitsvertretung

**bitemporal** · Gegenstand: PersonId (keine überlappenden gültigen Versionen)

Abwesenheitsvertretung für Körbe und persönliche Aufgaben (UC-2003, R3).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| PersonId | `Guid` | → Person |  |
| VertretungPersonId | `Guid` | → Person |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Zeitplanerlauf

**Ereignis**

Lauf des Zeitplaners mit Laufprotokoll (FA-2003).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| Art | `string` |  |  |
| Start | `DateTimeOffset` |  |  |
| Ende | `DateTimeOffset?` |  |  |
| Erfolgreich | `bool` |  |  |
| Anzahl | `int` |  |  |
| Fehler | `string?` |  |  |


## Dokumente und Signatur

Fachkonzept: FK-09 · Code: `src/SchulPerfekt.Domain/Dokumente/`

```mermaid
erDiagram
    Schule ||--o{ Dokumentvorlage : SchuleId
    Dokumentvorlage ||--o{ Dokumentvorlagenversion : VorlageId
    Schule ||--o{ Dokument : SchuleId
    Dokumentvorlagenversion |o--o{ Dokument : VorlagenversionId
    Dokument |o--o{ Dokument : NeuausstellungVonId
    Schule ||--o{ Zertifizierungsstelle : SchuleId
    Schule ||--o{ Nutzerzertifikat : SchuleId
    Person ||--o{ Nutzerzertifikat : PersonId
    Nutzerzertifikat ||--o{ Zertifikatsperre : ZertifikatId
    Schule ||--o{ Schulsiegel : SchuleId
    Schule ||--o{ Signatur : SchuleId
    Nutzerzertifikat |o--o{ Signatur : NutzerzertifikatId
    Schulsiegel |o--o{ Signatur : SchulsiegelId
```

### Dokumentvorlage

**Stammsatz**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Art | `Dokumentart` |  |  |

### Dokumentvorlagenversion

**bitemporal** · Gegenstand: VorlageId, Sprache (keine überlappenden gültigen Versionen)

Text der Vorlage mit Platzhaltern ({Kind.Name}, {Schule.Name} …), versioniert.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| VorlageId | `Guid` | → Dokumentvorlage |  |
| Sprache | `string` |  |  |
| Titel | `string` |  |  |
| Text | `string` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Dokument

**eingefroren**

Erzeugtes Dokument: aufgelöster Text, PDF und SHA-256; wird nie verändert (FK-09 R5). Neuausstellung nur bewusst mit Grund.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Art | `Dokumentart` |  |  |
| VorlagenversionId | `Guid?` | → Dokumentvorlagenversion |  |
| Bezugsart | `string` |  |  |
| BezugId | `Guid` | polymorph |  |
| Stichtag | `DateOnly` |  |  |
| Titel | `string` |  |  |
| Inhalt | `string` |  | Aufgelöster Text zum Stichtag. |
| Pdf | `byte[]` |  |  |
| Pruefsumme | `string` |  | SHA-256 des PDF (hex). |
| Pruefcode | `string` |  | Zugang zur Übersetzungs- und Prüfseite ohne Anmeldung (befristet, R6). |
| Archivfrist | `DateOnly` |  |  |
| NeuausstellungVonId | `Guid?` | → Dokument |  |
| Kontext | `Ausfuehrungskontext` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Zertifizierungsstelle

**bitemporal** · Gegenstand: SchuleId (keine überlappenden gültigen Versionen)

Schuleigene Zertifizierungsstelle (architektur.md „Signatur“). Ausstellerschlüssel verschlüsselt, verlässt den Server nicht.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| SchuleId | `Guid` | → Schule |  |
| Zertifikat | `byte[]` |  |  |
| SchluesselVerschluesselt | `byte[]` |  |  |
| Name | `string` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Nutzerzertifikat

**Ereignis**

Zertifikat einer Person je Gerät/Browser (R12). Der private Schlüssel liegt nur im Browser (WebCrypto, nicht exportierbar).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| PersonId | `Guid` | → Person |  |
| Geraetebezeichnung | `string` |  |  |
| OeffentlicherSchluessel | `byte[]` |  | Öffentlicher Schlüssel (SubjectPublicKeyInfo, DER). |
| Zertifikat | `byte[]` |  |  |
| Seriennummer | `string` |  |  |
| GueltigVon | `DateTimeOffset` |  |  |
| GueltigBis | `DateTimeOffset` |  |  |
| Kontext | `Ausfuehrungskontext` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Zertifikatsperre

**Ereignis**

Sperrung eines Zertifikats; frühere Signaturen bleiben gültig (R15).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| ZertifikatId | `Guid` | → Nutzerzertifikat |  |
| Zeitpunkt | `DateTimeOffset` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Schulsiegel

**bitemporal** · Gegenstand: SchuleId (keine überlappenden gültigen Versionen)

Schulsiegel für automatische Ausgänge (FA-2111), Schlüssel nur auf dem Server.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| SchuleId | `Guid` | → Schule |  |
| Zertifikat | `byte[]` |  |  |
| SchluesselVerschluesselt | `byte[]` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Signatur

**Ereignis**

Signatur über den Prüfwert (SHA-256) eines eingefrorenen Dokuments, einer Nachricht oder eines Ausgangs.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Gegenstandsart | `string` |  |  |
| GegenstandId | `Guid` | polymorph |  |
| Art | `Signaturart` |  |  |
| NutzerzertifikatId | `Guid?` | → Nutzerzertifikat |  |
| SchulsiegelId | `Guid?` | → Schulsiegel |  |
| Pruefwert | `string` |  | SHA-256 des signierten Inhalts (hex). |
| Signaturwert | `byte[]` |  | ECDSA-Signatur (IEEE P1363, wie WebCrypto sie liefert). |
| Zeitpunkt | `DateTimeOffset` |  |  |
| Funktion | `string` |  | Funktion der signierenden Person für die Prüfseite (R16), z. B. „Klassenleitung 2b“. |


## Schulanmeldung und Aufnahme

Fachkonzept: FK-12 · Code: `src/SchulPerfekt.Domain/Aufnahme/`

```mermaid
erDiagram
    Schule ||--o{ Aufnahmeverfahren : SchuleId
    Aufnahmeverfahren ||--o{ Verfahrensstatuswechsel : VerfahrenId
    Aufnahmeverfahren ||--o{ Kapazitaetsvorgabe : VerfahrenId
    Aufnahmeverfahren ||--o{ Wiederholerprognose : VerfahrenId
    Aufnahmeverfahren ||--o{ Aufnahmekriterium : VerfahrenId
    Aufnahmeverfahren ||--o{ Anmeldung : VerfahrenId
    Person ||--o{ Anmeldung : KindId
    Anmeldung ||--o{ Anmeldestatuswechsel : AnmeldungId
    Anmeldung ||--o{ Profilwunsch : AnmeldungId
    Anmeldung ||--o{ Nachweis : AnmeldungId
    Dokument |o--o{ Nachweis : DokumentId
    Aufnahmeverfahren ||--o{ Entscheidungslauf : VerfahrenId
    Entscheidungslauf ||--o{ Laufergebnis : LaufId
    Anmeldung ||--o{ Laufergebnis : AnmeldungId
    Aufnahmeverfahren ||--o{ Losprotokoll : VerfahrenId
    Entscheidungslauf ||--o{ LaufFreigabe : LaufId
    Person ||--o{ LaufFreigabe : PersonId
```

### Aufnahmeverfahren

**Stammsatz**

Aufnahmeverfahren einer Schule für einen Aufnahmejahrgang (FK-12); Variante Einschulung in der Grundschule.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Bezeichnung | `string` |  |  |
| Jahrgang | `int` |  |  |
| Stichtag | `DateOnly` |  | Aufnahmestichtag (Beginn des Schuljahres). |
| AnmeldungVon | `DateOnly` |  |  |
| AnmeldungBis | `DateOnly` |  |  |
| Einschulung | `bool` |  | Variante Einschulung (Grundschule, FK-12). |

### Verfahrensstatuswechsel

**Ereignis**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| VerfahrenId | `Guid` | → Aufnahmeverfahren |  |
| Status | `Verfahrensstatus` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Kapazitaetsvorgabe

**bitemporal** · Gegenstand: VerfahrenId, Bezeichnung (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| VerfahrenId | `Guid` | → Aufnahmeverfahren |  |
| Bezeichnung | `string` |  |  |
| Plaetze | `int` |  |  |
| Quelle | `string` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Wiederholerprognose

**bitemporal** · Gegenstand: VerfahrenId (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| VerfahrenId | `Guid` | → Aufnahmeverfahren |  |
| Mindestens | `int` |  |  |
| Wahrscheinlich | `int` |  |  |
| Hoechstens | `int` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Aufnahmekriterium

**bitemporal** · Gegenstand: VerfahrenId, Reihenfolge (keine überlappenden gültigen Versionen)

Baustein der Kriterienkette (Geschwister, Schulweg, Los …) mit Reihenfolge und Quelle (R3).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| VerfahrenId | `Guid` | → Aufnahmeverfahren |  |
| Reihenfolge | `int` |  |  |
| Baustein | `string` |  | Baustein: „Geschwister“, „Schulweg“, „Haertefall“, „Geschlechterverhaeltnis“, „Los“. |
| Parameter | `int?` |  | Parameter, z. B. Entfernungsgrenze in Metern beim Schulweg. |
| Quelle | `string` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Anmeldung

**Stammsatz**

Anmeldung eines Kindes (Person der Installation, F8) zu einem Verfahren.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| VerfahrenId | `Guid` | → Aufnahmeverfahren |  |
| KindId | `Guid` | → Person |  |
| Kanal | `Anmeldekanal` |  |  |
| Wunschrang | `int` |  | 1 = Erstwunsch, 2 = Zweitwunsch. |
| Haertefall | `bool` |  | Härtefall laut Schulleitung (Kriterium „Haertefall“), mit Grund im Vorgang. |
| VorgangId | `Guid` | → Vorgang |  |

### Anmeldestatuswechsel

**Ereignis**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| AnmeldungId | `Guid` | → Anmeldung |  |
| Status | `Anmeldestatus` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Profilwunsch

**bitemporal** · Gegenstand: AnmeldungId, Prioritaet (keine überlappenden gültigen Versionen)

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| AnmeldungId | `Guid` | → Anmeldung |  |
| Profil | `string` |  |  |
| Prioritaet | `int` |  |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Nachweis

**Ereignis**

Nachweis zur Anmeldung (Geburtsurkunde, Masernschutz …), geprüft durch das Sekretariat.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| AnmeldungId | `Guid` | → Anmeldung |  |
| Art | `string` |  |  |
| DokumentId | `Guid?` | → Dokument |  |
| Geprueft | `bool` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Entscheidungslauf

**eingefroren**

Ausführung der Kriterienkette (Trockenlauf oder verbindlich, R7), eingefroren mit Zufallswert und Prognosewahl.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| VerfahrenId | `Guid` | → Aufnahmeverfahren |  |
| Nummer | `int` |  |  |
| Verbindlich | `bool` |  |  |
| Wissenszeit | `DateTimeOffset` |  |  |
| Prognosewahl | `string` |  | „Mindestens“, „Wahrscheinlich“ oder „Hoechstens“ (R2). |
| Plaetze | `int` |  |  |
| Zufallswert | `long?` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Laufergebnis

**eingefroren**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| LaufId | `Guid` | → Entscheidungslauf |  |
| AnmeldungId | `Guid` | → Anmeldung |  |
| Ergebnis | `Laufergebnisart` |  |  |
| Rang | `int` |  |  |
| EntscheidendesKriterium | `string` |  |  |
| Begruendung | `string` |  |  |

### Losprotokoll

**eingefroren**

Protokoll des Losverfahrens (R6): öffentlich bestimmter Zufallswert, Zeugen, Ort.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| VerfahrenId | `Guid` | → Aufnahmeverfahren |  |
| Zufallswert | `long` |  |  |
| Verfahren | `string` |  |  |
| Zeugen | `string` |  |  |
| Ort | `string` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### LaufFreigabe

**Ereignis**

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| LaufId | `Guid` | → Entscheidungslauf |  |
| PersonId | `Guid` | → Person |  |
| VorgangId | `Guid` | → Vorgang |  |


## Geräteverwaltung

Fachkonzept: Modul 15 · Code: `src/SchulPerfekt.Domain/Geraete/`

```mermaid
erDiagram
    Schule ||--o{ Geraet : SchuleId
    Schule ||--o{ Geraetepool : SchuleId
    Geraet ||--o{ Geraetezuordnung : GeraetId
    Person |o--o{ Geraetezuordnung : PersonId
    Lerngruppe |o--o{ Geraetezuordnung : LerngruppeId
    Geraetepool |o--o{ Geraetezuordnung : GeraetepoolId
    Schule ||--o{ Einrichtungscode : SchuleId
    Geraet |o--o{ Einrichtungscode : EingeloestFuerGeraetId
    Geraetelieferung |o--o{ Einrichtungscode : GeraetelieferungId
    Schule ||--o{ Geraetelieferung : SchuleId
    Geraetepool |o--o{ Geraetelieferung : GeraetepoolId
    Lerngruppe |o--o{ Geraetelieferung : LerngruppeId
    Geraetelieferung ||--o{ Geraeteerwartung : GeraetelieferungId
    Geraet |o--o{ Geraeteerwartung : GeraetId
    Schule ||--o{ Massenauftrag : SchuleId
    Massenauftrag ||--o{ Massenauftragsgeraet : MassenauftragId
    Geraet ||--o{ Massenauftragsgeraet : GeraetId
    Geraetebefehl |o--o{ Massenauftragsgeraet : GeraetebefehlId
    Geraet ||--o{ Geraetebefehl : GeraetId
    Geraet ||--o{ Geraetemeldung : GeraetId
    Schule ||--o{ Bildschirmuebertragung : SchuleId
    Person ||--o{ Bildschirmuebertragung : PersonId
    Lerngruppe ||--o{ Bildschirmuebertragung : LerngruppeId
    Stundeninstanz |o--o{ Bildschirmuebertragung : StundeninstanzId
    Bildschirmuebertragung |o--o{ Bildschirmuebertragung : QuellUebertragungId
    Geraet |o--o{ Bildschirmuebertragung : QuellGeraetId
    Bildschirmuebertragung ||--o{ Bildschirmteilnahme : BildschirmuebertragungId
    Geraet ||--o{ Bildschirmteilnahme : GeraetId
    Schule ||--o{ Unterrichtsprofil : SchuleId
    Lernapp |o--o{ Unterrichtsprofil : FokusLernappId
    Unterrichtsprofil ||--o{ Profilapp : UnterrichtsprofilId
    Lernapp ||--o{ Profilapp : LernappId
    Lerngruppe ||--o{ Grundprofil : LerngruppeId
    Unterrichtsprofil ||--o{ Grundprofil : UnterrichtsprofilId
    Schule ||--o{ Profilaktivierung : SchuleId
    Unterrichtsprofil ||--o{ Profilaktivierung : UnterrichtsprofilId
    Lerngruppe ||--o{ Profilaktivierung : LerngruppeId
    Person ||--o{ Profilaktivierung : PersonId
    Stundeninstanz |o--o{ Profilaktivierung : StundeninstanzId
```

### Geraet

**Stammsatz**

Verwaltetes Android-Gerät (architektur.md „Geräteverwaltung Android“, FA-1501, FA-1521).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Bezeichnung | `string` |  |  |
| Eigentumsmodell | `Eigentumsmodell` |  |  |
| Zertifikat | `byte[]?` |  | Gerätezertifikat (DER), ausgestellt von der Schul-CA bei der Einrichtung. |
| Seriennummer | `string?` |  |  |
| TokenPruefwert | `string?` |  | Prüfwert des Geräte-Tokens für die Verbindung (zusätzlich zum Zertifikat, für den Emulator-Test ohne mTLS). |
| LetzterKontakt | `DateTimeOffset?` |  | Letzter Abruf der Richtlinie durch das Gerät (Betriebswert, nicht versioniert; Grundlage für „Geräte ohne Kontakt“, FA-1517). |
| Inventarnummer | `string?` |  | Inventarnummer der Schule bzw. des Trägers (Etikett mit QR-Code, FA-1531). |
| Modell | `string?` |  |  |
| Plattform | `Plattform` |  |  |
| AusgesondertAm | `DateOnly?` |  | Ausgesondert (defekt, verkauft, entsorgt): erscheint nicht mehr in Auswahlen; Befehle sind nicht mehr möglich (FA-1531). |

### Geraetepool

**Stammsatz**

Gerätekoffer bzw. Pool (z. B. „Koffer 3 – Jahrgang 3“), optional einer Lerngruppe zugeordnet (FA-1531).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Name | `string` |  |  |

### Geraetezuordnung

**bitemporal** · Gegenstand: GeraetId (keine überlappenden gültigen Versionen)

Zuordnung des Geräts zu einer Person bzw. Klasse, versioniert (Ausgabe, Rückgabe).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| GeraetId | `Guid` | → Geraet |  |
| PersonId | `Guid?` | → Person |  |
| LerngruppeId | `Guid?` | → Lerngruppe |  |
| GeraetepoolId | `Guid?` | → Geraetepool | Gerät gehört zu einem Koffer bzw. Pool (statt oder zusätzlich zu Person bzw. Lerngruppe). |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Einrichtungscode

**Ereignis**

Einmaliger Einrichtungscode für die QR-Code-Einrichtung (nur Prüfwert gespeichert).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Pruefwert | `string` |  |  |
| Bezeichnung | `string` |  |  |
| Eigentumsmodell | `Eigentumsmodell` |  |  |
| Ablauf | `DateTimeOffset` |  |  |
| EingeloestFuerGeraetId | `Guid?` | → Geraet |  |
| VorgangId | `Guid` | → Vorgang |  |
| GeraetelieferungId | `Guid?` | → Geraetelieferung | Massenaufnahme (FA-1532): Code einer Lieferung gilt für alle erwarteten Geräte (Seriennummer muss passen), nicht nur für eines. |

### Geraetelieferung

**Stammsatz**

Lieferung neuer Geräte (Lieferschein bzw. CSV der Seriennummern, FA-1532) mit Ziel (Koffer oder Lerngruppe) und Eigentumsmodell.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Lieferschein | `string` |  |  |
| Modell | `string` |  |  |
| Plattform | `Plattform` |  |  |
| Eigentumsmodell | `Eigentumsmodell` |  |  |
| GeraetepoolId | `Guid?` | → Geraetepool |  |
| LerngruppeId | `Guid?` | → Lerngruppe |  |
| Eingang | `DateOnly` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Geraeteerwartung

**Stammsatz**

Erwartetes Gerät einer Lieferung; nach der Einrichtung verweist es auf das Gerät.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| GeraetelieferungId | `Guid` | → Geraetelieferung |  |
| Seriennummer | `string` |  |  |
| Inventarnummer | `string` |  |  |
| GeraetId | `Guid?` | → Geraet |  |

### Massenauftrag

**Stammsatz**

Massenaktion für viele Geräte (FA-1530): Auswahl, Aktion, Bestätigung durch Eingabe der Zahl, ab der Schwelle Vier-Augen-Freigabe; ausgeführt als Hintergrundauftrag in Wellen mit Stand je Gerät.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Aktion | `Massenaktion` |  |  |
| Parameter | `string?` |  | Ziel bei Zuordnungen (Koffer bzw. Lerngruppe) oder Sperrtext. |
| Titel | `string` |  |  |
| Status | `Massenauftragsstatus` |  |  |
| Wellengroesse | `int` |  |  |
| ErstelltDurchId | `Guid` | → Vorgang |  |
| FreigegebenDurchId | `Guid?` | → Vorgang |  |
| Abgeschlossen | `DateTimeOffset?` |  |  |

### Massenauftragsgeraet

**Stammsatz**

Ein Gerät im Massenauftrag mit Stand, Versuchen und Hinweis (z. B. „nicht eingerichtet“); der Befehl ist verknüpft.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| MassenauftragId | `Guid` | → Massenauftrag |  |
| GeraetId | `Guid` | → Geraet |  |
| Welle | `int` |  |  |
| Status | `Massenschrittstatus` |  |  |
| Versuche | `int` |  |  |
| Hinweis | `string?` |  |  |
| GeraetebefehlId | `Guid?` | → Geraetebefehl |  |

### Geraetebefehl

**Ereignis**

Befehl an ein Gerät (Fernsperre, Prüfungsmodus, Zurücksetzen bei Rückgabe) mit Ausführungsmeldung.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| GeraetId | `Guid` | → Geraet |  |
| Art | `Geraetebefehlsart` |  |  |
| Parameter | `string?` |  |  |
| VorgangId | `Guid` | → Vorgang |  |
| Erteilt | `DateTimeOffset` |  |  |
| Ausgefuehrt | `DateTimeOffset?` |  |  |

### Geraetemeldung

**Ereignis**

Ist-Stand, den das Gerät zurückmeldet (Abweichungen erscheinen im Geräte-Dashboard).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| GeraetId | `Guid` | → Geraet |  |
| Zeitpunkt | `DateTimeOffset` |  |  |
| RichtlinienPruefwert | `string` |  |  |
| DeviceOwner | `bool` |  |  |
| Gesperrt | `bool` |  |  |
| Kiosk | `bool` |  |  |
| AndroidVersion | `string?` |  |  |
| AppVersion | `string?` |  |  |

### Bildschirmuebertragung

**Ereignis**

Bildschirmübertragung während einer Unterrichtsstunde (FA-1526, FA-1528). Bildinhalte werden nie gespeichert, nur im Arbeitsspeicher weitergereicht; gespeichert wird nur wer, wann, welche Lerngruppe und welche Geräte.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Richtung | `Bildschirmrichtung` |  |  |
| PersonId | `Guid` | → Person | Lehrkraft, die die Übertragung gestartet hat. |
| LerngruppeId | `Guid` | → Lerngruppe |  |
| StundeninstanzId | `Guid?` | → Stundeninstanz | Stunde laut Plan; leer, wenn die Lehrkraft ohne Plan mit Begründung gestartet hat (NFA-21). |
| GrundOhnePlan | `string?` |  | Begründung, wenn der Plan keine eigene Stunde mit der Lerngruppe zeigt (z. B. kurzfristige Vertretung); die Schulleitung erhält einen Hinweis. |
| QuellUebertragungId | `Guid?` | → Bildschirmuebertragung | Bei „an die Klasse“: weitergegebener Schülerbildschirm aus einer laufenden Übertragung „an die Lehrkraft“ (sonst Bildschirm der Lehrkraft). |
| QuellGeraetId | `Guid?` | → Geraet |  |
| Beginn | `DateTimeOffset` |  |  |
| Ende | `DateTimeOffset` |  | Ende der Stunde: danach endet die Übertragung automatisch (FA-1528). |
| BeendetUm | `DateTimeOffset?` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Bildschirmteilnahme

**Ereignis**

Beteiligtes Gerät einer Bildschirmübertragung (Quelle bei „an die Lehrkraft“, Ziel bei „an die Klasse“).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| BildschirmuebertragungId | `Guid` | → Bildschirmuebertragung |  |
| GeraetId | `Guid` | → Geraet |  |

### Unterrichtsprofil

**Stammsatz**

Unterrichtsprofil (FA-1509, FA-1510): welche Lern-Apps auf Schul- und Leihgeräten nutzbar sind, optional eine App im Vollbild (Fokus) oder gesperrte Bildschirme („Bitte nach vorne schauen“). Die Apps stehen in `Profilapp`, wer betroffen ist, folgt zur Laufzeit aus Lerngruppe und Geräteausgabe.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| Bezeichnung | `string` |  |  |
| FokusLernappId | `Guid?` | → Lernapp | Lern-App, die im Vollbild läuft (Fokus); muss zu den Apps des Profils gehören. |
| BildschirmeSperren | `bool` |  |  |
| VorgangId | `Guid` | → Vorgang |  |

### Profilapp

**Stammsatz**

Lern-App, die ein Unterrichtsprofil freigibt (alle anderen startbaren Apps werden ausgesetzt).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| UnterrichtsprofilId | `Guid` | → Unterrichtsprofil |  |
| LernappId | `Guid` | → Lernapp |  |

### Grundprofil

**bitemporal** · Gegenstand: LerngruppeId (keine überlappenden gültigen Versionen)

Grundprofil einer Lerngruppe (FA-1509), versioniert: gilt auf den Schul- und Leihgeräten ihrer Mitglieder, solange keine Stunde ein anderes Profil aktiviert hat; Klassenwechsel wirken sofort, weil die Mitgliedschaft zur Laufzeit gelesen wird.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| LerngruppeId | `Guid` | → Lerngruppe |  |
| UnterrichtsprofilId | `Guid` | → Unterrichtsprofil |  |
| *GueltigVon, GueltigBis, ErfasstDurchId, ErsetztDurchId, Erfassungsart* | | → Vorgang | Zeitachsen der bitemporalen Version |

### Profilaktivierung

**Ereignis**

Aktivierung eines Profils für eine Stunde (UC-1508): endet automatisch mit der Stunde oder vorher von Hand.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid` | → Schule |  |
| UnterrichtsprofilId | `Guid` | → Unterrichtsprofil |  |
| LerngruppeId | `Guid` | → Lerngruppe |  |
| PersonId | `Guid` | → Person | Lehrkraft, die das Profil aktiviert hat. |
| StundeninstanzId | `Guid?` | → Stundeninstanz |  |
| GrundOhnePlan | `string?` |  | Begründung, wenn der Plan keine eigene Stunde zeigt (NFA-21). |
| Beginn | `DateTimeOffset` |  |  |
| Ende | `DateTimeOffset` |  |  |
| BeendetUm | `DateTimeOffset?` |  |  |
| VorgangId | `Guid` | → Vorgang |  |


## Betrieb (Postausgang, Ereignisse, Protokoll)

Fachkonzept: FK-00 · Code: `src/SchulPerfekt.Domain/Betrieb/`

```mermaid
erDiagram
    Schule |o--o{ Postausgangseintrag : SchuleId
    Person |o--o{ Postausgangseintrag : EmpfaengerPersonId
    Dokument |o--o{ Postausgangseintrag : DokumentId
    Signatur |o--o{ Postausgangseintrag : SignaturId
    Wechsellauf |o--o{ Postausgangseintrag : TrockenlaufId
    Schule |o--o{ AusgehendesEreignis : SchuleId
    AusgehendesEreignis ||--o{ Ereignisverarbeitung : EreignisId
    Schule |o--o{ Protokolleintrag : SchuleId
    Konto |o--o{ Protokolleintrag : KontoId
```

### Postausgangseintrag

**Ereignis**

Postausgang: die einzige Stelle, über die etwas das System verlässt (FK-00 R10). Nimmt nur signierte Ausgänge an.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid?` | → Schule |  |
| VorgangId | `Guid` | → Vorgang |  |
| Kontext | `Ausfuehrungskontext` |  |  |
| Kanal | `Ausgangskanal` |  |  |
| EmpfaengerPersonId | `Guid?` | → Person | Empfänger: Person (bevorzugt) oder Adresse (Mail, Nummer, Schnittstelle). |
| Adresse | `string` |  |  |
| Betreff | `string` |  |  |
| Inhalt | `string` |  |  |
| DokumentId | `Guid?` | → Dokument |  |
| SignaturId | `Guid?` | → Signatur | Signatur bzw. Schulsiegel, wenn ein Dokument das System verlässt; Benachrichtigungen zu internen Nachrichten sind unsigniert. |
| Status | `Ausgangsstatus` |  |  |
| Zeitpunkt | `DateTimeOffset` |  |  |
| TrockenlaufId | `Guid?` | → Wechsellauf | Im Trockenlauf: Nummer des Laufs. |

### AusgehendesEreignis

**Ereignis**

Ereignis-Ausgang (FK-00 R8): in derselben Transaktion wie der Vorgang geschrieben, im Hintergrund verteilt.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| SchuleId | `Guid?` | → Schule |  |
| VorgangId | `Guid` | → Vorgang |  |
| Art | `string` |  | Fachliche Ereignisart, z. B. „Schuelerabwesenheit.Gemeldet“. |
| Gegenstandsart | `string` |  |  |
| GegenstandId | `Guid` | polymorph |  |
| Datum | `DateOnly?` |  |  |
| Zeitpunkt | `DateTimeOffset` |  |  |
| Kontext | `Ausfuehrungskontext` |  |  |

### Ereignisverarbeitung

**Ereignis**

Verarbeitung eines Ereignisses durch einen Empfänger (Idempotenz über Ereignis-Id × Empfänger).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| EreignisId | `Guid` | → AusgehendesEreignis |  |
| Empfaenger | `string` |  |  |
| Zeitpunkt | `DateTimeOffset` |  |  |
| Erfolgreich | `bool` |  |  |
| Fehler | `string?` |  |  |

### Protokolleintrag

**Ereignis**

Protokoll, nur anhängend und verkettet (FK-00 R5, NFA-14). Personen nur pseudonym (Ids, keine Namen).

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Nummer | `long` |  |  |
| Zeitpunkt | `DateTimeOffset` |  |  |
| Art | `Protokollart` |  |  |
| SchuleId | `Guid?` | → Schule |  |
| VorgangId | `Guid?` | → Vorgang |  |
| KontoId | `Guid?` | → Konto |  |
| Gegenstandsart | `string` |  |  |
| GegenstandId | `Guid?` | polymorph |  |
| Text | `string` |  | Beschreibung ohne Klarnamen. |
| VorherigePruefsumme | `string` |  |  |
| Pruefsumme | `string` |  |  |

### Sicherungslauf

**Ereignis**

Lauf der nächtlichen Sicherung bzw. der Rücksicherungsprobe (NFA-12). Schreiben die Betriebsskripte auf dem Server (`deploy/server/werkzeuge`) direkt in die Datenbank; die Anwendung zeigt den Stand und meldet Lücken.

| Spalte | Typ | Verweis | Bedeutung |
| --- | --- | --- | --- |
| Id | `Guid` | Primärschlüssel (UUIDv7) |  |
| Art | `Sicherungsart` |  |  |
| Beginn | `DateTimeOffset` |  |  |
| Ende | `DateTimeOffset` |  |  |
| Erfolgreich | `bool` |  |  |
| Groesse | `long` |  | Größe der Sicherungsdatei in Byte (bei der Probe: die geprüfte Datei). |
| Hinweis | `string` |  | Dateiname ohne Pfad und Prüfergebnis, z. B. Zahl der Tabellen und Zeilen; keine Personendaten. |

<!-- generiert:ende -->

## Pflege

- Neue Tabelle: Klasse in `src/SchulPerfekt.Domain/<Bereich>/` mit `[Zeitlichkeit]` (und ggf. `[Schutzstufe]`) und `/// <summary>` anlegen, Id-Spalten nach der Namensregel benennen (sonst Synonym oder Ausnahme in `Fremdschluessel` eintragen), dann `python werkzeuge/datenmodell.py` ausführen und beides im selben Commit einchecken.
- Fachliche Begründungen gehören in die Fachkonzepte; hier stehen nur die Tabellen und die kurze Beschreibung aus dem Code.
