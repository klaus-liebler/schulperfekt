# Querschnittsanforderungen

## Zeitliche Gültigkeit und Nachvollziehbarkeit

- **Trockenlauf als allgemeines Muster:** Jeder Massenvorgang (Schuljahreswechsel, Importe, Stundenplanübernahme, Massenbriefe, Einsammlungen an viele Familien, Löschläufe) lässt sich zuerst als Trockenlauf ohne Wirkung nach außen ausführen, mit Bericht, Kontrolle und anschließendem Scharfschalten.

- Stammdaten, Rollen, Merkmale, Zuordnungen und Pläne sind **bitemporal** (gültig ab/bis und erfasst am). Änderung ab Datum und Korrektur sind getrennte Vorgänge mit Grund. Die Datenhistorie zeigt alles (aus VhsPerfekt übernommen).
- Stunden- und Vertretungsplan sind **versionierte Planstände**; jede tatsächlich gehaltene Stunde verweist auf den Planstand, aus dem sie entstand.
- Protokoll jedes schreibenden Vorgangs (wer, wann, was, warum), personenbezogene Daten im Systemlog nur pseudonymisiert.

## Bedienung

- Mobil zuerst für Lehrkräfte, Eltern, Schüler/innen und Hausmeister; Verwaltungsoberfläche für große Bildschirme.
- **Gesperrte Aktionen erklären** („Bitte zuerst Klasse zuordnen“) statt grauer Knöpfe ohne Grund.
- **Folgeschritte anbieten** nach jeder Aktion, Hauptschritt hervorgehoben.
- **Zurück zur gefilterten Liste**, Filter in der URL, zuletzt geöffnete Zeile markiert.
- Geführte Touren, Übungsumgebung, „Was als Nächstes?“ und alle weiteren Bedienhilfen: siehe Modul 32 (aus VhsPerfekt übernommen und erweitert).
- Häufige Vorgänge in höchstens drei Schritten (Krankmeldung, Anwesenheit, Mangelmeldung, Vertretung freigeben).

## Mehrsprachigkeit und Teilhabe

- Oberfläche des Eltern- und Schülerportals mindestens Deutsch, Englisch, Türkisch, Arabisch, Ukrainisch, Russisch, Polnisch (erweiterbar); Rechts-nach-links-Layout.
- Einfache Sprache als Option für Mitteilungen.
- Barrierefreiheit nach BITV 2.0 / WCAG 2.2 AA.

## Datenschutz und Informationssicherheit

- Datenschutz durch Technik: Datenminimierung je Rolle, Zweckbindung je Datenkategorie, Löschfristen als Regeln, Verarbeitungsverzeichnis aus der Konfiguration erzeugbar.
- Besondere Kategorien (Gesundheit, Förderbedarf, Religion, Kinderschutz) mit Feldverschlüsselung und Zugriffsprotokoll.
- Betroffenenrechte: Auskunft (Art. 15) als Export, Berichtigung über Korrekturvorgang, Löschung/Anonymisierung nach Frist.
- Rechtsgrundlage Pilot NRW: SchulG NRW § 120 ff. und VO-DV I/II (zulässige Daten, Fristen, private Endgeräte ⚑ prüfen); BW: Schulgesetz BW, Landesdatenschutzgesetz und Verwaltungsvorschrift zum Datenschutz an öffentlichen Schulen ⚑ prüfen.

## Landesprofile

- Alles Länderspezifische (Schlüsseltabellen, Stundentafeln, Zeugnisformulare, Versetzungs- und Prüfungsregeln, Statistikformate, Fristen) liegt in einem versionierten **Landesprofil** (Daten + Regeln), nicht im Kern. Ausnahme: Ferien kommen aus der amtlichen Kalenderdatei (FA-328), Feiertage werden für das Bundesland des Profils berechnet.
- Pilot NRW (Grundschule im fiktiven Ort Lindenbrück); Baden-Württemberg als zweites Profil vorbereitet; weitere Länder durch die Community pflegbar.

## Offline und Robustheit

- Klassenbuch, Notfallmappe, Lagebild-Grunddaten und Stundenplan funktionieren offline bzw. bei schlechtem Netz.
- Echtzeitaktualisierung (WebSocket/SSE) für Vertretungsplan und Lagebild.
