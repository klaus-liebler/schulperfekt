#!/usr/bin/env bash
# 04 · Nächtliche Sicherung mit Rücksicherungsprobe (NFA-12): Werkzeuge nach /opt/schulperfekt/werkzeuge, systemd-Timer 2:30 Uhr.
# Prüfen: sudo systemctl start schulperfekt-sicherung && journalctl -u schulperfekt-sicherung -n 20; Stand unter /betrieb.
# Rückweg: sudo bash 04-zurueck.sh (Timer aus; vorhandene Sicherungen bleiben)
source "$(dirname "$0")/gemeinsam.sh"
als_root

for w in sicherung rueckprobe wiederherstellen; do einspielen "werkzeuge/$w.sh" "$ZIEL/werkzeuge/$w.sh" 0750 || true; done
einspielen schritte/gemeinsam.sh "$ZIEL/schritte/gemeinsam.sh" 0640 || true
einspielen systemd/schulperfekt-sicherung.service /etc/systemd/system/schulperfekt-sicherung.service || true
einspielen systemd/schulperfekt-sicherung.timer /etc/systemd/system/schulperfekt-sicherung.timer || true
systemctl daemon-reload
systemctl enable --now schulperfekt-sicherung.timer
systemctl list-timers schulperfekt-sicherung.timer --no-pager
if compose ps --status running db >/dev/null 2>&1 && frage "Jetzt eine Sicherung mit Probe laufen lassen?"; then
    systemctl start schulperfekt-sicherung && ok "Sicherung und Probe erfolgreich" || warn "Lauf gescheitert – journalctl -u schulperfekt-sicherung"
fi
