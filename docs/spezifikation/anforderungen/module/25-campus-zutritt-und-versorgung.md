# Modul 25 – Campus, Zutritt und Versorgung

Modul 25 der [Anforderungen](../README.md). Anwendungsfälle (UC-25nn) und funktionale Anforderungen (FA-25nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-2501 | Digitalen Schülerausweis (App/Karte mit QR/NFC) ausgeben: Ausweis, Bibliothek, Mensa, Ausleihe, ÖPNV-Hinweis | Sekretariat | Ausweis sperren bei Verlust | 3 |
| UC-2502 | Besucher/in anmelden (Handwerker, Eltern, Gäste): Termin, Besucherausweis, Anwesenheit im Lagebild | Sekretariat | Abmeldung beim Verlassen | 3 |
| UC-2503 | Schließfächer vergeben (Wartelisten, Miete, Schlüssel/Code), Rückgabe bei Abgang | Sekretariat / SV | Mietforderung über Einsammlung | 3 |
| UC-2504 | Mensa: Essen bestellen, Allergene/Ernährungsform berücksichtigen, Ausgabe per Ausweis, Guthaben aufladen | Eltern / Schüler/innen | Abmeldung bei Krankheit automatisch | 4 |
| UC-2505 | Kiosk/Pausenverkauf bargeldlos mit Taschengeldgrenze der Eltern | Schülerfirma / Kiosk | Monatsübersicht an Eltern | 4 |
| UC-2506 | Zutrittsrechte (Türen, Fachräume, Sporthalle) aus Rolle und Stundenplan ableiten | System / Hausmeister | Rechte bei Abgang entziehen | 4 |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-2501 | Digitaler Schülerausweis (App und optional Karte) mit QR/NFC, Gültigkeit, Sperre; Lesegeräte für Bibliothek, Mensa, Ausleihe, Check-in | Soll | 3 |
| FA-2502 | Besucherverwaltung mit Voranmeldung, Ausweis, Anwesenheit im Notfall-Lagebild, Löschung nach kurzer Frist | Soll | 3 |
| FA-2503 | Schließfachverwaltung mit Warteliste, Miete (über Einsammlung), Schlüssel/Code, Rückgabe in der Abgangscheckliste | Kann | 3 |
| FA-2504 | Mensa und Kiosk: Bestellung, Ernährungsform und Allergene aus Gesundheitsangaben (nur mit Einwilligung, nur als Kennzeichen), Ausgabe per Ausweis, Guthaben, Tageslimit durch Eltern, BuT-Zuschuss | Kann | 4 |
| FA-2505 | Zutrittsrechte aus Rolle, Stundenplan und Raumbuchung an eine digitale Schließanlage übergeben (Adapter) | Kann | 4 |
| FA-2506 | Regeln zur privaten Handynutzung je Jahrgang und Ort als Teil der Hausordnung, mit Bestätigung durch Eltern | Kann | 3 |
| FA-2507 | Fahrradstellplätze, Parkplätze, Elternhaltestellen als buchbare/zugeordnete Ressourcen | Kann | 4 |

## Umsetzungsstand (24.11.2026)

Erste Version (Seiten „Empfang und Campus“ und „Mensa“, Mensakarte in der Eltern-App, Besucher im Notfall-Lagebild):

- **FA-2501 Ausweis:** Sekretariat stellt Ausweise aus (zufällige Kennung mit 12 Zeichen für QR-Code oder Karte, gültig bis 31. Juli des Schuljahres).
  Neuausstellung sperrt den alten Ausweis mit Grund (z. B. „verloren“), Sperren nach Rückfrage. Prüfung durch Lesegeräte unabhängig von Groß- und
  Kleinschreibung mit klarem Grund (unbekannt, gesperrt, abgelaufen). Die Abgangsliste nennt offene Rückgaben (Schließfach, Ausweis).
- **FA-2502 Besucher:** Voranmeldung für einen kommenden Tag oder Anmeldung am Empfang mit Ankunft und Besucherausweis-Nummer (eine Nummer nie
  doppelt im Haus), Abmeldung beim Gehen. Besucher im Haus stehen im Notfall-Lagebild. Löschung 14 Tage nach dem Besuchstag ⚑ Schulregel.
- **FA-2503 Schließfächer:** Fächer mit Ort und Schloss (Schlüsselnummer oder Code), Warteliste in Eingangsreihenfolge (Vorschlag bei der Vergabe:
  die erste Person), eine Person höchstens ein Fach, Rückgabe nach Rückfrage.
- **FA-2504 Mensa (schlank):** Speiseplan mit Kennzeichnung „vegetarisch“ und den 14 Hauptallergenen ⚑, Preis je Gericht. Eltern mit Zahlungsbefugnis
  bestellen und bestellen ab bis 8:00 Uhr am Tag ⚑ Schulregel, ein Essen je Kind und Tag, nur mit ausreichendem Guthaben. Das Guthaben ist die Summe
  der Buchungen (Aufladung im Sekretariat, Essen, Gutschrift). Ausgabe per Ausweis (bestellt, schon ausgegeben, nichts bestellt). Bei einer
  Krankmeldung bestellt der Empfänger „Mensa bei Krankmeldung abbestellen“ betroffene Essen automatisch ab und schreibt sie gut: heute nur vor dem
  Bestellschluss, Folgetage immer.
- Noch offen: Kiosk mit Taschengeldgrenze (UC-2505), Allergene des Kindes aus Gesundheitsangaben mit Einwilligung, BuT-Zuschuss, Miete für
  Schließfächer über die Einsammlung, Zutrittsrechte an eine Schließanlage (FA-2505), Handyregeln (FA-2506), Stellplätze (FA-2507), Karten mit NFC.
