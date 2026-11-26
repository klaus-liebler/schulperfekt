# Migrationsskripte

SchulPerfekt hat (noch) keine EF-Migrationen. Das Schema einer Datenbank wird über einen **Prüfwert** erkannt (SHA-256 über das
Erzeugungsskript des Modells, Tabelle `Schemaversion`). Weicht der Prüfwert ab, bricht der Start mit „passt nicht zum Modell“ ab.

Soll eine Datenbank mit echten Daten erhalten bleiben, legt man hier ein Skript ab:

    <ist>_<soll>.sql      z. B. 3f2a9c1d0b7e4a55_9d0c11ab22e3f400.sql

- `<ist>`: Prüfwert der vorhandenen Datenbank (`SELECT "Pruefwert" FROM "Schemaversion"`).
- `<soll>`: Prüfwert der neuen Version (`dotnet SchulPerfekt.Web.dll --datenbankstand` zeigt beide).
- Der Start spielt das Skript in **einer Transaktion** ein und setzt danach den Prüfwert auf `<soll>`.
- `ausrollen.sh` meldet vorab „Migrierbar“ und sichert die Datenbank vorher wie bei jedem Update.

Solange nur Testdaten existieren, gilt die Projektregel: kein Migrationscode, stattdessen Neuaufbau (`deploy.ps1 -DbNeu`).
