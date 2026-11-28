#!/usr/bin/env bash
# 05 · Firewall (ufw): 80 und 443 offen, SSH nur aus dem angegebenen Netz (Standard: unverändert offen), alles andere zu.
# Die Anwendung (5300) und PostgreSQL sind ohnehin nur lokal gebunden. Docker umgeht ufw für veröffentlichte Ports –
# deshalb veröffentlicht compose.yml nichts nach außen.
# Aufruf: sudo bash 05-firewall.sh [ssh-netz, z. B. 10.0.0.0/8]
# Rückweg: sudo bash 05-zurueck.sh
source "$(dirname "$0")/server-gemeinsam.sh"
als_root
sichern /etc/ufw
netz="${1:-}"
ufw default deny incoming
ufw default allow outgoing
if [[ -n "$netz" ]]; then ufw allow from "$netz" to any port 22 proto tcp; else ufw allow 22/tcp; fi
ufw allow 80/tcp
ufw allow 443/tcp
ufw --force enable
ufw status verbose
ok "Firewall aktiv – in einer ZWEITEN Sitzung prüfen, dass SSH weiter geht, bevor diese geschlossen wird"
