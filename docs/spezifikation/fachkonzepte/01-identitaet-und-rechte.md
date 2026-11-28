# FK-01 Identität, Konten und Rechte

Stand: 22.11.2026 · Entwurf 1

## Kurzfassung

Person, Konto und Anmeldung sind drei verschiedene Dinge: Eine Person kann ohne Konto existieren (Kleinkind-Geschwister, Notfallkontakt),
ein Konto gehört genau einer Person und kann mehrere Anmeldeverfahren haben. Rechte entstehen fast nie durch Handvergabe, sondern
werden aus den Stammdaten **abgeleitet**: Wer laut Stundenplan in der 7b unterrichtet, ist für die 7b „unterrichtend“; wer laut
Familienmodell sorgeberechtigt ist, sieht das Kind. Ein Recht ist immer ein Tripel aus Rolle, Bereich und Datenkategorie und wird im
Dienst geprüft, mit erklärtem Ergebnis.

## Bezug

- UC-101 bis UC-107; FA-101 bis FA-111 (Phase 0–1; FA-109 bis FA-111 nur vorbereitet); vorbereitet für Phase 2: Gremienrollen mit Amtszeit (FA-3301, FA-3302, FA-3305); für Phase 3: Verantwortliche je Sammlung (UC-1006, FA-1006, FA-1011)
- W8 (Neuaufnahme bis Abgang), W16 (Schuljahreswechsel)
- Benachbart: [FK-02](02-personen-und-familie.md) (Familienmodell als Quelle der Elternrechte), [FK-04](04-schuljahr-und-stundenplan.md) (Lerngruppen als Bereiche), [FK-00](00-grundlagen.md) (Datenkategorien)

## Begriffe

| Begriff | Bedeutung |
| --- | --- |
| Konto | Zugang einer Person zur Installation; genau eins je Person; Art: Beschäftigte, Schüler/in, Eltern, Gast, Dienst (Monitor, Schnittstelle) |
| Anmeldeverfahren | Weg, sich als Konto auszuweisen: lokales Passwort mit zweitem Faktor, externer Identitätsanbieter (OIDC/SAML), Einmalcode |
| Rolle | Bündel von Rechten, z. B. Lehrkraft, Klassenleitung, Sekretariat, Sorgeberechtigte/r |
| Vergebene Rolle | von Hand mit Gültigkeit vergeben (Schulleitung, Krisenteam, Vertretungsplanung) |
| Amt (Gremienrolle) | vergebene Rolle, die durch eine Wahl entsteht: Klassensprecher/in, Klassenpflegschaftsvorsitz, Schulkonferenzmitglied …; Gültigkeit = Amtszeit, Quelle = Wahlprotokoll (ab Phase 2, Modul 33) |
| Abgeleitete Rolle | ergibt sich zur Laufzeit aus Stammdaten oder Plänen (unterrichtend in Lerngruppe, Klassenleitung, sorgeberechtigt, Vertretung in Stunde) |
| Bereich | worauf eine Rolle wirkt: Schule, Standort, Jahrgang, Klasse, Lerngruppe, Fachschaft, Sammlung (ab Phase 3), einzelne Person (Kind) |
| Datenkategorie | fachliche Gruppe von Angaben (Stammdaten, Kontakt, Anwesenheit, Familie, Gesundheit …) mit Schutzstufe (FK-00) |
| Berechtigung | Rolle × Datenkategorie × Tätigkeit (lesen, erfassen, ändern, freigeben, exportieren) |
| Gruppe | Menge von Konten für Kommunikation und angebundene Dienste (Klasse 7b, Eltern 7b, Fachschaft Mathe); meist abgeleitet |

## Fachliches Datenmodell

| Gegenstand | Wichtige Angaben | Zeitlichkeit |
| --- | --- | --- |
| Konto | Person, Kontoart, Status (vorbereitet, aktiv, gesperrt, gelöscht), Benutzername, Sprache, Benachrichtigungswege | bitemporal (Status), Rest Ereignis |
| Anmeldeverfahren | Konto, Art, externe Kennung, zweiter Faktor eingerichtet | Ereignis |
| Zugangscode | Konto oder Familienbeziehung (bei Eltern), Code (nur Prüfwert gespeichert), Ablauf, eingelöst am | Ereignis |
| Rollenvergabe | Person, Rolle, Schule, Bereich, Gültigkeit, Grund | bitemporal |
| Rollendefinition | Name, Berechtigungen, ableitbar ja/nein, Landesprofil oder schulspezifisch | bitemporal |
| Manuelle Gruppe | Name, Zweck, Mitglieder mit Gültigkeit, Verantwortliche | bitemporal |

