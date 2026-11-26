#!/usr/bin/env bash
# Rückweg zu Schritt 04: Timer aus, Units entfernen. Sicherungen in /var/backups/schulperfekt bleiben erhalten.
source "$(dirname "$0")/gemeinsam.sh"
als_root
systemctl disable --now schulperfekt-sicherung.timer 2>/dev/null || true
rm -f /etc/systemd/system/schulperfekt-sicherung.service /etc/systemd/system/schulperfekt-sicherung.timer
systemctl daemon-reload
ok "Sicherungs-Timer entfernt (Dateien in $SICHERUNGEN bleiben)"
