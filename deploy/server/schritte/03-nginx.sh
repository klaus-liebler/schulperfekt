#!/usr/bin/env bash
# 03 · nginx mit TLS vor der Anwendung, Geräte-Endpunkte mit Gerätezertifikat (mTLS, optional bis zur Pflicht).
# Aufruf: sudo bash 03-nginx.sh <hostname> <fullchain.pem> <privkey.pem>
# Das Zertifikat wird geprüft (Hostname, Ablauf, Schlüssel passt) und nach /etc/ssl/schulperfekt gelegt.
# Die Schul-CA für Gerätezertifikate holt das Skript aus der laufenden Anwendung (/geraet/ca); läuft sie noch nicht,
# bleibt mTLS aus und Schritt 03 wird nach dem ersten Ausrollen wiederholt.
# Rückweg: sudo bash 03-zurueck.sh
source "$(dirname "$0")/server-gemeinsam.sh"
als_root

host="${1:?Hostname fehlt}"; voll="${2:?fullchain.pem fehlt}"; key="${3:?privkey.pem fehlt}"
ZERT=/etc/ssl/schulperfekt

[[ -s "$voll" && -s "$key" ]] || fehler "Zertifikat oder Schlüssel fehlt"
a=$(openssl x509 -noout -pubkey -in "$voll" | openssl pkey -pubin -outform DER 2>/dev/null | sha256sum)
b=$(openssl pkey -in "$key" -pubout -outform DER 2>/dev/null | sha256sum)
[[ "$a" == "$b" ]] || fehler "Schlüssel passt nicht zum Zertifikat"
openssl x509 -noout -checkhost "$host" -in "$voll" | grep -q "does match" || fehler "Zertifikat gilt nicht für $host"
openssl x509 -noout -checkend 604800 -in "$voll" >/dev/null || fehler "Zertifikat läuft innerhalb von 7 Tagen ab"
ok "Zertifikat passt: $(openssl x509 -noout -subject -in "$voll") · bis $(openssl x509 -noout -enddate -in "$voll" | cut -d= -f2)"

sichern "$ZERT" /etc/nginx/sites-available/schulperfekt.conf /etc/nginx/sites-enabled/schulperfekt.conf
install -d -o root -g root -m 0750 "$ZERT"
install -m 0644 "$voll" "$ZERT/fullchain.pem"
install -m 0600 "$key" "$ZERT/privkey.pem"

# Schul-CA für die Gerätezertifikate (öffentlich, ohne Schlüssel)
mtls="#"
if curl -fsS -o "$ZERT/geraete-ca.pem.neu" http://127.0.0.1:5300/geraet/ca && openssl x509 -noout -in "$ZERT/geraete-ca.pem.neu" 2>/dev/null; then
    mv -f "$ZERT/geraete-ca.pem.neu" "$ZERT/geraete-ca.pem"; mtls=""
    ok "Geräte-CA übernommen: $(openssl x509 -noout -subject -in "$ZERT/geraete-ca.pem")"
else
    rm -f "$ZERT/geraete-ca.pem.neu"
    warn "Anwendung läuft noch nicht – Gerätezertifikate (mTLS) bleiben vorerst aus; Schritt 03 nach dem Ausrollen wiederholen"
fi

sed -e "s|__HOST__|$host|g" -e "s|^\(\s*\)#MTLS#|\1$mtls|" "$KIT/nginx/schulperfekt.conf" > /etc/nginx/sites-available/schulperfekt.conf
ln -sf /etc/nginx/sites-available/schulperfekt.conf /etc/nginx/sites-enabled/schulperfekt.conf
rm -f /etc/nginx/sites-enabled/default
if nginx -t; then
    systemctl enable nginx >/dev/null 2>&1; systemctl reload nginx 2>/dev/null || systemctl restart nginx
    ok "nginx läuft: https://$host/"
else
    warn "nginx -t schlägt fehl – Konfiguration wird zurückgenommen"
    bash "$(dirname "$0")/03-zurueck.sh" "$SICHERUNG"
    fehler "Schritt 03 nicht durchgeführt"
fi
