#!/usr/bin/env bash
# Wiederherstellung einer Sicherung in die laufende Datenbank (Notfall, nur nach Rücksprache):
# Anwendung anhalten → aktuellen Stand zusätzlich sichern → Datenbank ersetzen → Anwendung starten → Gesundheitsprüfung.
# Aufruf: sudo bash wiederherstellen.sh /var/backups/schulperfekt/schulperfekt-<Zeit>-nacht.dump
set -euo pipefail
source "$(dirname "$0")/../schritte/gemeinsam.sh"
als_root

datei="${1:?Sicherungsdatei fehlt}"; [[ -s "$datei" ]] || fehler "$datei fehlt"
if [[ -f "$datei.sha256" ]]; then [[ "$(sha256sum "$datei" | cut -d' ' -f1)" == "$(cat "$datei.sha256")" ]] || fehler "Prüfsumme stimmt nicht"; fi
warn "Die laufende Datenbank wird durch $(basename "$datei") ersetzt. Alles, was seitdem erfasst wurde, ist danach nicht mehr in der Anwendung."
frage "Fortfahren?" || { info "abgebrochen – nichts geändert"; exit 0; }

bash "$KIT/werkzeuge/sicherung.sh" --vor-update
compose stop app
compose exec -T db psql -v ON_ERROR_STOP=1 -U schulperfekt -d postgres -c "DROP DATABASE IF EXISTS schulperfekt WITH (FORCE)" -c "CREATE DATABASE schulperfekt"
compose exec -T db pg_restore -U schulperfekt -d schulperfekt --no-owner --exit-on-error < "$datei"
compose start app
gesund 180 && ok "Wiederhergestellt aus $(basename "$datei"), Anwendung läuft" || fehler "Anwendung antwortet nicht – compose logs app"
