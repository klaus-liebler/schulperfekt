#!/usr/bin/env bash
# Rückweg zu Schritt 05: ufw abschalten (Regeln bleiben gespeichert).
source "$(dirname "$0")/server-gemeinsam.sh"
als_root
ufw disable
ok "Firewall aus"