Abgeleitete Rollen und abgeleitete Gruppen werden **nicht gespeichert** (FK-00 R3). Sie werden aus diesen Quellen berechnet:

| Abgeleitete Rolle | Quelle | Bereich |
| --- | --- | --- |
| Schüler/in | Klassen- bzw. Lerngruppenzugehörigkeit (FK-02, FK-04) | eigene Person, eigene Lerngruppen |
| Lehrkraft | Beschäftigung mit Art „Lehrkraft“ (FK-02) | Schule |
| unterrichtend | Unterricht in der Unterrichtsverteilung bzw. im gültigen Stundenplan (FK-04) | Lerngruppe |
| Klassenleitung, Stellvertretung | Klassenleitungszuordnung (FK-04) | Klasse |
| Vertretung in Stunde | freigegebene Vertretung (FK-06) | Lerngruppe, nur Datum der Stunde |
| Sorgeberechtigte/r | Sorgebeziehung mit Auskunftsrecht, Kind minderjährig (FK-02) | Kind |
| Fachschaftsmitglied | Lehrbefähigung bzw. Unterricht im Fach | Fachschaft |
| Mitglied der Klassenpflegschaft | Sorgeberechtigte der Kinder der Klasse (FK-02, Ableitung „Stimmrecht in Mitwirkungsgremien“) | Klasse (Gremium) |
| wahlberechtigt / wählbar | Klassenzugehörigkeit, Rollen, Familienmodell zum Wahltag (FA-3302) | Wahl |

## Rechteprüfung

Ablauf der Prüfung „Darf Konto K Tätigkeit T an Angabe der Kategorie C zu Gegenstand G am Zeitpunkt Z?“:

1. **Konto aktiv?** sonst `KONTO_GESPERRT`.
2. **Zugehörigkeit:** Hat die Person zu Z eine Zugehörigkeit zur Schule von G? Sonst unsichtbar (nicht „verboten“, um keine Existenz zu verraten).
3. **Rollen zu Z ermitteln:** vergebene Rollen mit Gültigkeit plus abgeleitete Rollen.
4. **Bereich:** Liegt G im Bereich einer der Rollen? (Schüler/in der 7b liegt in Klasse 7b, Jahrgang 7, Schule.)
5. **Berechtigung:** Erlaubt eine der Rollen T für C?
6. **Sperren:** Familienmodell-Sperren (Auskunftssperre gegen diesen Elternteil) gehen vor jeder Berechtigung.
7. **Kontext (nur Schutzstufe „besonders“, ab Phase 2):** Trägt die Person gerade Verantwortung (Unterricht, Vertretung, Aufsicht, Ausflug, FA-1217)?
8. **Ergebnis** mit Grundcode, Text und – bei „nein“ – wer es darf (FK-00 R12). Lesezugriffe ab Schutzstufe „sensibel“ werden protokolliert.

Regeln:

- **R1** Rechte werden immer im Dienst geprüft (FA-105); Listen filtern serverseitig, nicht durch Ausblenden.
- **R2** Rechte sind additiv; eine Ausnahme sind Sperren (Schritt 6), die immer gewinnen.
- **R3** Abgeleitete Rollen wirken nur, solange ihre Quelle gilt: Endet die Klassenleitung am 31.07., endet am 01.08. die Sicht auf die Fehlzeiten der Klasse, ohne dass jemand eine Rolle entzieht.
- **R4** „Vertretung in Stunde“ gibt der Vertretungslehrkraft für den Tag der Stunde dieselben Rechte an der Lerngruppe wie der Fachlehrkraft für Klassenbuch und Anwesenheit, nicht für Noten.
- **R5** Ein Elternteil sieht ein Kind nur über das Familienmodell, nie über eine Kontoeinstellung. Das Konto ist nur der Zugang.
- **R6** Eine Rolle, die Freigaben erteilt (Vertretungsplan, Schuljahreswechsel), braucht ein Anmeldeverfahren mit zweitem Faktor.
- **R6a (Umsetzung seit 28.11.2026)** Anmeldeverfahren liegen in ASP.NET Core Identity (Tabellen `Anmeldekonten`, `AnmeldeTokens`,
  `AnmeldeVerknuepfungen`, `AnmeldePasskeys`; Id = Konto-Id): Passwort (mind. 12 Zeichen) + TOTP, Passkeys (Passkey mit Nutzerprüfung gilt als zweiter
  Faktor), externe Anbieter per SAML/OIDC. Zweiter Faktor Pflicht für Schulleitung, Vertretungsplanung, Stundenplanung, Systemverwaltung; die
  Sitzung weiß, ob mit zweitem Faktor angemeldet wurde (Freigaben). Der Zugangscode (UC-102) aktiviert das Konto und setzt das erste Passwort.
