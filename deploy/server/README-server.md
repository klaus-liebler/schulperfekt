# SchulPerfekt auf einem Server bereitstellen (Runbook)

Fahrplan I6. Ziel: ein Testsystem (später Pilot) auf einem Linux-Server mit Docker, nginx mit TLS davor, nächtlicher Sicherung mit
Rücksicherungsprobe. Vorgehen wie `deploy/server` in VibeVHS: **jeder Schritt, der root braucht, ist ein eigenes Skript in `schritte/`**,
idempotent, mit Sicherung vorher (`/root/schulperfekt-sicherung/<Zeit>-<Schritt>`), Prüfung danach und Rückweg.

> **Jeder Schritt auf einem Server nur nach Klaus' Go** (fahrplan.md). Bei jedem Schritt eine zweite SSH-Sitzung offen lassen.

| | |
|---|---|
| Server | Ubuntu 24.04 LTS oder neuer, x86_64, 2 vCPU, 4 GB RAM, 40 GB Platte (Pilot: eine Grundschule) |
| Ports | 443 (nginx, TLS), 80 (nur Umleitung), 22 (SSH, möglichst nur aus dem Verwaltungsnetz) |
| Anwendung | Container `schulperfekt:<version>` auf `127.0.0.1:5300`, PostgreSQL 17 als Container ohne veröffentlichten Port |
| Konfiguration | `/opt/schulperfekt/.env` (0600, nie im Repository), Vorlage [`schulperfekt.env.beispiel`](schulperfekt.env.beispiel) |
| Sicherungen | `/var/backups/schulperfekt` (0700), nachts 2:30 Uhr mit Rücksicherungsprobe |

**Reihenfolge:** Kit hochladen → 01 → 02 → Ausrollen → 03 → 04 → 05. Alle Befehle aus Windows-PowerShell auf dem Entwicklungsrechner.

## Kit hochladen

```powershell
.\deploy\server\deploy.ps1 -Ziel admin@schulperfekt.example.org -NurKit
```

Danach startet jeder Schritt so (sudo fragt nach dem Passwort):

```powershell
ssh -t admin@schulperfekt.example.org "sudo bash /tmp/schulperfekt-kit/schritte/<schritt>.sh"
```

## 01 · Pakete

`sudo bash /tmp/schulperfekt-kit/schritte/01-docker.sh` – Docker Engine mit Compose-Plugin, nginx, ufw, curl, openssl aus den
Ubuntu-Paketquellen. **Prüfen:** Ausgabe zeigt die Versionen. **Rückweg:** nicht nötig (nichts umgeschaltet).

## 02 · Einrichten

`sudo bash /tmp/schulperfekt-kit/schritte/02-einrichten.sh https://schulperfekt.example.org/`

- legt `/opt/schulperfekt/compose.yml` und `/opt/schulperfekt/.env` an; Datenbankpasswort und Feldschlüssel sind Zufallswerte (`openssl rand`).
- Eine vorhandene `.env` bleibt unverändert – sonst passten Datenbank und verschlüsselte Felder nicht mehr zusammen.
- **Wichtig:** den Feldschlüssel (`SCHULPERFEKT_SCHLUESSEL`) zusätzlich im Passwortsafe verwahren. Ohne ihn sind verschlüsselte Felder
  einer Rücksicherung nicht lesbar.
- Testsystem: `TESTANMELDUNG=true` und `DEMOSCHULE=true` in der `.env`; für den Echtbetrieb beide `false`.

**Prüfen:** „compose.yml und .env passen zusammen“. **Rückweg:** vor dem ersten Ausrollen `/opt/schulperfekt` löschen.

## Ausrollen

```powershell
.\deploy\server\deploy.ps1 -Ziel admin@schulperfekt.example.org
```

1. baut lokal das Abbild `schulperfekt:<Datum>-<Commit>` (`deploy/Dockerfile`) und speichert es als Archiv,
2. lädt Kit und Abbild hoch und ruft `schritte/ausrollen.sh` auf:
   Abbild laden → laufende Version als `schulperfekt:vorher` merken → **Datenbankstand prüfen** → **Datenbank sichern**
   (`werkzeuge/sicherung.sh --vor-update`) → neue Version starten → **Start beobachten** (bis 3 Minuten, Erststart 7 Minuten).
