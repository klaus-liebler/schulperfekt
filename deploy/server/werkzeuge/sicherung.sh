#!/usr/bin/env bash
# Nächtliche Sicherung (NFA-12): pg_dump im Datenbank-Container (Custom-Format, komprimiert) nach /var/backups/schulperfekt,
# 14 Tage und 8 Wochenstände (sonntags) behalten, Lauf in der Tabelle „Sicherungslauf“ vermerken (Anzeige unter /betrieb).
# Aufruf (Timer oder von Hand): sudo bash sicherung.sh [--vor-update]
# Umgebung zum Testen: SC_COMPOSE="docker compose -f …", SC_SICHERUNGEN=<Verzeichnis>
set -euo pipefail
SICHERUNGEN="${SC_SICHERUNGEN:-/var/backups/schulperfekt}"
COMPOSE="${SC_COMPOSE:-docker compose -f /opt/schulperfekt/compose.yml --env-file /opt/schulperfekt/.env}"
psql_db() { $COMPOSE exec -T db psql -v ON_ERROR_STOP=1 -qAt -U schulperfekt -d schulperfekt "$@"; }

art="nacht"; [[ "${1:-}" == "--vor-update" ]] && art="vor-update"
[[ $(date +%u) == 7 && "$art" == "nacht" ]] && art="woche"
mkdir -p "$SICHERUNGEN"; chmod 0700 "$SICHERUNGEN"
datei="$SICHERUNGEN/schulperfekt-$(date +%Y%m%d-%H%M%S)-$art.dump"
beginn=$(date -u +%FT%TZ)

vermerken() { # erfolgreich groesse hinweis
    psql_db -c "INSERT INTO \"Sicherungslauf\" (\"Id\",\"Art\",\"Beginn\",\"Ende\",\"Erfolgreich\",\"Groesse\",\"Hinweis\")
                VALUES (gen_random_uuid(), 'Sicherung', '$beginn', now(), $1, $2, '$3')" \
        || echo "! Lauf konnte nicht vermerkt werden (Datenbank erreichbar?)" >&2
}

if $COMPOSE exec -T db pg_dump -U schulperfekt -d schulperfekt -Fc -Z 6 > "$datei.teil" && [[ -s "$datei.teil" ]]; then
    mv "$datei.teil" "$datei"; chmod 0600 "$datei"
    groesse=$(stat -c %s "$datei")
    sha256sum "$datei" | cut -d' ' -f1 > "$datei.sha256"
    vermerken true "$groesse" "$(basename "$datei")"
    echo "✓ Sicherung $(basename "$datei") ($(( groesse / 1024 )) KiB)"
else
    rm -f "$datei.teil"
    vermerken false 0 "pg_dump gescheitert"
    echo "✗ Sicherung gescheitert" >&2
    exit 1
fi

# Aufräumen: Nachtstände nach 14 Tagen, Wochenstände nach 8 Wochen, Stände vor Updates nach 30 Tagen
find "$SICHERUNGEN" -name 'schulperfekt-*-nacht.dump*' -mtime +14 -delete
find "$SICHERUNGEN" -name 'schulperfekt-*-woche.dump*' -mtime +56 -delete
find "$SICHERUNGEN" -name 'schulperfekt-*-vor-update.dump*' -mtime +30 -delete
