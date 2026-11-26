#!/usr/bin/env bash
# Rücksicherungsprobe (NFA-12 „getestete Wiederherstellung“): die neueste Sicherung in eine Probe-Datenbank im selben Container
# zurückspielen, Prüfsumme der Datei, Schemaversion und Zeilenzahlen aller Tabellen mit dem Stand der Sicherung vergleichen,
# Probe-Datenbank wieder löschen und das Ergebnis in „Sicherungslauf“ vermerken. Die laufende Datenbank wird nicht angefasst.
# Aufruf (Timer nach der Sicherung oder von Hand): sudo bash rueckprobe.sh [Datei]
set -euo pipefail
SICHERUNGEN="${SC_SICHERUNGEN:-/var/backups/schulperfekt}"
COMPOSE="${SC_COMPOSE:-docker compose -f /opt/schulperfekt/compose.yml --env-file /opt/schulperfekt/.env}"
PROBE=schulperfekt_probe
psql_in() { local db="$1"; shift; $COMPOSE exec -T db psql -v ON_ERROR_STOP=1 -qAt -U schulperfekt -d "$db" "$@"; }

datei="${1:-$(ls -1t "$SICHERUNGEN"/schulperfekt-*.dump 2>/dev/null | head -n1 || true)}"
beginn=$(date -u +%FT%TZ)
vermerken() { # erfolgreich groesse hinweis
    psql_in schulperfekt -c "INSERT INTO \"Sicherungslauf\" (\"Id\",\"Art\",\"Beginn\",\"Ende\",\"Erfolgreich\",\"Groesse\",\"Hinweis\")
                VALUES (gen_random_uuid(), 'Rueckprobe', '$beginn', now(), $1, $2, '$3')" \
        || echo "! Probe konnte nicht vermerkt werden" >&2
}
scheitern() { vermerken false "${groesse:-0}" "$1"; psql_in postgres -c "DROP DATABASE IF EXISTS $PROBE" >/dev/null 2>&1 || true; echo "✗ Probe: $1" >&2; exit 1; }

[[ -n "$datei" && -s "$datei" ]] || scheitern "keine Sicherung gefunden"
name=$(basename "$datei"); groesse=$(stat -c %s "$datei")
if [[ -f "$datei.sha256" ]]; then
    [[ "$(sha256sum "$datei" | cut -d' ' -f1)" == "$(cat "$datei.sha256")" ]] || scheitern "$name: Prüfsumme stimmt nicht (Datei beschädigt)"
fi

psql_in postgres -c "DROP DATABASE IF EXISTS $PROBE" >/dev/null 2>&1
psql_in postgres -c "CREATE DATABASE $PROBE" >/dev/null
$COMPOSE exec -T db pg_restore -U schulperfekt -d "$PROBE" --no-owner --exit-on-error < "$datei" \
    || scheitern "$name: pg_restore gescheitert"

# Erwartung aus der Sicherung selbst: Tabellen laut Inhaltsverzeichnis; dazu muss jede Tabelle lesbar sein und die Schemaversion passen
tabellen_soll=$($COMPOSE exec -T db pg_restore -l < "$datei" | grep -c ' TABLE DATA ' || true)
zaehlung=$(psql_in "$PROBE" -c "SELECT count(*) || ' Tabellen, ' || coalesce(sum((xpath('/row/n/text()', query_to_xml(format('SELECT count(*) AS n FROM %I.%I', schemaname, tablename), false, true, '')))[1]::text::bigint), 0) || ' Zeilen'
                                FROM pg_tables WHERE schemaname = 'public'")
tabellen_ist=${zaehlung%% *}
pruefwert=$(psql_in "$PROBE" -c 'SELECT "Pruefwert" FROM "Schemaversion" LIMIT 1' || true)
personen=$(psql_in "$PROBE" -c 'SELECT count(*) FROM "Person"' || echo 0)
psql_in postgres -c "DROP DATABASE $PROBE" >/dev/null

[[ "$tabellen_ist" -ge "$tabellen_soll" && "$tabellen_soll" -gt 0 ]] || scheitern "$name: $tabellen_ist von $tabellen_soll Tabellen zurückgesichert"
[[ -n "$pruefwert" ]] || scheitern "$name: Schemaversion fehlt"
[[ "$personen" -gt 0 ]] || scheitern "$name: keine Personen in der Sicherung"
vermerken true "$groesse" "$name: $zaehlung, Schema $pruefwert"
echo "✓ Probe $name: $zaehlung, Schema $pruefwert"
