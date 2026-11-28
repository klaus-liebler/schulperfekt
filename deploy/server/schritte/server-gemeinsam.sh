# Gemeinsame Hilfen für die Schritt-Skripte (per „source“ eingebunden, nicht direkt starten).
# Jeder Schritt: idempotent, Sicherung vorher (/root/schulperfekt-sicherung/<Zeit>-<Schritt>), Prüfung danach, Rückweg als eigenes Skript.
set -euo pipefail

KIT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
ZIEL=/opt/schulperfekt                 # compose.yml und .env
SICHERUNGEN=/var/backups/schulperfekt  # nächtliche Datenbanksicherungen (pg_dump -Fc)
SICHERUNG="/root/schulperfekt-sicherung/$(date +%Y%m%d-%H%M%S)-$(basename "$0" .sh)"

info()  { printf '\033[1;34m»\033[0m %s\n' "$*"; }
ok()    { printf '\033[1;32m✓\033[0m %s\n' "$*"; }
warn()  { printf '\033[1;33m!\033[0m %s\n' "$*"; }
fehler(){ printf '\033[1;31m✗ %s\033[0m\n' "$*" >&2; exit 1; }

als_root() { [[ $EUID -eq 0 ]] || fehler "Bitte mit sudo starten: sudo bash $0"; }

# Datei/Verzeichnis vor einer Änderung sichern (falls vorhanden)
sichern() {
    mkdir -p "$SICHERUNG"
    for p in "$@"; do
        if [[ -e "$p" ]]; then
            cp -a --parents "$p" "$SICHERUNG/"
            info "gesichert: $p → $SICHERUNG$p"
        fi
    done
}

# Datei aus dem Kit an ihren Platz bringen, nur wenn sie sich unterscheidet; liefert 0 bei Änderung
einspielen() {
    local quelle="$KIT/$1" ziel="$2" rechte="${3:-0644}"
    [[ -f "$quelle" ]] || fehler "Kit-Datei fehlt: $quelle"
    if [[ -f "$ziel" ]] && cmp -s "$quelle" "$ziel"; then
        ok "unverändert: $ziel"
        return 1
    fi

    sichern "$ziel"
    install -D -m "$rechte" "$quelle" "$ziel"
    ok "eingespielt: $ziel"
    return 0
}

frage() {
    local antwort
    read -r -p "$1 [j/N] " antwort </dev/tty
    [[ "$antwort" =~ ^[jJyY]$ ]]
}

compose() { docker compose -f "$ZIEL/compose.yml" --env-file "$ZIEL/.env" "$@"; }

# Wert aus /opt/schulperfekt/.env lesen
env_wert() { grep -E "^$1=" "$ZIEL/.env" 2>/dev/null | tail -n1 | cut -d= -f2-; }

# Log-Meldungen, bei denen das Warten sofort endet (Start ist gescheitert), und Meilensteine, die beim Warten angezeigt werden
LOG_FATAL='passt nicht zum Modell|Unhandled exception|Application startup exception|Failed to connect to|password authentication failed|address already in use|OutOfMemory| FTL\]'
LOG_MEILENSTEIN='Migration .* eingespielt|Demodaten .* angelegt|Now listening on|Application started'

# Wartet auf /gesund der Anwendung und beobachtet dabei Container und Log (Erststart mit Demodaten braucht länger).
#   gesund <Sekunden> [<Startzeit für docker logs --since>]
# Rückgabe: 0 = gesund, 1 = Zeit abgelaufen, 2 = Container beendet oder startet neu, 3 = Fehlermeldung im Log.
# GESUND_GRUND enthält danach die Erklärung.
gesund() {
    local s="${1:-120}" seit="${2:-}" id zustand neustarts log zeile gezeigt=""
    GESUND_GRUND=""
    for i in $(seq 1 "$s"); do
        curl -fsS -o /dev/null http://127.0.0.1:5300/gesund 2>/dev/null && return 0
        id=$(compose ps -aq app 2>/dev/null | head -n1)
        if [[ -n "$id" ]]; then
            zustand=$(docker inspect -f '{{.State.Status}} {{.State.ExitCode}} {{.RestartCount}}' "$id" 2>/dev/null || echo "fehlt 0 0")
            read -r status code neustarts <<<"$zustand"
            if [[ "$status" == "exited" || "$status" == "dead" || "$status" == "restarting" || "${neustarts:-0}" -gt 0 ]]; then
                GESUND_GRUND="Anwendung hat sich beendet (Status $status, Exitcode $code, Neustarts ${neustarts:-0})"
                zeile=$(docker logs ${seit:+--since "$seit"} "$id" 2>&1 | grep -E "$LOG_FATAL" | head -n1 || true)
                [[ -n "$zeile" ]] && GESUND_GRUND+=": ${zeile:0:300}"
                return 2
            fi
            if [[ -n "$seit" ]] && (( i % 3 == 0 )); then
                log=$(docker logs --since "$seit" "$id" 2>&1 || true)
                zeile=$(grep -E "$LOG_FATAL" <<<"$log" | head -n1 || true)
                if [[ -n "$zeile" ]]; then
                    GESUND_GRUND="Fehlermeldung im Log: ${zeile:0:300}"
                    return 3
                fi
                while IFS= read -r zeile; do
                    [[ -z "$zeile" || "$gezeigt" == *"$zeile"* ]] && continue
                    gezeigt+="$zeile"$'\n'
                    info "  ${zeile:0:160}"
                done < <(grep -E "$LOG_MEILENSTEIN" <<<"$log" || true)
            fi
        fi
        sleep 1
    done
    GESUND_GRUND="keine Antwort auf /gesund nach $s Sekunden"
    return 1
}

# Vorabprüfung mit dem NEUEN Abbild, bevor die laufende Version angehalten wird: was täte sie mit der Datenbank?
#   datenbankstand <Version>  → setzt DB_STAND (Neu|Aktuell|Migrierbar|Veraltet|KeineVerbindung), DB_HINWEIS, DB_IST, DB_SOLL; Rückgabe wie --datenbankstand
datenbankstand() {
    local ausgabe rc zeile
    rc=0; ausgabe=$(SCHULPERFEKT_VERSION="$1" compose run --rm --no-deps -T app --datenbankstand 2>&1) || rc=$?
    zeile=$(grep '^DATENBANKSTAND|' <<<"$ausgabe" | tail -n1 || true)
    if [[ -z "$zeile" ]]; then
        DB_STAND=unbekannt; DB_HINWEIS=$(tail -n 5 <<<"$ausgabe" | tr '\n' ' '); DB_IST=""; DB_SOLL=""
        return 9
    fi
    IFS='|' read -r _ _ _ DB_STAND DB_IST DB_SOLL DB_HINWEIS <<<"$zeile"
    return $rc
}
