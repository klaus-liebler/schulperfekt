#!/usr/bin/env bash
# Rückweg zu Schritt 03: SchulPerfekt-Site aus nginx nehmen; ältere Sicherung wiederherstellen, wenn angegeben.
# Aufruf: sudo bash 03-zurueck.sh [/root/schulperfekt-sicherung/<Zeit>-03-nginx]
source "$(dirname "$0")/server-gemeinsam.sh"
als_root

rm -f /etc/nginx/sites-enabled/schulperfekt.conf
if [[ -n "${1:-}" && -d "$1" ]]; then
    cp -a "$1"/. / && ok "Sicherung $1 zurückgespielt"
fi
if nginx -t; then systemctl reload nginx 2>/dev/null || true; ok "nginx ohne SchulPerfekt-Site neu geladen"; else warn "nginx -t schlägt fehl – bitte /etc/nginx prüfen"; fi
