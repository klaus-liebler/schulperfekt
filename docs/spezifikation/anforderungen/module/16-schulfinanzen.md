# Modul 16 – Schulfinanzen

Modul 16 der [Anforderungen](../README.md). Anwendungsfälle (UC-16nn) und funktionale Anforderungen (FA-16nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-1601 | Elternbeitrag anfordern (Fahrt, Kopiergeld, Arbeitsheft), Zahlungseingang zuordnen | Klassenleitung / Sekretariat | Erinnerung an Säumige | 3 |
| UC-1602 | Klassenkasse und Fahrtenkonto führen und abrechnen | Klassenleitung | Abrechnung an Eltern veröffentlichen | 3 |
| UC-1603 | Zuschüsse berücksichtigen (Bildung und Teilhabe, Förderverein) ⚑ prüfen | Sekretariat | Antrag/Nachweis vorbereiten | 3 |
| UC-1604 | Schulbudget des Trägers verwalten (Fachschaftsbudgets, Bestellungen, Freigaben) | Schulleitung / Fachschaft | Bestellung auslösen | 3 |
| UC-1605 | Inventar führen (Anschaffung, Standort, Aussonderung) | Sekretariat / Hausmeister | Inventarliste an Träger | 3 |
| UC-1606 | Mensa: Essensbestellung und Abmeldung bei Krankheit an den Anbieter weitergeben | System | Abrechnung prüfen | 3 |
| UC-1607 | Einsammlung anlegen („Theater: 5 €, 3 € bei Geschwisterkind an der Schule, BuT übernimmt“), Beträge je Kind automatisch berechnen und prüfen | Lehrkraft / Klassenleitung | Elternbrief mit Zahlungsaufforderung senden | 2 |
| UC-1608 | Zahlungseingang erfassen: bar (Lehrkraft quittiert in der App), Überweisung (automatische Zuordnung), online | Lehrkraft / Sekretariat | Säumige erinnern | 2 |
| UC-1609 | Einsammlung abschließen, Rest auszahlen oder erstatten (z. B. bei Ausfall), Kassenbuch abschließen | Klassenleitung | Abrechnung an Eltern veröffentlichen | 2 |
| UC-1610 | Klassenkasse bei Wechsel der Klassenleitung übergeben (Bestand, Belege, offene Posten) | Klassenleitung | Übergabe bestätigen | 3 |
| UC-1611 | Kassenprüfung (Stichprobe, Vier-Augen, Jahresabschluss) | Schulleitung / Förderverein | Prüfvermerk | 3 |
| UC-1612 | Auslage einreichen: Beleg in der Handy-App fotografieren oder hochladen, Betrag/Datum/Händler werden vorgeschlagen, Zweck und Kostenstelle (Fachbudget, Klassenkasse, Veranstaltung, Sammlung, Fahrt) wählen | Lehrkraft / Beschäftigte | zur Freigabe senden | 3 |
| UC-1613 | Auslage prüfen und freigeben (sachlich und rechnerisch, ggf. zweistufig), Erstattungsweg festlegen (Schulgirokonto, Schulträger, Förderverein, Klassenkasse) | Fachschaftsleitung / Schulleitung | Erstattung anweisen | 3 |
| UC-1614 | Erstattung erhalten und in der App bestätigen; der Vorgang ist abgeschlossen | Antragsteller/in | — | 3 |

## Umsetzungsstand (23.11.2026, Phase 3)

| Anforderung | Stand |
| --- | --- |
| FA-1606, FA-1607, UC-1607 | Seite „Finanzen“, Reiter „Einsammeln“: Aktion an eine Klasse mit Zweck, Grundbetrag, Frist; Geschwisterermäßigung „ab dem 2. Kind der Familie in dieser Aktion“ in Prozent, Befreiung je Kind (BuT/Förderverein/Härtefall) mit Betrag 0; Beträge je Kind versioniert mit Begründung. Weitere Auslegungen der Geschwisterregel und Zielgruppen Kurs/Fahrt/Jahrgang offen |
| FA-1608 | Vorschau je Kind mit Begründung vor dem Anlegen; Eltern sehen in der App (Karte „Zahlungen“) nur die eigenen Kinder, der Elternbrief nennt keine Beträge anderer Familien |
| FA-1609, UC-1608 | Starten verschickt die Zahlungsaufforderung mit Schulsiegel; Zahlungen als Ereignisse (bar mit Quittungsnummer, Überweisung, Erstattung), Status je Kind (offen, teilweise, bezahlt, befreit, Überzahlung) zur Laufzeit. Automatische Zuordnung von Überweisungen (camt.053), Online-Zahlung und Erinnerungslauf offen |
| FA-1612, UC-1609 | Abschluss nur ohne Überzahlungen; Abrechnung (Soll, Eingang, Ausgaben, Überschuss bzw. Fehlbetrag) ohne Namen als versiegeltes Dokument |
| FA-1611 (Teil) | Kassenbuch je Klasse oder Zweck: Einnahmen und Ausgaben mit Belegnummer, Bestand zur Laufzeit, keine Ausgabe über den Bestand; Ausgaben ab 50 € ⚑ zählen erst nach Bestätigung durch eine zweite Person. Kassenprüfung, Übergabe (UC-1610) offen |
| FA-1613, FA-1614 (Teil), FA-1616, FA-1617, FA-1618, UC-1612 bis UC-1614 | Auslage mit Beleg (Foto/PDF bis 10 MB), Kostenstelle als Text, Einreichungsfrist 6 Monate ⚑, Dublettenerkennung über Prüfsumme bzw. Datum/Betrag/Händler; Status eingereicht → Rückfrage/freigegeben/abgelehnt → angewiesen → Geldeingang bestätigt (nur die Person selbst), Freigabe nie durch die einreichende Person; Aufgabe für die Schulleitung; Sammelexport freigegebener Auslagen als CSV ohne Bankverbindung |
| offen | Texterkennung/KI-Vorschlag auf dem Beleg (FA-1613), Budgets und Bestellungen (FA-1603), Inventar (FA-1604), Mensa (FA-1605), Familienzahlung (FA-1610), konfigurierbarer Freigabeweg (FA-1615), Haushaltssystem des Trägers |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-1601 | Forderungen an Eltern (Fahrt, Material, Ersatz) mit Zahlungsstatus je Kind, Erinnerung und Abrechnung; Zahlung per Überweisung mit eindeutigem Verwendungszweck/GiroCode, bar mit Quittung, optional Online-Zahlung | Soll | 2 |
| FA-1602 | Klassen- und Fahrtenkassen mit Belegen und Abrechnung an Eltern | Soll | 3 |
| FA-1603 | Budgets je Kostenstelle (Fachschaft), Bestellungen mit Freigabe, Übergabe an das Haushaltssystem des Trägers (CSV/Mock) | Kann | 3 |
| FA-1604 | Inventar mit Inventarnummer, Standort (Raum), Zustand, Aussonderung | Kann | 3 |
| FA-1605 | Mensa-Schnittstelle: Abmeldungen aus Krankmeldung/Fahrt automatisch | Kann | 3 |
| FA-1606 | **Einsammlungsaktion** an eine Zielgruppe (Klasse, Kurs, Fahrt-Teilnehmende, Jahrgang) mit Zweck, Frist, Zahlwegen und Verwendung | Muss | 2 |
| FA-1607 | **Preisregeln** je Aktion, kombinierbar und in fester Reihenfolge: Grundbetrag; Geschwisterermäßigung mit wählbarer Auslegung („jedes Kind mit Geschwisterkind an der Schule“, „ab dem 2. Kind der Familie in dieser Aktion“, „ab dem 2. Kind an der Schule“); Befreiung/Übernahme durch BuT, Förderverein oder Härtefall; manuelle Ausnahme mit Grund | Muss | 2 |
| FA-1608 | Beträge je Kind werden vor dem Versand als Vorschau mit Begründung gezeigt (FA-215); Familienangaben werden nie an die Klasse oder andere Eltern sichtbar | Muss | 2 |
| FA-1609 | Zahlungsaufforderung als Elternbrief mit Bestätigungsregel; Zahlungsstatus je Kind (offen, teilweise, bezahlt, befreit, erstattet), Erinnerungen, Barzahlung mit Quittung in der App | Muss | 2 |
| FA-1610 | Familienzahlung: eine Überweisung für mehrere Kinder/Aktionen wird automatisch aufgeteilt (Kontoauszug camt.053 oder Online-Zahlung) | Soll | 3 |
| FA-1611 | **Kassenbuch** für Klassenkasse, Fahrtenkasse und Veranstaltungskasse: Einnahmen/Ausgaben mit Beleg, laufender Bestand, Zuordnung zu Aktionen, Vier-Augen-Freigabe von Ausgaben ab Grenzbetrag, Kassenprüfung, Übergabe bei Wechsel der Verantwortung | Muss | 2 |
| FA-1612 | Abschluss einer Aktion: Überschuss erstatten/umbuchen, Fehlbetrag ausweisen, Abrechnung für Eltern veröffentlichen | Muss | 2 |
| FA-1613 | **Auslagenabrechnung** in der Handy-App: Beleg fotografieren (mehrere Seiten, Zuschneiden) oder hochladen (PDF, E-Rechnung); Betrag, Datum, Händler und Steuersatz werden per Texterkennung/KI vorgeschlagen und von der Person bestätigt (FA-2204) | Soll | 3 |
| FA-1614 | Zuordnung zu Kostenstelle, Budget, Kassenbuch, Veranstaltung, Sammlung oder Fahrt; Budgetanzeige vor dem Einreichen („noch 120 € im Fachbudget Physik“) | Soll | 3 |
| FA-1615 | Freigabeweg konfigurierbar (z. B. Fachschaftsleitung, dann Schulleitung ab Grenzbetrag), Rückfragen am Vorgang, Ablehnung mit Grund | Soll | 3 |
| FA-1616 | Status je Auslage für die einreichende Person: eingereicht, Rückfrage, freigegeben, angewiesen, erstattet; **Bestätigung des Geldeingangs** durch die Person schließt den Vorgang; ohne Bestätigung Erinnerung nach Frist | Soll | 3 |
| FA-1617 | Prüfungen: Dublettenerkennung (gleicher Beleg zweimal), Einreichungsfrist, Pflichtangaben; Belege revisionssicher archiviert mit Prüfsumme und Aufbewahrungsfrist (FA-2103, Vorgaben des Trägers ⚑ prüfen) | Soll | 3 |
| FA-1618 | Sammelexport freigegebener Auslagen für den Schulträger bzw. die Kasse (CSV/PDF-Sammelbeleg, später Schnittstelle Haushaltssystem); Bankverbindung der Person nur für die Erstattung, getrennt gespeichert | Soll | 3 |
