#!/usr/bin/env bash
# 01 · Pakete: Docker Engine mit Compose-Plugin, nginx, ufw, curl, openssl (aus den Ubuntu-Paketquellen).
# Startet nginx noch nicht um (das macht Schritt 03). Rückweg: nicht nötig (Pakete bleiben, nichts ist umgeschaltet).
source "$(dirname "$0")/server-gemeinsam.sh"
als_root

info "Paketquellen aktualisieren"
apt-get update -q
pakete=(docker.io docker-compose-v2 nginx ufw curl openssl)
info "installieren: ${pakete[*]}"
DEBIAN_FRONTEND=noninteractive apt-get install -y -q "${pakete[@]}"
systemctl enable --now docker

docker --version
docker compose version
nginx -v 2>&1
ok "Pakete bereit (nginx-Konfiguration folgt in Schritt 03)"
