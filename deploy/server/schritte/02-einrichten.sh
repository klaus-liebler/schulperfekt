#!/usr/bin/env bash
# 02 · Einrichten: /opt/schulperfekt mit compose.yml und .env (Zufallswerte für Datenbankpasswort und Feldschlüssel),
# Sicherungsverzeichnis. Eine vorhandene .env bleibt unverändert (sonst passen Datenbank und verschlüsselte Felder nicht mehr).
# Aufruf: sudo bash 02-einrichten.sh https://schulperfekt.example.org/
# Rückweg: nicht nötig, solange noch nicht ausgerollt ist (Verzeichnis löschen); danach Rückweg über ausrollen.sh --zurueck.
source "$(dirname "$0")/gemeinsam.sh"
als_root

adresse="${1:-}"
install -d -o root -g root -m 0755 "$ZIEL"
install -d -o root -g root -m 0700 "$SICHERUNGEN"
einspielen compose.yml "$ZIEL/compose.yml" 0644 || true

if [[ -f "$ZIEL/.env" ]]; then
    ok "unverändert: $ZIEL/.env (Geheimnisse bleiben)"
    [[ -z "$adresse" ]] || warn "Adresse nicht übernommen – bei Bedarf OEFFENTLICHE_ADRESSE in $ZIEL/.env von Hand ändern"
else
    [[ "$adresse" =~ ^https://.+/$ ]] || fehler "Öffentliche Adresse fehlt oder endet nicht auf / (z. B. https://schulperfekt.example.org/)"
    umask 077
    sed -e "s|^POSTGRES_PASSWORD=.*|POSTGRES_PASSWORD=$(openssl rand -hex 24)|" \
        -e "s|^SCHULPERFEKT_SCHLUESSEL=.*|SCHULPERFEKT_SCHLUESSEL=$(openssl rand -base64 32)|" \
        -e "s|^OEFFENTLICHE_ADRESSE=.*|OEFFENTLICHE_ADRESSE=$adresse|" \
        "$KIT/schulperfekt.env.beispiel" > "$ZIEL/.env"
    chmod 0600 "$ZIEL/.env"
    ok "angelegt: $ZIEL/.env (0600; Datenbankpasswort und Feldschlüssel zufällig)"
    warn "Feldschlüssel zusätzlich sicher verwahren (Passwortsafe): ohne ihn sind verschlüsselte Felder einer Rücksicherung nicht lesbar"
fi

compose config --quiet && ok "compose.yml und .env passen zusammen"