- **R7** Ämter aus Wahlen (Phase 2) sind vergebene Rollen mit Amtszeit und Verweis auf das Wahlprotokoll; sie entstehen automatisch mit der Feststellung des Wahlergebnisses und enden mit der Amtszeit oder mit dem Ende der Voraussetzung (Kind verlässt die Klasse), ohne Handarbeit (FA-3305). Wahlberechtigung und Wählbarkeit werden nie gepflegt, sondern zum Wahltag abgeleitet (FA-3302).

## Abläufe

### Konten automatisch anlegen (UC-101, FA-103)

Auslöser: Ereignis „Zugehörigkeit begonnen“ (Aufnahme, Einstellung), auch aus Import und Schuljahreswechsel.

1. Gibt es für die Person schon ein Konto (z. B. Elternteil, der jetzt auch Beschäftigte/r ist, oder Schüler/in nach Schulwechsel in der Installation)? Dann nur Zugehörigkeit wirksam, kein neues Konto.
2. Sonst Konto „vorbereitet“ anlegen, Benutzername nach Schulregel (Vorname.Nachname, Kollisionen mit Zahl), Sprache aus Stammdaten.
3. Zugangscode erzeugen; Aufgabe „Zugangsbrief drucken“ in den Korb der Klassenleitung (Schüler/innen) bzw. des Sekretariats.
4. Bei angebundenem Identitätsanbieter: Abgleich über externe Kennung statt eigenem Passwort.
5. Gruppen ergeben sich automatisch (abgeleitet); angebundene Dienste erhalten die Änderung über den Postausgang (SCIM o. ä., Phase 1+).

Folgeschritt: „Zugangsbriefe drucken“ (Sammeldruck je Klasse, mit QR-Code, FA-107).

### Eltern registrieren sich (UC-102)

1. Das Sekretariat erzeugt je **Sorgebeziehung** (nicht je Kind) einen Einladungscode, als Brief, Mail oder bei der Aufnahme direkt.
2. Der Elternteil löst den Code ein: neues Konto oder Anmeldung mit bestehendem Konto (zweites Kind, andere Schule der Installation).
3. Das System verknüpft das Konto mit der Person des Elternteils; die Kinder erscheinen über das Familienmodell (R5).
4. Folgeschritt: Sprache und Benachrichtigungswege wählen, eigene Kontaktdaten prüfen (UC-809).

Grenzfall: Ein Code für eine Sorgebeziehung, die inzwischen gesperrt oder beendet ist, wird abgelehnt mit „Bitte wenden Sie sich an das Sekretariat“ (ohne Grund).

### Rolle befristet vergeben (UC-104)

1. Schulleitung wählt Person, Rolle, Bereich, Zeitraum, Grund.
2. Prüfung: Darf die vergebende Person diese Rolle vergeben (Rolle „Schulleitung“ darf alle schulischen Rollen, Systemverwaltung nur technische)?
3. Folgeschritt: Person informieren. Das Ende wird nicht gesondert ausgeführt; die Rolle wirkt einfach nicht mehr (R3).

### Passwort für jüngere Kinder zurücksetzen (UC-105)

Klassenleitung und unterrichtende Lehrkräfte der Klasse dürfen für Kinder **ohne eigene E-Mail und unter der Altersgrenze der Schulregel**
(Standard 14 Jahre ⚑ prüfen) einen neuen Zugangscode erzeugen. Vorgang mit Protokoll; Folgeschritt: Zugangsbrief drucken.

### Abgang: sperren und löschen (UC-106)

1. Ereignis „Zugehörigkeit beendet“ mit Abgangsdatum.
2. Konto bleibt bis zum Abgangsdatum plus Übergangsfrist (Schulregel, Standard 14 Tage) aktiv, damit Abschlussdokumente abrufbar sind; dann „gesperrt“.
3. Hat die Person weitere Zugehörigkeiten (Geschwisterkind als Elternteil? andere Schule), bleibt das Konto aktiv; nur die Rechte an dieser Schule entfallen.
4. Löschung bzw. Anonymisierung nach den Aufbewahrungsregeln je Datenkategorie (Landesprofil ⚑ prüfen) als Nachtlauf mit Trockenlauf-Bericht (FK-09).

