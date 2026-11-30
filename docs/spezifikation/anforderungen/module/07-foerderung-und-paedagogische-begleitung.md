# Modul 7 – Förderung und pädagogische Begleitung

Modul 7 der [Anforderungen](../README.md). Anwendungsfälle (UC-7nn) und funktionale Anforderungen (FA-7nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-701 | Förderplan anlegen, fortschreiben und mit Beteiligten (Eltern, Fachlehrkräfte) abstimmen | Sonderpädagogik / Klassenleitung | Evaluationstermin setzen | 2 |
| UC-702 | Sonderpädagogischen Förderbedarf (Verfahren, Bescheid, Förderort) dokumentieren ⚑ prüfen | Schulleitung / Sonderpädagogik | Statistik und Zeugnis berücksichtigen | 3 |
| UC-703 | Pädagogische Beobachtung festhalten (für berechtigte Kreise sichtbar) | Lehrkraft | Klassenleitung informieren | 2 |
| UC-704 | Vertrauliche Beratung der Schulsozialarbeit dokumentieren (nur für die Fachkraft, Schweigepflicht) | Schulsozialarbeit | Wiedervorlage | 3 |
| UC-705 | Schulbegleitung/Integrationshilfe einplanen (Stundenplan, Vertretung bei Ausfall) | Koordination | Träger der Eingliederungshilfe informieren | 3 |
| UC-706 | Sprachförderung, Deutsch als Zielsprache, Seiteneinsteiger begleiten | Lehrkraft | Lernstand dokumentieren | 3 |
| UC-707 | Kinderschutz-Verdacht nach festgelegtem Ablauf dokumentieren (Gefährdungseinschätzung, insoweit erfahrene Fachkraft) | Lehrkraft / Schulleitung | nur Schulleitung und Fachkraft sehen den Vorgang | 3 |
| UC-708 | Berufsorientierung und Praktika begleiten (Potenzialanalyse, Praktikumsplatz, Betreuung) | Lehrkraft | Praktikumsvertrag erzeugen | 3 |

## Umsetzungsstand (23.11.2026, Fahrplan I8)

| Anforderung | Stand |
| --- | --- |
| FA-701 | Förderplan je Kind mit Anlass, Ausgangslage und Evaluationsdatum (versioniert), Zielen mit Bereich, Maßnahmen, verantwortlicher Person, Stand und Auswertung (versioniert; „erreicht“ nur mit Auswertung), Beteiligung (Elterngespräch, Kenntnisnahme der Eltern in der App, Stellungnahme), Förderplan als versiegeltes PDF. Zeitplaner (montags): Evaluation fällig → Aufgabe für die Klassenleitung |
| FA-703 | Pädagogische Notizen mit den Stufen „nur für mich“, Klassenteam, Förderteam, Schulleitung; Text verschlüsselt; Eltern sehen Notizen nie und können keine schreiben |
| FA-704 | (24.11.2026) Kinderschutzvorgang auf der Seite „Beratung und Kinderschutz“: Anhaltspunkte melden dürfen alle Beschäftigten (Lehrkräfte, pädagogisches Personal, weitere Beschäftigte); danach sehen und führen den Vorgang nur Schulleitung und Beratungsteam, die meldende Person nicht mehr. Fester Ablauf: Anhaltspunkte, Beratung im Team mit der Schulleitung, Gefährdungseinschätzung mit insoweit erfahrener Fachkraft (Stufe und Fachstelle Pflicht), Gespräch mit Eltern und Kind, Hinwirken auf Hilfen, Information des Jugendamts, Abschluss (NRW nach § 4 KKG und § 42 Abs. 6 SchulG ⚑ prüfen). Schritte überspringen nur mit Begründung; das Jugendamt vor der Einschätzung nur bei akuter Gefährdung. Eigenes, nicht änderbares Protokoll mit verschlüsselten Texten; Schutzstufe „besonders“, jeder Lesezugriff protokolliert. Übergang aus einem Beratungsfall (FA-2402). Die Startseite der Schulleitung zeigt nur die Zahl offener Vorgänge |
| FA-702 | (24.11.2026) Sonderpädagogischer Unterstützungsbedarf auf der Förderkarte, versioniert je Kind und Förderschwerpunkt (NRW nach AO-SF ⚑): Verfahrensstand (beantragt, Gutachten, festgestellt, nicht festgestellt, aufgehoben), bei „festgestellt“ Pflicht für Förderort (Gemeinsames Lernen, Förderschule) und Bescheiddatum, Überprüfung standardmäßig nach einem Jahr ⚑; Liste fälliger Überprüfungen (30 Tage) für Schulleitung und Förderteam |
| FA-705 | (24.11.2026) Schulbegleitungen auf der Seite „Schulbegleitung“: Sekretariat trägt Kind, Begleitperson (externe Person mit Gastkonto), Träger, Wochenstunden und Laufzeit ein; Beenden nach Rückfrage. Die Begleitperson erhält daraus die abgeleitete Rolle „Schulbegleitung“ nur für das begleitete Kind und nur in der Laufzeit (Stammdaten, Stundenplan, Vertretung, Gesundheit, Förderung lesen; keine Noten) und sieht ihren Tag: Stunden mit Vertretungen und Nachteilsausgleich |
| offen | Praktika (FA-706), Erinnerung an den nächsten Kinderschutzschritt, Ausfall der Schulbegleitung in der Vertretungsplanung, Berücksichtigung des Förderbedarfs in Statistik und Zeugnis |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-701 | Förderpläne mit Zielen, Maßnahmen, Verantwortlichen, Evaluationsdatum, Versionen und Beteiligung der Eltern | Muss | 2 |
| FA-702 | Sonderpädagogischer Förderbedarf mit Förderschwerpunkt, Verfahrensstand und Gültigkeit (Landesprofil ⚑ prüfen) | Muss | 3 |
| FA-703 | Vertraulichkeitsstufen für pädagogische Notizen: privat, Klassenteam, Förderteam, Schulleitung; Schulsozialarbeit standardmäßig nur für die Fachkraft | Muss | 2 |
| FA-704 | Kinderschutzvorgang mit vorgegebenem Ablauf, strengster Vertraulichkeit und eigenem Protokoll | Soll | 3 |
| FA-705 | Schulbegleitungen als Personen mit eigener, eng begrenzter Sicht auf die begleitete Person | Soll | 3 |
| FA-706 | Praktika und Berufsorientierung: Betriebe, Plätze, Verträge, Betreuungsbesuche, Bescheinigungen | Kann | 3 |
