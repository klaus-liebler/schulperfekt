# SchulPerfekt – Fachkonzepte

Stand: 22.11.2026 · Entwurf 6 (zuletzt: Pilot Grundschule NRW im fiktiven Ort Lindenbrück, Schulsiegel bestätigt) · Ansprechpartner: Klaus

Die Fachkonzepte sind Schritt 2 nach der [Anforderungsanalyse](../anforderungen/README.md). Sie beschreiben **fachlich**, wie SchulPerfekt
die Anforderungen erfüllt: welche Begriffe und Daten es gibt, welche Abläufe und Regeln gelten, wer was darf und welche Ereignisse
andere Module auslösen. Sie sind bewusst **technikneutral** (kein Tabellen- oder Klassenentwurf); die Umsetzung folgt in
`architektur.md` und `datenmodell.md`. Vorbild ist der Teil „Fachkonzepte“ in `architektur.md` von VhsPerfekt (Zeitliche Gültigkeit,
Buchungsrechte mit Prüfablauf, Aufgabenmodell): Kurzfassung vorneweg, dann Datenmodell als Tabelle, Abläufe als nummerierte
Schritte, Beispiele mit echten Zahlen.

Die Anforderungen bleiben führend. Wo ein Fachkonzept etwas festlegt, das die Anforderungen offen lassen, steht es als
**Festlegung** im Abschnitt „Entscheidungen“ des jeweiligen Konzepts und gesammelt [unten](#festlegungen).

## Aufbau jedes Fachkonzepts

| Abschnitt | Inhalt |
| --- | --- |
| Kurzfassung | drei bis fünf Sätze: was das Konzept löst und welche Grundidee trägt |
| Bezug | abgedeckte UC/FA, Phase, berührte Wirkungsketten (W1 …), benachbarte Fachkonzepte |
| Begriffe | Fachbegriffe, wie sie in Oberfläche und Fachcode heißen |
| Fachliches Datenmodell | Gegenstände mit wichtigen Angaben und Art der Zeitlichkeit (bitemporal, Ereignis, Planstand, eingefroren) |
| Abläufe | nummerierte Schritte, je Ablauf mit Auslöser, Ergebnis und angebotenem Folgeschritt |
| Regeln | nummeriert (`R1`, `R2` …), zitierbar als „FK-06 R3“; Nummern werden nie neu vergeben |
| Rollen und Rechte | wer liest, ändert, gibt frei; Datenkategorie nach [FK-00](00-grundlagen.md#datenkategorien-und-schutzstufen) |
| Ereignisse und Wirkungen | was das Konzept auslöst und was es von anderen empfängt |
| Bedienung | erklärte Sperren, Folgeschritte, „Was als Nächstes?“-Beiträge, Touren |
| Grenzfälle und Beispiele | konkrete Fälle, die das Konzept richtig behandeln muss (Grundlage für Tests) |
| Entscheidungen und offene Punkte | Festlegungen dieses Konzepts, ⚑-Stellen, Fragen an Klaus |

## Übersicht

| Nr. | Fachkonzept | Module | Phase | Stand |
| --- | --- | --- | --- | --- |
| FK-00 | [Grundlagen: Mandanten, Zeit, Ereignisse, Protokoll, Trockenlauf](00-grundlagen.md) | Querschnitt, 20 | 0 | Entwurf 1 |
| FK-01 | [Identität, Konten und Rechte](01-identitaet-und-rechte.md) | 1 | 0–1 | Entwurf 1 |
| FK-02 | [Personen, Familienmodell und Schullaufbahn](02-personen-und-familie.md) | 2 | 0–1 | Entwurf 1 |
| FK-03 | [Schuljahreswechsel mit Trockenlauf](03-schuljahreswechsel.md) | 2 (FA-207, FA-217–225) | 0 | Entwurf 1 |
| FK-04 | [Schuljahr, Lerngruppen und Stundenplan](04-schuljahr-und-stundenplan.md) | 3 | 0–1 | Entwurf 1 |
| FK-05 | [Planungsmodell und Optimierer](05-planungsmodell-und-optimierer.md) | 3, 4, 22 | 1 (Vertretung), 3 (Stundenplan) | Entwurf 1 |
| FK-06 | [Vertretungsplanung](06-vertretungsplanung.md) | 4 | 1 | Entwurf 1 |
| FK-07 | [Klassenbuch und Anwesenheit](07-klassenbuch-und-anwesenheit.md) | 5 | 1 | Entwurf 1 |
| FK-08 | [Krankmeldung, Beurlaubung und Elternkommunikation](08-krankmeldung-und-elternkommunikation.md) | 8 | 1 | Entwurf 1 |
| FK-09 | [Aufgaben, Automatik und Dokumente](09-aufgaben-und-dokumente.md) | 20, 21 | 0–1 | Entwurf 1 |
| FK-10 | [KI-Assistenz](10-ki-assistenz.md) | 22 | 1 | Entwurf 1 |
| FK-11 | [Bedienhilfen und Lernprogramm](11-bedienhilfen.md) | 32 | 0–1 | Entwurf 1 |
| FK-12 | [Schulanmeldung und Aufnahmeverfahren](12-schulanmeldung-und-aufnahme.md) | 34 | 1 | Entwurf 1 |
| FK-13 | [SmartStatistics: Statistiken mit KI, ohne Daten an die KI](13-smartstatistics.md) | 17, 22 | 3 | Entwurf 1 |
| FK-14 | [Schulungsbetrieb: Mehrfach-Instanzen und Spielzeit](14-schulungsbetrieb-instanzen-und-spielzeit.md) | 32 | 1 | Entwurf 1 |
| FK-15 | [Unterrichts-Apps: eingebaut oder angebunden](15-unterrichts-apps.md) | 14 | 1 | Entwurf 1 |
| FK-16 | [Schnellauswahl und Hilferuf](16-schnellauswahl-und-hilferuf.md) | 32, 12 | 1 | Entwurf 1 |

Damit sind Phase 0 und 1 abgedeckt (Stand Anforderungen Entwurf 6). Für Phase 2 vorbereitet, ohne dass das Datenmodell später umgebaut werden muss: Gremienrollen mit Amtszeit und Wahlrecht aus dem Familienmodell (Modul 33, in FK-01/FK-02/FK-11), Langzeit- und Lern-App-Aufgaben (FA-512, FA-1417 ff., in FK-07). Für Phase 3 vorbereitet: Sammlungen mit Wartung und Reparatur (Rollen je Sammlung in FK-01, Lagerorte und Reservierung je Stundeninstanz in FK-04, Fristen in FK-09) und Auslagenabrechnung (Belegarchiv in FK-09, Belegerkennung in FK-10). Nicht enthalten, aber in Phase 1 genannt: das Dashboard (Modul 17, Kern) – es zeigt nur
Kennzahlen aus den hier beschriebenen Daten und bekommt mit der Statistik in Phase 2 ein eigenes Konzept. Fachkonzepte für
Phase 2 (Notfall-Lagebild und Gesundheit, Leistung und Zeugnisse, Förderung, Veranstaltungen, Statistik, Telefonie) folgen; die
Schnittstellen dorthin sind in den Phase-1-Konzepten schon benannt (z. B. Anwesenheit des Tages für das Lagebild, W4).

## Wie die Konzepte zusammenhängen

```mermaid
flowchart LR
    FK00["FK-00 Grundlagen<br/>Zeit, Ereignisse, Protokoll, Trockenlauf"]
    FK01["FK-01 Identität und Rechte"]
    FK02["FK-02 Personen und Familie"]
    FK03["FK-03 Schuljahreswechsel"]
    FK04["FK-04 Schuljahr und Stundenplan"]
    FK05["FK-05 Planungsmodell und Optimierer"]
    FK06["FK-06 Vertretung"]
    FK07["FK-07 Klassenbuch"]
    FK08["FK-08 Krankmeldung und Elternkommunikation"]
    FK09["FK-09 Aufgaben und Dokumente"]
    FK10["FK-10 KI-Assistenz"]
    FK11["FK-11 Bedienhilfen"]
    FK12["FK-12 Aufnahmeverfahren"]
    FK12 -->|aufgenommene Kinder, Freundeswünsche| FK03
    FK02 -->|Geschwister, Familie| FK12
    FK02 -->|Familienmodell: wer darf, wer bekommt Post| FK01
    FK02 -->|Familienmodell| FK08
    FK02 --> FK03
    FK04 --> FK03
    FK04 -->|Tagesplan, Stundeninstanzen| FK07
    FK04 -->|Planstand| FK06
    FK05 -->|Regeln, Prüfer, Löser| FK06
    FK10 -->|Restriktion übersetzen| FK05
    FK06 -->|Vertretungsplanstand| FK07
    FK08 -->|Krankmeldung, Beurlaubung| FK07
    FK07 -->|unerklärt fehlend| FK08
    FK07 -->|Nachfrage, Fristen| FK09
    FK00 -.-> FK01 & FK09 & FK11
```

## Festlegungen

Diese Punkte lassen die Anforderungen offen; die Fachkonzepte legen sie fest. **F1 bis F8 von Klaus bestätigt am 22.11.2026.**

| Nr. | Festlegung | Konzept |
| --- | --- | --- |
| F1 | **Personen gehören der Installation, nicht der Schule.** Eine Person existiert je Installation (Träger) einmal; Schulen sehen sie nur über eine Zugehörigkeit (Schüler/in, Beschäftigte, Sorgeberechtigte eines eigenen Schülers). So funktionieren ein Elternkonto für mehrere Schulen (FA-106, FA-216) und Geschwister an anderen Schulen der Installation (FA-212) ohne Kopien. | FK-00, FK-02 |
| F2 | **Beobachtung und Erklärung getrennt:** Die Lehrkraft erfasst nur, ob jemand da ist; warum jemand fehlt (Krankmeldung, Beurlaubung, Fahrt), ist ein eigener Gegenstand. Beides wird erst in der Auswertung zusammengeführt. Das beseitigt Offline-Konflikte zwischen Klassenbuch und Krankmeldung. | FK-07 |
| F3 | **Schuljahreswechsel als vorausdatierte Änderungen:** Scharf schalten schreibt alle Änderungen bitemporal mit Gültigkeit ab Stichtag (01.08.). Bis zum Stichtag ist Rückgängig ein normaler Korrekturvorgang. Der Trockenlauf ist derselbe Vorgang im Ausführungskontext „Trockenlauf“. | FK-03 |
| F4 | **KI formuliert nur aus einem Bausteinkatalog:** Die KI übersetzt Text in Regelbausteine mit Parametern (z. B. „nicht verfügbar: Di, Std. 1–2“), nie in freien Code oder freie Formeln. Neue Bausteine entstehen nur durch Entwicklung. | FK-05, FK-10 |
| F5 | **Ausführungskontext statt Sonderlogik:** Echtbetrieb, Trockenlauf und Übung unterscheiden sich nur darin, wohin Wirkungen nach außen gehen (versenden oder in den Prüf-Postausgang). Alle Abläufe kennen genau eine Stelle für Wirkungen nach außen. | FK-00, FK-11 |
| F6 | **Empfänger werden beim Versand eingefroren:** Wer eine Nachricht bekommt und bestätigen muss, wird zum Versandzeitpunkt aus dem Familienmodell bestimmt und gespeichert; eine spätere Sorgerechtsänderung berechnet nur offene Bestätigungen neu (UC-210), alte bleiben belegt. | FK-08 |
| F7 | **Grund der Abwesenheit von Beschäftigten ist sensibel:** Im Kollegium sichtbar ist nur „abwesend“ (ohne Art), die Art sehen Schulleitung, Vertretungsplanung und die Person selbst. Eltern und Schüler/innen sehen nur Änderungen (FA-414). | FK-06 |
| F8 | **Angemeldete Kinder sind Personen der Installation** mit Zugehörigkeit „angemeldet“, nicht ein eigener Bewerberdatensatz. So gelten Dublettenprüfung, Familienmodell und Geschwisterkriterium sofort, und aufgenommene Kinder gehen ohne Neuerfassung in Klassenbildung und Schuljahreswechsel; abgelehnte werden nach Frist gelöscht. | FK-12 |
| F10 | **Schulungsinstanzen sind getrennte Prozesse mit je eigener Datenbank** in einem gemeinsamen PostgreSQL-Container, nicht Mandanten in einem Prozess; bis 20 Instanzen (Auftrag von Klaus, 24.11.2026). | FK-14 |
| F11 | **Zustand zu einem Zeitpunkt nur durch Kopie einer Vorlage**, nie durch Nachspielen beim Sprung: schnell, deterministisch, rückwärts wie vorwärts; die Spielzeit gilt nur für fachliche Zeit, Echtzeit-Abläufe bleiben in Realzeit. | FK-14 |
| F9 | **Statistiken mit KI ohne Datenabfluss:** Die KI beschreibt Statistiken nur deklarativ über einen semantischen Katalog; SchulPerfekt prüft (Rechte, Mindestzellgröße, Zweck) und rechnet selbst, das Ergebnis geht nur an den Menschen, die KI erhält Metadaten. Probeläufe nur gegen die Demoschule (Idee von Klaus, 23.11.2026). | FK-13 |

## Entschiedene Fragen

Von Klaus am 22.11.2026 entschieden (Vorschläge übernommen):

| Nr. | Frage | Entscheidung | Konzept |
| --- | --- | --- | --- |
| E1 | Zählt eine Krankmeldung der Eltern sofort als entschuldigt? | Schulregel; Standard: entschuldigt, wenn die Krankmeldung bis Unterrichtsbeginn der betroffenen Stunde vorlag, sonst offen bis zur Entschuldigung ⚑ prüfen | FK-07 |
| E2 | Wer gibt Vertretungen frei, wenn die Schulleitung nicht erreichbar ist? | eigene, befristet vergebbare Rolle „Vertretungsplanung“; ob sie ohne Schulleitung freigeben darf, ist Schulregel (Standard: ja) | FK-06 |
| E3 | Ab wann fragt das System bei unerklärtem Fehlen nach? | Schulregel; Standard: Ende der 2. Stunde, Eskalation zur Schulleitung bei zweiter Schwelle (Standard 10:30) | FK-07 |
| E4 | Befangenheit, wenn eine Lehrkraft das eigene Kind unterrichtet oder vertritt | Hinweis, keine Sperre | FK-01, FK-06 |
| E5 | Organisationen (Jugendamt, Träger) im Familienmodell | eigener Gegenstand „Organisation“ mit Ansprechpersonen; Sorgebeziehung und Zustellung dürfen auf Person oder Organisation zeigen | FK-02 |
| E6 | Wie viele Zeitraster je Schule? | beliebig viele, Zuordnung je Jahrgang bzw. Lerngruppe und Wochentag | FK-04 |
| E7 | Laufzeit des Trockenlaufs im Schuljahreswechsel | als NFA-18 übernommen: unter 5 Minuten für eine Schule mit 2.000 Schüler/innen | FK-03 |

## Offene Fragen

- Tech-Stack, Lizenz, MDM und Pilotschule sind seit 22.11.2026 entschieden (Anforderungen, „Entscheidungen und offene Fragen“): VhsPerfekt-Stack mit PostgreSQL, EUPL-1.2, eigene Android-Geräteverwaltung, Pilot vierzügige Grundschule im fiktiven Ort Lindenbrück (NRW). Die Fachkonzepte sind landesneutral; Beispiele und ⚑-Stellen nennen zuerst NRW. Technik siehe [`architektur.md`](../architektur.md).
- Alle mit ⚑ markierten Rechtsfragen bleiben vor der jeweiligen Phase zu prüfen.
