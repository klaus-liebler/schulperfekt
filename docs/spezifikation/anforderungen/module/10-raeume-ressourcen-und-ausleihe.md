# Modul 10 – Räume, Ressourcen und Ausleihe

Modul 10 der [Anforderungen](../README.md). Anwendungsfälle (UC-10nn) und funktionale Anforderungen (FA-10nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-1001 | Raum oder Gerät buchen (Fachraum, Turnhalle, Tablet-Koffer) mit Konflikt- und Rechteprüfung | Lehrkraft | Buchung im Stundenplan anzeigen | 3 |
| UC-1002 | Raumbelegung je Raum, Tag und Woche ansehen, freie Räume finden („Raum mit Beamer, 30 Plätze, jetzt“) | alle | buchen | 1 |
| UC-1003 | Schulbücher ausgeben und zurücknehmen per QR-Scan, Eigenanteil/Lernmittelfreiheit ⚑ prüfen | Bibliothek / Lehrkraft | Mahnung bei fehlender Rückgabe | 3 |
| UC-1004 | Tablets und Leihgeräte Schüler/innen zuordnen (mit MDM-Abgleich) | Systemverwaltung | Nutzungsvereinbarung einholen | 4 |
| UC-1005 | Sammlung (Technik, Physik, Chemie, Biologie, Musik, Sport) inventarisieren: Geräte, Maschinen, Modelle, Verbrauchsmaterial, Gefahrstoffe, Standort bis zum Schrankfach | Sammlungsleitung | Prüf- und Wartungsfristen setzen | 3 |
| UC-1006 | Material- und Ausstattungsverantwortung je Fach und Sammlung zuweisen (Sammlungsleitung, Stellvertretung, Gefahrstoffbeauftragte/r, Strahlenschutzbeauftragte/r ⚑ prüfen) und bei Wechsel mit Übergabeprotokoll übergeben | Schulleitung / Fachschaft | Übergabe bestätigen | 3 |
| UC-1007 | Wartung, Prüfung und Unterweisung für Maschinen und Geräte erinnern lassen (z. B. Drehmaschine, Ständerbohrmaschine, Kreissäge, Brennofen, Abzug, Elektrogeräte); Erledigung mit Nachweis dokumentieren | Sammlungsleitung | nächste Fälligkeit planen | 3 |
| UC-1008 | Defekt an Gerät oder Maschine melden: Gerät wird gesperrt (keine Buchung, Warnhinweis im Unterricht), Reparatur intern oder über Fachfirma/Träger, Freigabe nach Reparatur | Lehrkraft / Sammlungsleitung | Reparaturauftrag verfolgen | 3 |
| UC-1009 | Material für eine Unterrichtsstunde (Versuch) reservieren und bereitstellen lassen; Verbrauch buchen | Fachlehrkraft | Nachbestellung bei Mindestbestand | 3 |
| UC-1010 | Verbrauchsmaterial nachbestellen (Mindestbestand unterschritten) über Fachbudget mit Freigabe | Sammlungsleitung | Wareneingang buchen | 3 |
| UC-1011 | Schüler/innen für Maschinen freigeben nach Unterweisung („Maschinenschein“) und Freigabe vor Nutzung prüfen | Fachlehrkraft Technik | Unterweisung wiederholen nach Frist | 3 |

## Umsetzungsstand (23.11.2026, Phase 3)

| Anforderung | Stand |
| --- | --- |
| FA-1001, FA-1002, UC-1002 | Seite „Räume und Buchung“: Belegung je Tag aus Stundenplan, Vertretung und Buchungen; freie Räume nach Stunden, Plätzen und Merkmal; Räume mit Mangel „sofort“ gesperrt |
| FA-1003, UC-1001 | Buchung von Räumen und Ressourcen (Tablet-Koffer, Dokumentenkamera) mit Konfliktprüfung gegen Plan, Buchungen und Sperre, bis 8 Wochen im Voraus, Storno durch Buchende bzw. Verwaltung |
| FA-1004, UC-1003 | Seite „Ausleihe“: Titel mit Exemplaren und Codes (Etiketten), Ausgabe und Rückgabe per Code, Schulbücher bis Schuljahresende, Zustand bei Rückgabe mit Hinweis auf Ersatzforderung, wöchentliche Mahnung als Aufgabe der Klassenleitung |
| FA-1008 (Teil) | Prüffristen über Anlagen (siehe Modul 11) |
| offen | Sammlungen mit Verantwortlichen, Gefahrstoffen und Übergabe (FA-1006, FA-1007, FA-1012, FA-1013), Reparatur mit Sperre der Buchung je Gerät (FA-1009), Material- und Versuchsreservierung (FA-1010), Maschinenschein (FA-1011), Raum-QR-Code (FA-1005), Eigenanteil und Lernmittelfreiheit ⚑ |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-1001 | Räume mit Merkmalen (Plätze, Ausstattung, Barrierefreiheit, Fachraum) und Belegung aus Stundenplan, Vertretung und Buchungen | Muss | 1 |
| FA-1002 | Freie-Raum-Suche nach Merkmalen und Zeit | Muss | 1 |
| FA-1003 | Buchbare Ressourcen (Geräte, Koffer, Hallen) mit Regeln (wer, wie lange im Voraus, Freigabe) | Soll | 3 |
| FA-1004 | Ausleihe per QR-/Barcode (Schulbücher, Medien, Geräte) mit Rückgabefristen, Mahnung und Ersatzforderung | Soll | 3 |
| FA-1005 | Raum-QR-Code: Raumplan, Mangelmeldung, Check-in im Notfall | Soll | 2 |
| FA-1006 | **Sammlungen** je Fach als eigener Bereich mit Verantwortlichen (zeitlich gültige Rollen), Standorten (Raum, Schrank, Fach), Inventar (FA-1604, keine Kopie) und Rechten: Sammlungsleitung verwaltet, Fachlehrkräfte sehen und reservieren, andere nur nach Freigabe | Soll | 3 |
| FA-1007 | Objektarten: Gerät, Maschine, Modell/Präparat, Medien, Verbrauchsmaterial (Menge, Einheit, Mindestbestand), Gefahrstoff (Menge, Gefahrenkennzeichnung, Betriebsanweisung, Sicherheitsdatenblatt, Ablaufdatum, Entsorgung; Gefahrstoffverzeichnis nach Landes-/Unfallkassenvorgaben ⚑ prüfen) | Soll | 3 |
| FA-1008 | **Wartung und Prüfung**: je Objekt beliebig viele Fristen (z. B. jährliche Elektroprüfung, Herstellerwartung, Sichtprüfung vor Schuljahresbeginn, Abzugsmessung) mit Erinnerung an die Verantwortlichen, Eskalation an die Schulleitung, Prüfprotokoll und Foto; überfällige Prüfung sperrt die Nutzung, wenn so konfiguriert | Muss | 3 |
| FA-1009 | **Reparatur**: Defektmeldung sperrt das Objekt sofort (Buchung, Reservierung, Warnhinweis in der Stunde), Reparatur intern, über Fachfirma oder Schulträger (Ticket wie FA-1101), Kosten und Belege, Freigabe nach Reparatur durch Verantwortliche | Muss | 3 |
| FA-1010 | Material- und Versuchsreservierung für Stunden aus dem Stundenplan, Bereitstellungsliste, Verbrauchsbuchung; Mindestbestand löst Nachbestellvorschlag über das Fachbudget aus (FA-1603) | Soll | 3 |
| FA-1011 | Unterweisungen und Freigaben: Lehrkräfte (z. B. für Maschinen, Gefahrstoffe, Strahlenschutz) und Schüler/innen (Maschinenschein je Maschine) mit Gültigkeit; Nutzung einer Maschine zeigt fehlende Freigaben an | Soll | 3 |
| FA-1012 | Übergabe einer Sammlung bei Wechsel der Verantwortung: Bestandsliste, offene Fristen, Mängel, Gefahrstoffe; Übernahme bestätigt die neue verantwortliche Person | Soll | 3 |
| FA-1013 | Jahresübersicht je Sammlung (Fristen, Defekte, Ausgaben, Verbrauch) für Fachkonferenz und Schulträger | Kann | 3 |
