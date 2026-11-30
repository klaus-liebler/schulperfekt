# Modul 26 – Lernwege, Portfolio und Talente

Modul 26 der [Anforderungen](../README.md). Anwendungsfälle (UC-26nn) und funktionale Anforderungen (FA-26nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-2601 | ePortfolio führen: Arbeiten, Reflexionen, Zertifikate über die Schulzeit, beim Abgang mitnehmen | Schüler/in | Teil für Bewerbung freigeben | 4 |
| UC-2602 | Lernzeit/Lernbüro buchen: Schüler/innen wählen Angebote (Fach, Lehrkraft, Raum) mit Plätzen; Anwesenheit folgt | Schüler/innen | Lernziele dokumentieren | 3 |
| UC-2603 | Berufsorientierung: Potenzialanalyse, Berufsfelderkundung, Praktika, Beratungsgespräche, Anschlussvereinbarung (NRW: KAoA ⚑ prüfen) | Studien- und Berufswahlkoordination | Bescheinigung ins Portfolio | 3 |
| UC-2604 | Begabtenförderung (Drehtürmodell, Enrichment): Teilnahme, verpasster Unterricht, Absprache mit Fachlehrkräften | Koordination | Klassenbuch vormerken | 4 |
| UC-2605 | Wettbewerbe und Zertifikate (Mathematik-, Sprachwettbewerbe, Sprachzertifikate) anmelden, Gebühren einsammeln, Ergebnisse ins Portfolio | Lehrkraft | Urkunde drucken | 4 |
| UC-2606 | Nachhilfe- und Lernpatenbörse innerhalb der Schule (ältere helfen jüngeren) | Schüler/innen | Treffen und Raum buchen | 4 |
| UC-2607 | Austausch/Erasmus+: Gastschüler/innen aufnehmen, Gastfamilien, Programm, Fördermittelnachweise | Koordination | Teilnahmebescheinigungen | 4 |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-2601 | ePortfolio je Schüler/in mit Artefakten, Reflexionen, Zertifikaten; Eigentum der Schüler/innen, Export beim Abgang (offenes Format) | Soll | 4 |
| FA-2602 | Wahlangebote mit Plätzen für Lernzeiten/Lernbüros/Förderbänder, wöchentlich buchbar, Anwesenheit im Klassenbuch | Soll | 3 |
| FA-2603 | Berufs- und Studienorientierung mit Standardelementen des Landesprofils (NRW KAoA ⚑ prüfen), Praktika (FA-706), Beratung, Anschlussvereinbarung | Soll | 3 |
| FA-2604 | Begabtenförderung und Enrichment mit Teilnahme, verpasstem Unterricht und Nachholplan | Kann | 4 |
| FA-2605 | Wettbewerbe, Zertifikatsprüfungen und Urkunden mit Anmeldung, Gebühr (Einsammlung), Ergebnis | Kann | 4 |
| FA-2606 | Lernpaten-/Nachhilfebörse innerhalb der Schule mit Einwilligung der Eltern bei Minderjährigen | Kann | 4 |
| FA-2607 | Austauschprogramme mit Gastschüler/innen als zeitlich begrenzte Mitglieder der Schule | Kann | 4 |

## Umsetzungsstand (24.11.2026)

Erste Version (Seite „Portfolio und Wettbewerbe“, Karte „Mein Portfolio“ in der Schüler-App):

- **FA-2601 ePortfolio:** Das Kind legt Arbeiten und Reflexionen selbst an, gibt einzelne Einträge für Bewerbungen frei (★) und lädt alles oder nur
  die freigegebenen Einträge als offene JSON-Datei herunter. Lehrkräfte mit Bezug zum Kind tragen Zertifikate und Bescheinigungen ein; diese kann das
  Kind nicht entfernen, eigene Einträge schon. Eltern lesen mit (Rechte nach Familienmodell), fremde Eltern nie.
- **FA-2605 Wettbewerbe:** Wettbewerb mit Datum und Teilnehmenden aus einer Klasse anlegen, Ergebnis je Kind eintragen – es erscheint als Eintrag
  „Wettbewerb“ im Portfolio. Gebühren laufen weiter über Einsammlungen (Modul 16).
- Offen: Lernzeiten/Lernbüros mit Plätzen (FA-2602), Berufsorientierung nach Landesprofil (FA-2603), Begabtenförderung (FA-2604), Lernpatenbörse
  (FA-2606), Austauschprogramme (FA-2607), Dateien als Anhang im Portfolio.
