# Modul 22 – KI-Assistenz (Querschnitt) ★

Modul 22 der [Anforderungen](../README.md). Anwendungsfälle (UC-22nn) und funktionale Anforderungen (FA-22nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-2201 | Natürlichsprachliche Restriktion in eine prüfbare Regel übersetzen (hart/weich, Gültigkeit) | Lehrkraft | Regel bestätigen | 1 |
| UC-2202 | Elternbrief oder Mitteilung entwerfen lassen (einfache Sprache, Übersetzung) | Lehrkraft / Sekretariat | Entwurf bearbeiten und senden | 2 |
| UC-2203 | Fragen an die Daten stellen („Welche Klassen hatten im Oktober mehr als 10 % Ausfall?“) mit nachvollziehbarer Abfrage | Schulleitung | als Auswertung speichern | 3 |
| UC-2204 | Zeugnisbemerkung oder Förderplanfortschreibung als Vorschlag aus Stichpunkten | Lehrkraft | übernehmen oder verwerfen | 3 |
| UC-2205 | Hilfe-Assistent zur Bedienung („Wie beantrage ich eine Fortbildung?“) | alle | zur Funktion springen | 2 |

## Umsetzungsstand (23.11.2026)

| Anforderung | Stand |
| --- | --- |
| FA-2207 bis FA-2210 | **MCP-Server** `/mcp` (JSON-RPC, Streamable HTTP mit JSON-Antworten, Protokoll 2025-06-18) mit OAuth 2.1: Metadaten unter `/.well-known/oauth-authorization-server` und `/.well-known/oauth-protected-resource`, Zustimmungsseite `/oauth/authorize`, Token `/oauth/token`, nur PKCE S256 und nur von der Systemverwaltung freigegebene Clients mit eingetragenen Rücksprungadressen (keine Selbstregistrierung); Codes 5 Minuten, Sitzungen 8 Stunden, beides nur als Prüfwert gespeichert, Sitzungen unter SmartStatistics trennbar, Clients sperrbar; Kanal „KI-Agent (MCP)“ in jedem Vorgang. Werkzeuge: `katalog`, `ereigniskatalog`, `pruefen`, `probelauf` (Werte nur aus der Übungsschule), `ausfuehren` (speichert für die Person, an den Agenten nur Metadaten), `live_trigger_vorschlagen`. Ende-zu-Ende mit curl geprüft |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-2201 | KI-Anbieter austauschbar über Adapter (Cloud-API, z. B. Claude; lokal betriebenes Modell beim Träger); je Schule und je Funktion abschaltbar | Muss | 1 |
| FA-2202 | Pseudonymisierung vor jedem Cloud-Aufruf (Kürzel statt Namen, keine Gesundheits- oder Förderdaten), Rückübersetzung im System | Muss | 1 |
| FA-2203 | Strukturierte Ein- und Ausgaben (JSON-Schema/Tool-Aufrufe); Ergebnisse werden vor Übernahme deterministisch geprüft | Muss | 1 |
| FA-2204 | KI schlägt vor, Menschen entscheiden; jede KI-Ausgabe ist als solche gekennzeichnet, mit Begründung und Protokoll (Eingabe-Hash, Modell, Zeit) | Muss | 1 |
| FA-2205 | Keine automatisierten Entscheidungen mit rechtlicher Wirkung für Schüler/innen (Noten, Versetzung, Maßnahmen) durch KI | Muss | 1 |
| FA-2206 | Kostenkontrolle je Schule (Budget, Zähler), Fallback ohne KI | Soll | 1 |
| FA-2207 | **MCP-Server** in SchulPerfekt: Anmeldung per OAuth 2.1 über SchulPerfekt (nur vorab von der Systemverwaltung freigegebene Clients), Agent handelt immer im Namen und mit den Rechten einer Person, Sitzungen widerrufbar, schulweit sperrbar, jede Anfrage protokolliert (FK-13) | Soll | 3 |
| FA-2208 | Die KI sieht für Statistiken nur Katalog, Ereigniskatalog, Prüfergebnisse und Metadaten der Läufe – nie Werte der Schule (auch nicht aggregiert) | Muss | 3 |
| FA-2209 | Probelauf gegen die synthetische Demoschule mit gleichem Schema; dort darf die KI Werte sehen, um ihre Beschreibung zu prüfen | Soll | 3 |
| FA-2210 | Statistik-Beschreibungen der KI sind Vorschläge: Schema- und Regelprüfung vor jeder Ausführung, Ablehnung mit Begründung und Änderungsvorschlag | Muss | 3 |