### Volljährigkeit (UC-107, FA-108)

1. Der Nachtlauf erkennt Schüler/innen, die heute 18 werden (Berechnung zur Laufzeit, kein gespeichertes Merkmal).
2. Ab diesem Tag gilt die abgeleitete Rolle „sorgeberechtigt“ nicht mehr (FK-02 R6); die Familienbeziehungen bleiben für Notfallkontakt und Geschwister erhalten.
3. Die Schüler/innen erhalten die Elternfunktionen (Krankmeldung, Einwilligungen, Bestätigungen), offene Bestätigungen gehen an sie über (FK-08).
4. Eine von der volljährigen Person erteilte Einwilligung zur Einsicht der Eltern (⚑ prüfen) wirkt als vergebene Rolle mit Bereich „diese Person“ und ist jederzeit widerrufbar.
5. Folgeschritt (Automatik): Schüler/in und Eltern informieren.

## Standardrollen (Phase 0–1)

| Rolle | Art | Wichtigste Berechtigungen |
| --- | --- | --- |
| Schulleitung | vergeben | alles lesen außer Kategorie „besonders“ ohne Kontext; Freigaben; Rollen vergeben |
| Sekretariat | vergeben | Stammdaten, Familie, Krankmeldungen, Beurlaubungen erfassen; Zugangsbriefe; Dokumente |
| Vertretungsplanung | vergeben | Abwesenheiten Beschäftigter (mit Art) lesen, Vertretungsplan entwerfen und freigeben (Schulregel, Standard ja, E2) |
| Stundenplanung | vergeben | Unterrichtsverteilung, Planstände, Import |
| Sammlungsleitung, Stellvertretung, Gefahrstoffbeauftragte/r, Strahlenschutzbeauftragte/r ⚑ prüfen (ab Phase 3) | vergeben, Bereich Sammlung, mit Gültigkeit; Wechsel nur mit Übergabe (FA-1012) | Sammlung verwalten, Objekte sperren und freigeben, Fristen und Prüfprotokolle; Fachlehrkräfte der Fachschaft sehen und reservieren (abgeleitet aus Fachschaftsmitglied), andere nur nach Freigabe (FA-1006) |
| Koordination (Erprobungs-, Mittel-, Oberstufe) | vergeben | Jahrgänge des Bereichs: Klassenbildung inkl. vertraulicher Trennungswünsche, Aufnahmeverfahren (lesen) |
| Systemverwaltung | vergeben | Konten, Schnittstellen, Protokolle der Läufe; keine Fachdaten der Kategorien „sensibel“ und „besonders“ |
| Datenschutzbeauftragte/r | vergeben | Protokolle und Zugriffsauswertung lesen |
| Lehrkraft | abgeleitet | Stundenplan, Vertretungsplan, eigene Abwesenheit melden, eigene Restriktionen |
| unterrichtend | abgeleitet | Klassenbuch und Anwesenheit der Lerngruppe; Kontaktdaten der Sorgeberechtigten |
| Klassenleitung | abgeleitet | zusätzlich Fehlzeiten mit Gründen, Entschuldigungen, Beurlaubung bis zur Schulregel-Grenze, Elternbriefe an die Klasse |
| Schüler/in | abgeleitet | eigener Plan, Hausaufgaben, Nachrichten; ab 18 Elternfunktionen für sich |
| Ämter (Klassensprecher/in, Pflegschaftsvorsitz …) | vergeben durch Wahl (Phase 2) | Gremiengruppe, Gremienunterlagen, an die eigene Gruppe schreiben ohne Adressen (FA-3306) |
| Sorgeberechtigte/r | abgeleitet | Kind krankmelden, Beurlaubung beantragen, Nachrichten bestätigen, Einwilligungen, Kontaktdaten pflegen; Notfallinformationen des eigenen Kindes bestätigen, Ausnahmen im Ganztag melden |
| pädagogische Fachkraft | abgeleitet aus der Beschäftigung (pädagogische Fachkraft, Ganztag, Schulsozialarbeit) | Ganztag führen (Anwesenheit, Abholung), Notfallinformationen lesen, im Notfall melden, Erste Hilfe eintragen |
| Beschäftigte/r | abgeleitet aus der Beschäftigung (Verwaltung, Hausmeister) | Pläne lesen, im Notfall auslösen und melden, Erste Hilfe eintragen; **keine** Gesundheitsdaten (seit 23.11.2026; vorher erhielten auch Verwaltung und Hausmeister die Rolle „pädagogische Fachkraft“) |
| Krisenteam | vergeben | Lagebild führen und beenden, Notfallinformationen lesen |
| Haustechnik | abgeleitet aus der Beschäftigung „Hausmeister“ | Mängel bearbeiten, Prüffristen, Schlüssel; Räume und Buchungen pflegen |
| Schulträger | vergeben je Schule (Person mit Zugehörigkeit „extern“) | Statistik lesen (nur Zahlen), Gebäude pflegen (Mängel, Prüfungen); keine Einzeldaten von Kindern |
| Schulaufsicht | vergeben je Schule (Person mit Zugehörigkeit „extern“) | Statistik lesen (nur Zahlen), Meldungen der Schule bestätigen |
| Gremienamt | abgeleitet aus einer gültigen Wahl (Vorsitz der Klassenpflegschaft, Klassensprecher/in), nur für die Amtszeit | an die eigene Gruppe schreiben, ohne Adressen zu sehen (FA-3306) |

