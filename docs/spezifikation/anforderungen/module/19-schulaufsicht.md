# Modul 19 – Schulaufsicht

Modul 19 der [Anforderungen](../README.md). Anwendungsfälle (UC-19nn) und funktionale Anforderungen (FA-19nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-1901 | Gemeldete Statistiken und Ausfallberichte einsehen (nur aggregiert) | Schulaufsicht | Rückfrage an Schule | 4 |
| UC-1902 | Meldungen der Schule entgegennehmen (z. B. besondere Vorkommnisse) mit Eingangsbestätigung | Schulaufsicht | Vorgang abschließen | 4 |

## Umsetzungsstand (23.11.2026, Phase 4)

| Anforderung | Stand |
| --- | --- |
| FA-1901, UC-1902 | Seite „Schulaufsicht“: Die Schulleitung meldet (besonderes Vorkommnis, Unterrichtsausfall, Personalbedarf, Sonstiges) als eingefrorenes, versiegeltes Dokument mit Prüfadresse; die Aufsicht bestätigt den Eingang, optional mit Rückfrage, die Schule sieht beides |
| FA-1902, UC-1901 | Kennzahlen je Schule ohne Einzeldaten: Schülerzahl, Unterrichtsausfall je Monat (geplant, vertreten, entfallen, Quote), unbestätigte Meldungen |
| FA-1901 (Export) | (24.11.2026) Amtliche Schulstatistik zum Stichtag als signierter Export: die Kontrollzahlen (nur Zahlen, keine Personendaten) gehen als versiegeltes Dokument an die Schulaufsicht; bei offenen Plausibilitätsbefunden nur ausdrücklich „trotzdem“, mit Hinweis im Dokument |
| Rückfragen | (24.11.2026) Eine Rückfrage der Aufsicht wird in der Schule eine Aufgabe für die Schulleitung (7 Tage); die Antwort geht als versiegeltes Dokument zurück, die Aufgabe schließt sich, beide Seiten sehen die Antwort |
| offen | Übergabe an konkrete Landessysteme (Schnittstelle je Land ⚑), Statistikformate der Länder |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-1901 | Meldungen und Berichte als signierte Exporte mit Eingangsprotokoll; kein direkter Zugriff auf Einzeldaten | Soll | 4 |
| FA-1902 | Optionales Leseportal für aggregierte Kennzahlen mehrerer Schulen | Kann | 4 |