3. Scheitert der Start, läuft automatisch wieder die vorige; die Ausgabe nennt den Grund und zeigt die letzten Zeilen des Anwendungsprotokolls.

**Datenbankstand prüfen (24.11.2026, gleiches Muster wie VibeVHS):** Bevor die laufende Version angehalten wird, startet das Skript
das NEUE Abbild einmal mit `--datenbankstand` (`docker compose run --rm --no-deps app --datenbankstand`). Es ändert nichts und meldet
eine Zeile `DATENBANKSTAND|haupt|<Datenbank>|<Stand>|<ist>|<soll>|<Hinweis>` (Prüfwerte des Schemas) mit Exitcode 0, 3 oder 5:

| Stand | Bedeutung | Ausrollen |
| --- | --- | --- |
| `Neu` | Datenbank fehlt oder ist leer | weiter; Start legt Schema und ggf. Demodaten an (längere Wartezeit) |
| `Aktuell` | Schema passt | weiter |
| `Migrierbar` | Schema weicht ab, `Migrationen/<ist>_<soll>.sql` liegt im Abbild | weiter; Sicherung vorher, der Start spielt das Skript in einer Transaktion ein |
| `Veraltet` (3) | Schema weicht ab, kein Skript | **Abbruch, bevor etwas angehalten wird** – mit `-DbNeu` stattdessen Neuaufbau |
| `KeineVerbindung` (5) | Datenbank nicht erreichbar | Abbruch, nichts geändert |

Migrationsskripte: `src/SchulPerfekt.Infrastructure/Persistenz/Migrationen/LIESMICH.md`. Solange nur Testdaten existieren: keine
Skripte, sondern `-DbNeu` (sichert die Datenbank, leert sie und lässt sie aus Start- und Demodaten neu aufbauen; scheitert auch das,
wird die Sicherung zurückgespielt).

**Start beobachten:** Statt nur auf `/gesund` zu warten, prüft `gesund` in `schritte/gemeinsam.sh` jede Sekunde den Container
(beendet, Exitcode, Neustarts durch `restart: unless-stopped`) und alle drei Sekunden das Log seit dem Start:

- Fehlermeldungen (`LOG_FATAL`: „passt nicht zum Modell“, „Unhandled exception“, „Failed to connect to“, „password authentication
  failed“, „address already in use“, Meldungen der Stufe `FTL` …) beenden das Warten sofort mit Grund – kein minutenlanges Warten
  auf einen Prozess, der längst tot ist.
- Meilensteine (`LOG_MEILENSTEIN`: Migration eingespielt, Demodaten angelegt, „Now listening on“) erscheinen beim Warten als Fortschritt.

**Rückweg von Hand:** `sudo bash /tmp/schulperfekt-kit/schritte/ausrollen.sh --zurueck`

## 03 · nginx mit TLS und Gerätezertifikaten

`sudo bash /tmp/schulperfekt-kit/schritte/03-nginx.sh schulperfekt.example.org /pfad/fullchain.pem /pfad/privkey.pem`

- prüft das Zertifikat (gilt für den Hostnamen, mindestens 7 Tage gültig, Schlüssel passt) und legt es nach `/etc/ssl/schulperfekt`.
- Konfiguration aus [`nginx/schulperfekt.conf`](nginx/schulperfekt.conf): TLS 1.2/1.3, HSTS, WebSockets (Blazor, SignalR), lange
  Leseschranke für den Geräteabgleich.
- **Gerätezertifikate (mTLS):** holt die Schul-CAs aus der laufenden Anwendung (`/geraet/ca`) und aktiviert `ssl_verify_client optional`.
  Browser ohne Zertifikat funktionieren weiter; Geräte legen ihr Zertifikat vor, nginx reicht es nur für `/geraet/` als
  `X-Client-Zertifikat` weiter, die Anwendung prüft, dass Token und Zertifikat zum selben Gerät gehören. Läuft die Anwendung noch nicht,
  bleibt mTLS aus – dann Schritt 03 nach dem Ausrollen wiederholen. Neue Schule auf dem Server: Schritt 03 wiederholen (neue CA).
- Erst wenn alle Geräte ein Zertifikat vorlegen: `GERAETE_ZERTIFIKAT_PFLICHT=true` in der `.env` und erneut ausrollen.

