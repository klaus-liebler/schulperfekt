#!/usr/bin/env bash
# Neue SchulPerfekt-Version einspielen (von deploy.ps1 aufgerufen):
#   Abbild laden → Datenbankstand mit dem NEUEN Abbild prüfen (bricht ab, bevor die laufende Version angehalten wird) → Datenbank sichern →
#   Anwendung mit neuem Abbild starten → beobachten (Container beendet? Fehlermeldung im Log?) → bei Fehler automatisch zurück.
# Die vorige Version bleibt als Abbild schulperfekt:vorher erhalten (Rückweg ohne Neubau).
# Aufruf:  sudo bash ausrollen.sh [--db-neu] /tmp/schulperfekt-<version>.tar.gz <version>
#   --db-neu  Datenbank vorher sichern und leeren; die Anwendung legt sie aus Start- und Demodaten neu an. Nötig, solange es keine
#             EF-Migrationen gibt und sich das Schema ändert („Datenbankschema veraltet“). Scheitert der Start, wird die Sicherung
#             zurückgespielt.
# Rückweg von Hand:  sudo bash ausrollen.sh --zurueck
source "$(dirname "$0")/gemeinsam.sh"
als_root
[[ -f "$ZIEL/.env" && -f "$ZIEL/compose.yml" ]] || fehler "Schritt 02 fehlt ($ZIEL/.env, compose.yml) – nichts geändert."

version_setzen() { sed -i "s|^SCHULPERFEKT_VERSION=.*|SCHULPERFEKT_VERSION=$1|" "$ZIEL/.env"; grep -q '^SCHULPERFEKT_VERSION=' "$ZIEL/.env" || echo "SCHULPERFEKT_VERSION=$1" >> "$ZIEL/.env"; }

if [[ "${1:-}" == "--zurueck" ]]; then
    docker image inspect schulperfekt:vorher >/dev/null 2>&1 || fehler "Keine vorige Version (schulperfekt:vorher) vorhanden."
    version_setzen vorher
    start=$(date +%s)
    compose up -d app
    gesund 180 "$start" && ok "vorige Version läuft wieder" || fehler "auch die vorige Version startet nicht ($GESUND_GRUND) – docker compose logs app"
    exit 0
fi

db_neu=0
if [[ "${1:-}" == "--db-neu" ]]; then db_neu=1; shift; fi
archiv="${1:?Pfad zum Abbild fehlt}"; version="${2:?Version fehlt}"
[[ -f "$archiv" ]] || fehler "Abbild $archiv fehlt"

info "Abbild laden"
gunzip -c "$archiv" | docker load
docker image inspect "schulperfekt:$version" >/dev/null || fehler "Archiv enthält kein schulperfekt:$version"

# Rückweg vorbereiten: was jetzt läuft, wird zu schulperfekt:vorher
alt=$(env_wert SCHULPERFEKT_VERSION)
if [[ -n "$alt" && "$alt" != "vorher" ]] && docker image inspect "schulperfekt:$alt" >/dev/null 2>&1; then
    docker tag "schulperfekt:$alt" schulperfekt:vorher
    ok "vorige Version gemerkt: $alt → schulperfekt:vorher"
fi

compose up -d db
for _ in $(seq 1 60); do compose exec -T db pg_isready -U schulperfekt >/dev/null 2>&1 && break; sleep 1; done

# Vorabprüfung: was täte die neue Version mit der Datenbank? (ändert nichts; die laufende Version bleibt bis hierher unberührt)
info "Datenbankstand mit schulperfekt:$version prüfen"
rc=0; datenbankstand "$version" || rc=$?
case "$DB_STAND" in
    Neu)        ok "Datenbank: $DB_HINWEIS" ;;
    Aktuell)    ok "Datenbank: Schema passt ($DB_SOLL)" ;;
    Migrierbar) warn "Datenbank: $DB_HINWEIS ($DB_IST → $DB_SOLL); Sicherung kommt vorher" ;;
    Veraltet)
        if (( db_neu )); then
            warn "Datenbank: Schema veraltet ($DB_IST → $DB_SOLL) – wird wie verlangt neu aufgebaut"
        else
            rm -f "$archiv"
            fehler "Datenbankschema veraltet ($DB_IST → $DB_SOLL), kein Migrationsskript. Die laufende Version läuft unverändert weiter.
   Neu aufbauen (Daten gehen verloren, Sicherung vorher):  .\deploy\server\deploy.ps1 -Ziel … -DbNeu
   oder Migrationsskript ${DB_IST}_${DB_SOLL}.sql anlegen (src/SchulPerfekt.Infrastructure/Persistenz/Migrationen/LIESMICH.md)"
        fi ;;
    KeineVerbindung) fehler "Datenbank nicht erreichbar: $DB_HINWEIS – nichts geändert" ;;
    *) fehler "Datenbankstand unbekannt (Rückgabe $rc): $DB_HINWEIS – nichts geändert" ;;
esac
sicherung_vorher=""
if compose exec -T db psql -qAt -U schulperfekt -d schulperfekt -c 'SELECT 1' >/dev/null 2>&1; then
    bash "$KIT/werkzeuge/sicherung.sh" --vor-update
    sicherung_vorher=$(ls -1t "$SICHERUNGEN"/schulperfekt-*-vor-update.dump | head -n1)
fi

if (( db_neu )); then
    warn "--db-neu: Datenbank wird geleert und neu aus Start- und Demodaten aufgebaut (Sicherung: ${sicherung_vorher:-keine})"
    compose stop app 2>/dev/null || true
    compose exec -T db psql -v ON_ERROR_STOP=1 -U schulperfekt -d postgres -c "DROP DATABASE IF EXISTS schulperfekt WITH (FORCE)"
fi

start=$(date +%s)
version_setzen "$version"
compose up -d app
neu=$(( db_neu || 0 )); [[ "$DB_STAND" == "Neu" ]] && neu=1
info "warte auf die Anwendung (beobachte Container und Log)"
if gesund $(( neu ? 420 : 180 )) "$start"; then
    ok "SchulPerfekt $version läuft · $(curl -fsS http://127.0.0.1:5300/gesund)"
    rm -f "$archiv"
    docker image prune -f >/dev/null
    exit 0
fi

warn "neue Version startet nicht: $GESUND_GRUND – zurück zur vorigen"
log=$(compose logs --since "$start" app 2>&1 || true)
printf '%s\n' "$log" | tail -n 30 | sed 's/^/   /'
compose stop app
if (( db_neu )) && [[ -n "$sicherung_vorher" ]]; then
    compose exec -T db psql -v ON_ERROR_STOP=1 -U schulperfekt -d postgres -c "DROP DATABASE IF EXISTS schulperfekt WITH (FORCE)" -c "CREATE DATABASE schulperfekt"
    compose exec -T db pg_restore -U schulperfekt -d schulperfekt --no-owner --exit-on-error < "$sicherung_vorher"
    ok "vorige Datenbank zurückgespielt"
fi
if [[ "$log" == *"passt nicht zum Modell"* ]] && (( ! db_neu )); then
    warn "Ursache: Datenbankschema veraltet – erneut ausrollen mit: .\\deploy\\server\\deploy.ps1 -Ziel … -DbNeu"
fi
bash "$0" --zurueck
fehler "Ausrollen fehlgeschlagen (vorige Version läuft wieder; Sicherung in $SICHERUNGEN)"
