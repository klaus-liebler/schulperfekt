# Modul 23 – Gemeinschaft, Gremien und Förderverein

Modul 23 der [Anforderungen](../README.md). Anwendungsfälle (UC-23nn) und funktionale Anforderungen (FA-23nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-2301 | Förderverein führt Mitglieder, Beiträge (SEPA-Einzug), Spendenquittungen und Zuschüsse an Klassen | Förderverein | Zuschuss als Befreiung in einer Einsammlung (FA-1607) übernehmen | 4 |
| UC-2302 | SV und Klassenrat: Sitzungen, Anträge, Abstimmungen, Protokolle, SV-Budget (ausgeführt in Modul 33) | Schüler/innen / SV-Lehrkraft | Beschluss an Schulleitung weitergeben | 3 |
| UC-2303 | Schulfotos und Jahrbuch: Fotos sammeln, Einwilligungen automatisch prüfen (Verpixelung/Ausschluss), Freigabe | Lehrkraft / Orga-Team | Jahrbuch-Export | 4 |
| UC-2304 | Fundbüro mit Foto, Abholung, Aussonderungsfrist | Hausmeister / Sekretariat | Eltern informieren, wenn Name erkennbar | 4 |
| UC-2305 | Börsen (Schulbücher, Kleidung, Instrumente) zwischen Familien der Schule | Eltern | Übergabe vereinbaren | 4 |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-2301 | Förderverein als eigener Mandantenteil: Mitglieder (auch Nicht-Eltern), Beiträge per SEPA, Spendenbescheinigungen, Kassenbuch, getrennte Rechte und Daten vom Schulbetrieb | Kann | 4 |
| FA-2302 | SV-, Klassenrat- und Gremienarbeit mit Anträgen, Abstimmungen (offen/geheim), Protokollen und Budget | Soll | 3 |
| FA-2303 | Fotoverwaltung mit automatischer Prüfung der Fotoeinwilligungen je abgebildeter Person (Markierung, Ausschluss), Löschfristen | Soll | 4 |
| FA-2304 | Fundbüro und Börsen mit Fristen und Datensparsamkeit | Kann | 4 |
| FA-2305 | Alumni-Kontakt nur mit ausdrücklicher Einwilligung beim Abgang, getrennt von der Schülerakte | Kann | 4 |

## Umsetzungsstand (24.11.2026)

Erste Version (Seiten „Fundbüro“ unter Haus und „Förderverein“ unter Schule):

- **FA-2304 Fundbüro:** Beschäftigte erfassen Fundstücke mit Beschreibung (ohne Namen von Kindern), Fundort und optionalem Foto; Abholung mit Angabe,
  wer abholt; Aussondern erst nach 60 Tagen (⚑ Schulregel), dann wird auch das Foto gelöscht. Vor dem Fristende erklärt die Schaltfläche, warum sie gesperrt ist.
- **FA-2301 Förderverein:** eigener Bereich mit Rolle „Förderverein (Vorstand)“ – die Schulleitung sieht die Vereinsdaten nicht, der Vorstand keine
  Schülerdaten. Mitglieder (auch Nicht-Eltern) mit Jahresbeitrag, Beitragseingänge, Austritt, Zuschüsse (optional für eine Klasse), Stand des Jahres.
  Demoschule: Frau Sommer ist Kassenwartin (erfunden).
- Offen: SEPA-Einzug und Spendenbescheinigungen, Übernahme eines Zuschusses als Befreiung in eine Einsammlung (UC-2301), Fotos mit Einwilligungsprüfung
  (FA-2303), Börsen, Alumni (FA-2305); SV-Arbeit läuft über Modul 33.