Leistung (Noten, Kompetenzraster, Zeugnisse) pflegen unterrichtende Lehrkräfte für ihre Lerngruppen und die Klassenleitung; die Schulleitung gibt
Zeugnisse frei, das Sekretariat liest, Eltern sehen nur ausgegebene Zeugnisse ihres Kindes. Förderpläne pflegt die Klassenleitung, unterrichtende und
pädagogische Fachkräfte ergänzen, Eltern lesen und bestätigen die Kenntnisnahme.

Notfallinformationen (Kategorie „besonders“) lesen nur Sekretariat (pflegt sie), Klassenleitung, wer die Stunde hält (unterrichtend, Vertretung in der Stunde),
der Ganztag, das Krisenteam und die Sorgeberechtigten des Kindes – nicht die Schulleitung ohne Kontext. Jeder Lesezugriff wird protokolliert.

## Ereignisse und Wirkungen

- Empfängt: Zugehörigkeit begonnen/beendet, Familienbeziehung geändert, Klassenleitung geändert, Planstand freigegeben (für abgeleitete Gruppen).
- Löst aus: Konto angelegt/gesperrt (für angebundene Dienste über den Postausgang), Zugangsbrief fällig (Aufgabe).

## Bedienung

- Jede Person kann unter „Meine Rechte“ sehen, welche Rollen sie hat, woher sie kommen („Klassenleitung 7b laut Klassenzuordnung seit 01.08.“) und bis wann.
- Erklärte Sperre Beispiel: „Fehlzeiten mit Gründen sehen nur Klassenleitung und Schulleitung.“
- Systemverwaltung hat ein Werkzeug „Warum darf X das (nicht)?“, das den Prüfablauf Schritt für Schritt zeigt.

## Grenzfälle und Beispiele

- Frau Yilmaz ist Lehrkraft an der Schule und Mutter von Emre (6a): ein Konto, zwei Zugehörigkeiten. In der App wechselt sie zwischen „Dienst“ und „Familie“; Rechte mischen sich nicht (sie sieht Emres Klassenbuch nur als Mutter, nicht als Lehrkraft, es sei denn, sie unterrichtet die 6a – dann zeigt das System einen Befangenheitshinweis, keine Sperre, E4).
- Vertretungslehrkraft in der 3. Stunde der 9c: darf heute Anwesenheit und Thema eintragen, sieht ab morgen nichts mehr.
- Vater mit Auskunftssperre: Rechteprüfung endet in Schritt 6; er bekommt keine Elternbriefe; die Klassenleitung sieht nur „Besonderheit beim Sorgerecht – Sekretariat fragen“.
- Elternteil eines Kindes, das die Schule am 31.07. verlässt, mit Geschwisterkind an derselben Schule: Konto bleibt aktiv, nur das eine Kind verschwindet.

## Entscheidungen und offene Punkte

- Abgeleitete Rollen werden berechnet, nicht gespeichert; für schnelle Prüfung darf die Architektur einen Zwischenspeicher vorsehen, der aus Ereignissen neu aufgebaut wird (kein führender Wert).
- ⚑ prüfen: Altersgrenze für Passwortrücksetzung durch Lehrkräfte; Rechte von Eltern volljähriger Schüler/innen (Pilot NRW: SchulG NRW; BW: SchG BW). In der Pilot-Grundschule sind alle Kinder unter der Altersgrenze; Zugangsbriefe und Rücksetzen laufen dort über Klassenleitung und Eltern.
- Entschieden (E4): Befangenheit bei eigenen Kindern ist ein Hinweis, keine Sperre.
