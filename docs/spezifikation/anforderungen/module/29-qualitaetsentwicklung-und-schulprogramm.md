# Modul 29 – Qualitätsentwicklung und Schulprogramm

Modul 29 der [Anforderungen](../README.md). Anwendungsfälle (UC-29nn) und funktionale Anforderungen (FA-29nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-2901 | Schulprogramm und Konzepte (Medienkonzept, Förderkonzept, Fahrtenkonzept) versioniert pflegen, Beschlüsse verknüpfen | Schulleitung / Steuergruppe | zur Schulkonferenz vorlegen | 3 |
| UC-2902 | Interne Evaluation (Befragung von Schüler/innen, Eltern, Kollegium) mit Wiederholung und Vergleich | Steuergruppe | Maßnahmen ableiten | 3 |
| UC-2903 | Fortbildungsplanung der Schule (Bedarf, Plan, Budget, Teilnahme) | Fortbildungsbeauftragte/r | Anträge einsammeln | 3 |
| UC-2904 | Fördermittel (z. B. Digitalpakt, Landesprogramme) mit Verwendungsnachweis aus Inventar und Bestellungen | Schulleitung / Schulträger | Nachweis exportieren | 4 |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-2901 | Schulprogramm und Konzepte als versionierte Dokumente mit Beschlussbezug und Wiedervorlage | Soll | 3 |
| FA-2902 | Evaluation mit Fragebogenbibliothek, Zielgruppen, Wiederholung, Vergleich und Mindestgruppengröße (nutzt FA-816) | Soll | 3 |
| FA-2903 | Fortbildungsplan der Schule mit Bedarf, Budget, Teilnahmen (verknüpft mit FA-1303) | Soll | 3 |
| FA-2904 | Fördermittelnachweise aus Inventar, Bestellungen und Gerätebestand erzeugen | Kann | 4 |

## Umsetzungsstand (24.11.2026)

Erste Version (Seite „Schulprogramm und Fortbildung“ unter Jahresplanung):

- **FA-2901 Schulprogramm und Konzepte:** Schulprogramm, Medien-, Förder-, Fahrten- und Ganztagskonzept in Fassungen. Ein offener Entwurf wird
  überarbeitet; „Beschluss vermerken“ (Gremium und Datum, Freigaberecht) macht die Fassung unveränderlich, jede spätere Änderung ist eine neue Fassung.
  Wiedervorlage nach Beschluss (Standard 24 Monate), 30 Tage vorher markiert. Das Kollegium liest mit.
- **FA-2903 Fortbildungsplan:** Bedarf der Schule je Schuljahr mit Priorität und Budget; Fortbildungsanträge (Modul 13) werden zugeordnet, wenn ihr
  Titel fehlertolerant zum Thema passt; genehmigte Kosten gegen das Budget.
- Offen: Evaluation mit Fragebogenbibliothek (FA-2902, nutzt die Mindestgröße wie Modul 24), Fördermittelnachweise (FA-2904), Verknüpfung mit
  Beschlüssen aus Modul 33, Wiedervorlage als Aufgabe.