**Prüfen:** `https://schulperfekt.example.org/` zeigt die Anmeldung; `http://…` leitet um. **Rückweg:** `03-zurueck.sh` (Site aus nginx).

## 04 · Nächtliche Sicherung mit Rücksicherungsprobe (NFA-12)

`sudo bash /tmp/schulperfekt-kit/schritte/04-sicherung.sh`

- `werkzeuge/sicherung.sh`: `pg_dump -Fc` im Datenbank-Container nach `/var/backups/schulperfekt`, Prüfsumme daneben; behält 14 Nachtstände,
  8 Wochenstände (sonntags) und Stände vor Updates 30 Tage.
- `werkzeuge/rueckprobe.sh`: spielt die neueste Sicherung in eine Probe-Datenbank im selben Container zurück, vergleicht Prüfsumme,
  Tabellen laut Inhaltsverzeichnis, Schemaversion und Personen, löscht die Probe wieder. Die laufende Datenbank bleibt unberührt.
- Beide tragen ihr Ergebnis in die Tabelle `Sicherungslauf` ein; die Seite **Betriebsstand** zeigt es. Mit `Betrieb__SicherungUeberwachen=true`
  bekommt die Systemverwaltung eine Aufgabe, wenn länger als 26 Stunden keine geprüfte Sicherung vorliegt.
- systemd-Timer `schulperfekt-sicherung.timer` um 2:30 Uhr.

**Prüfen:** `sudo systemctl start schulperfekt-sicherung && journalctl -u schulperfekt-sicherung -n 20`. **Rückweg:** `04-zurueck.sh`
(Timer aus, Sicherungen bleiben).

**Wiederherstellen (Notfall, nach Rücksprache):** `sudo bash /opt/schulperfekt/werkzeuge/wiederherstellen.sh /var/backups/schulperfekt/<datei>.dump`
– sichert den aktuellen Stand zusätzlich, ersetzt die Datenbank und startet die Anwendung mit Gesundheitsprüfung.
Offen: Wiederherstellung einer einzelnen Schule.

Sicherungen zusätzlich außerhalb des Servers ablegen (Träger-Speicher) ⚑ mit dem Träger klären.

## 05 · Firewall

`sudo bash /tmp/schulperfekt-kit/schritte/05-firewall.sh [10.0.0.0/8]` – ufw: 80 und 443 offen, SSH nur aus dem angegebenen Netz
(ohne Angabe für alle), sonst zu. Docker veröffentlicht keine Ports nach außen (die Anwendung hängt nur an 127.0.0.1).

**Prüfen:** in einer **zweiten** Sitzung, dass SSH weiter geht. **Rückweg:** `05-zurueck.sh`.

## Lokal geprüft (23.11.2026)

- Abbild gebaut; frische Installation mit `compose.yml` im Produktionsmodus gestartet (leere Datenbank, Demodaten, `/gesund`,
  Row-Level Security auf 46 Tabellen, `/geraet/ca` mit den CAs beider Demoschulen).
- Browserprüfung (`werkzeuge/browserpruefung.mjs http://127.0.0.1:5300`) gegen den Container: alle Touren und 35 Seiten, 0 Funde.
- `sicherung.sh` und `rueckprobe.sh` gegen den Entwicklungscontainer: 1,1 MiB in 1 s, Probe 170 Tabellen in 6 s; eine absichtlich
  beschädigte Datei wird über die Prüfsumme bzw. `pg_restore` erkannt und als gescheitert vermerkt.
- 25.11.2026, Ausroll-Hilfen gegen ein Wegwerf-Compose-Projekt mit dem echten Abbild: leere Datenbank → `Neu`, Start mit Demodaten
  gesund nach 139 s; zweiter Start → `Aktuell`, gesund nach 4 s; verfälschter Prüfwert → `Veraltet` (Exitcode 3), der Start wird
  nach 3 s statt nach 3 Minuten als gescheitert erkannt, Grund mit der `FTL`-Zeile „passt nicht zum Modell“; mit passendem
  Migrationsskript → `Migrierbar`, der Start spielt es ein und schreibt den Prüfwert fort.
- Noch nicht geprüft (braucht den Server): systemd-Timer, nginx mit echtem Zertifikat, mTLS mit der Geräte-App, ufw.
