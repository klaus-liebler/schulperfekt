# Modul 17 – Statistik, Berichte und Dashboards ★

Modul 17 der [Anforderungen](../README.md). Anwendungsfälle (UC-17nn) und funktionale Anforderungen (FA-17nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-1701 | Amtliche Schulstatistik zum Stichtag vorbereiten, Plausibilität prüfen, exportieren (NRW: über SchILD-NRW bzw. ASDPC ⚑ prüfen; BW: über ASV-BW ⚑ prüfen) | Sekretariat / Schulleitung | Fehlerliste abarbeiten | 2 |
| UC-1702 | Unterrichtsausfall je Monat/Halbjahr auswerten (Grund und Ergebnis jeder ausgefallenen Stunde) | Schulleitung | an Schulaufsicht melden | 2 |
| UC-1703 | Unterrichtsversorgung Soll/Ist je Fach, Klasse und Lehrkraft | Schulleitung | Bedarf an Träger/Aufsicht melden | 3 |
| UC-1704 | Dashboard morgens: Abwesenheiten, offene Vertretungen, fehlende Klassenbucheinträge, Fristen | Schulleitung / Sekretariat | Detail öffnen | 1 |
| UC-1705 | Freie Auswertung mit Filter und Excel-Export (protokolliert) | Schulleitung / Sekretariat | Auswertung als Vorlage speichern | 2 |
| UC-1706 | Plausibilität laufend prüfen (Lehrkraft über Deputat, Klasse ohne Pflichtfach, fehlende Pflichtangaben) | System | Aufgabe für Zuständige anlegen | 2 |

## Umsetzungsstand (23.11.2026, Fahrplan I9)

| Anforderung | Stand |
| --- | --- |
| FA-1701 (Teil), FA-1707 | Seite „Statistik“: Kontrollzahlen zum Stichtag je Jahrgang (Geschlecht, nicht deutsche Staatsangehörigkeit, Ganztag), zur Laufzeit aus versionierten Merkmalen berechnet; Plausibilitätsbefunde (ohne Klasse, Geschlecht ohne Angabe, Staatsangehörigkeit fehlt, Masernschutz, Alter und Jahrgang) mit Sprung zur Korrektur; CSV der Zahlen, Export protokolliert. Die amtliche Meldung selbst geht in NRW über SchILD-NRW ⚑ prüfen |
| FA-1704, UC-1704 | Startseite „Guten Morgen“: Kennzahlen des Tages für Schulleitung und Sekretariat (Kinder erwartet laut Meldungen ohne Gründe, fehlende Lehrkräfte mit offenen bzw. schon vorgeschlagenen Vertretungsstunden, Ausfall laut Tagesplan mit Prüfung der Regel „bis Jahrgang n kein Ausfall“, Rücklauf des jüngsten Elternbriefs mit Rückmeldepflicht), „Was als Nächstes?“, „Heute schon automatisch erledigt“ (Automatik-Vorgänge nach Regel mit Uhrzeit, Link zum Protokoll), „Heute im Haus“ (laufende Notfalllage oder Übung, genehmigte Veranstaltungen, Sprechtag, Wahlen, Raumbuchungen mit Zweck, Ganztag mit Abholänderungen), „Aufmerksamkeit für einzelne Kinder“ (ab 5 gemeldeten Fehltagen in 6 Wochen ⚑ Schulregel; Förderplan in den nächsten 7 Tagen zur Überprüfung; Förderziel in den letzten 14 Tagen erreicht; nur Schulleitung und eigene Klassenleitung, ohne Gründe und Inhalte) und „Stimmung in der Schule“ (Modul 24: Anteil „gut“ nur aus Klassen ab k = 5 Antworten, Zahl neuer Kummerkasten-Meldungen ohne Inhalt; nur Schulleitung und Beratungsteam). Gestaltung wie im Mock (Kopf mit Symbol und Knöpfen, Kennzahlen mit Zusatzzeile und farbiger Oberkante bei Handlungsbedarf, Zeitachse). Alles beim Öffnen berechnet; Kacheln ohne Datenquelle entfallen statt Fake-Zahlen; die Demoschule erzeugt ihren Alltag an jedem Unterrichtstag über die echten Dienste (`Startdaten:Alltag`). Andere Rollen sehen Gruß, „Was als Nächstes?“ und „Heute im Haus“ |
| FA-1708 bis FA-1712 | **SmartStatistics** (FK-13, Seite „SmartStatistics“): semantischer Katalog im Code (8 Kennzahlen: Schülerzahl, Fehltage, Krankheitstage, Ausfall, Vertretung, Ganztag, Unfälle, Notendurchschnitt; 8 Dimensionen; Zweck und Datenkategorie je Kennzahl), deklarative Beschreibung (Kennzahl, bis 3 Dimensionen, Filter, Zeitraum, Darstellung), reiner Prüfer mit erklärten Ablehnungen; schulweites Leserecht der Person nötig (Rollen mit Bereich Schule); Mindestzellgröße k = 5 bzw. 10 bei besonderen Daten als Landesprofil-Regeln (`Statistik.Mindestzellgroesse`, `…Besondere`, Schule darf nur verschärfen) mit komplementärer Unterdrückung und versteckter Summe; Differenzschutz über die Grundgesamtheiten der Läufe der letzten 90 Tage (Pseudonyme je Schule, Teilmenge mit weniger als k Unterschied → abgelehnt und protokolliert); Probelauf gegen die Übungsschule; Ergebnis als Tabelle mit Balken und CSV; gespeicherte Statistiken (normalisiert, geteilt, Kachel) werden bei jedem Lauf neu geprüft; Live-Trigger (Nachführen oder Aufgabe an eine Rolle ab Schwellwert, höchstens eine je Tag, nur sichtbare Summen) erst nach Freigabe durch die Schulleitung, abschaltbar, jeder Lauf im Protokoll. Offen: Startseiten-Kachel, Auswertung je eigener Klasse, Export mit Siegel |
| FA-1702 | Unterrichtsausfall je Monat aus Tagesplan und Vertretungsmaßnahmen: geplant, vertreten (Vertretung, Betreuung, Zusammenlegung, eigenverantwortliches Arbeiten ⚑ Zählweise prüfen), entfallen, verlegt, Ausfallquote |
| offen | Export im amtlichen Format (XSchule ⚑), Unterrichtsversorgung Soll/Ist (FA-1703), freie Auswertungen (FA-1705), laufende Plausibilitätsaufgaben (FA-1706) |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-1701 | Amtliche Statistik zum Stichtag: Datensatz nach Landesprofil, Plausibilitätsprüfung mit verständlichen Meldungen und Sprung zur Korrektur, Export im amtlichen Format (NRW über SchILD-NRW, BW über ASV-BW; XSchule, wo verfügbar ⚑ prüfen) | Muss | 2 |
| FA-1702 | Unterrichtsausfallstatistik: jede geplante Stunde hat Ergebnis und Grund (Schlüssel des Landesprofils) aus Vertretungsplanung; Monats-/Halbjahresbericht | Muss | 2 |
| FA-1703 | Unterrichtsversorgung Soll/Ist (Stundentafel vs. Plan vs. tatsächlich erteilt) | Soll | 3 |
| FA-1704 | Startseiten-Dashboards je Rolle mit Zählern und direkten Folgeschritten | Muss | 1 |
| FA-1705 | Freie Auswertungen mit Filter, gespeicherten Vorlagen, Excel/CSV-Export; Exporte personenbezogener Daten protokolliert | Muss | 2 |
| FA-1706 | Laufende Plausibilitätsregeln als Aufgaben, nicht erst zum Stichtag | Soll | 2 |
| FA-1707 | Statistik rechnet zur Laufzeit aus versionierten Merkmalen (Stand zum Stichtag), keine Kopien | Muss | 2 |
| FA-1708 | **SmartStatistics:** semantischer Katalog aus Kennzahlen, Dimensionen, Filtern und Zeiträumen (versioniert, ohne Tabellen) als einzige Grundlage für Auswertungen (FK-13) | Soll | 3 |
| FA-1709 | Deklarative Statistik-Beschreibung (Datenstruktur, kein SQL/Code) mit deterministischem Prüfer: Rechte der Person und Mandantentrennung, Mindestzellgröße k aus dem Landesprofil (5, bei Gesundheits- und Förderdaten 10) mit komplementärer Unterdrückung, keine Einzelpersonen, Zweckbindung besonderer Kategorien, Ablehnung überlappender Abfragen, die zusammen auf weniger als k Kinder schließen lassen | Soll | 3 |
| FA-1710 | Ausführung nur im Server; Ergebnis als Bericht, Diagramm, Startseiten-Kachel oder Export mit Schulsiegel direkt an die Person; gespeicherte Statistiken werden bei jedem Lauf neu geprüft | Soll | 3 |
| FA-1711 | Live-Trigger-Abos auf Domänenereignisse: Statistik nachführen oder Schwellwert → Aufgabe/Hinweis; erst nach Freigabe durch einen Menschen, jede Ausführung protokolliert, abschaltbar | Kann | 3 |
| FA-1712 | Auswertungsbaukasten (Formular über denselben Katalog) funktioniert ohne KI | Soll | 3 |
