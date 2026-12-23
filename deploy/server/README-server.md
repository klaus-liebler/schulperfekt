# SchulPerfekt bereitstellen (Runbook)

> **Seit 01.12.2026: ein Aufruf für Erstinstallation und Update.** Aufruf `.\deploy\server\deploy.ps1` – das Ziel steht als `SERVER="…"` in
> `deploy/server/konfiguration.lokal.env` (nicht im Repository), `-Server <ziel>` überschreibt es für einen Lauf; der Lauf lädt das Kit
> einmal hoch, prüft auf dem Server umfassend vor (ändert nichts), zeigt den Plan und setzt ihn nach „ja“ um – Einrichten und
> Datenbank-Container nur, wenn sie fehlen. Trockenlauf: `-NurPruefen`; Tests nur noch mit `-Tests`. Alle Optionen:
> [`extern/coreperfect/deploy/server/README.md`](../../extern/coreperfect/deploy/server/README.md) bzw. `Get-Help .\extern\coreperfect\deploy\server\deploy.ps1 -Detailed`.

Seit 28.11.2026 rollt SchulPerfekt mit dem **gemeinsamen Deploy-Kit** aus, wie ProfOMat, FraktionPerfekt und VhsPerfekt. Beschreibung des
Kits (Ablauf, Prüfungen, Rückweg, Betriebsarten framework/self-contained/docker, Simulation):
[`extern/coreperfect/deploy/server/README.md`](../../extern/coreperfect/deploy/server/README.md). Das Kit liegt nur in coreperfect (Submodul
`extern/coreperfect`); `deploy/server/deploy.ps1` ruft es auf. Zusätzliche Schritte von SchulPerfekt liegen in `schritte/`.

> **Jeder Schritt auf einem Server nur nach Klaus' Go.** Bei jedem Schritt eine zweite SSH-Sitzung offen lassen.

SchulPerfekt-eigen sind `konfiguration.env`, `umgebung.kit`, `umgebung.beispiel` und `nginx/locations.conf`.

## Testsystem auf liebler (Entscheidung Klaus, 28.11.2026)

| | |
|---|---|
| Adresse | `https://liebler.iui.hs-osnabrueck.de/schulperfekt/` (Pfad-Basis `/schulperfekt`) |
| Anwendung | `127.0.0.1:5083` (VhsPerfekt 5080, FraktionPerfekt 5081, ProfOMat 5082, Podium 5090) |
| Datenbank | Container `schulperfekt-db` (postgres:17 mit `-c max_locks_per_transaction=256`), nur `127.0.0.1:5440` |
| Daten | `/var/lib/schulperfekt/daten` (Schlüssel, Feldschlüssel, Push-Schlüssel, Logs – wird mitgesichert) |
| Umgebung | `/etc/schulperfekt/schulperfekt.env` (Vorlage [`umgebung.beispiel`](umgebung.beispiel)) |
| Zugangspasswort | nginx Basic Auth davor (`/etc/nginx/schulperfekt.htpasswd`, Klaus 28.11.2026), zusätzlich zur Anmeldung in der Anwendung. Ohne Passwort: `/gesund`, Geräte-API `/geraet/` samt APK, App-Schnittstellen `/api/` (Liste: `nginx/locations.conf`) |
| Gerätezertifikate | **aus** (`Geraete__ZertifikatPflicht=false`): mTLS gilt in nginx für den ganzen Server-Block und damit für alle Anwendungen auf liebler. Die Geräteverwaltung zeigt dazu einen gelben Hinweis |

```powershell
.\deploy\server\deploy.ps1 -Schritt einrichten    # Benutzer, Verzeichnisse, Unit, Sicherung, nginx-Einbindung liebler.d/schulperfekt.conf
.\deploy\server\deploy.ps1 -Schritt postgresql    # Datenbank-Container, Passwort, Verbindung
ssh -t liebler "sudo htpasswd -cB /etc/nginx/schulperfekt.htpasswd schul-test"   # Zugangspasswort (Benutzer für alle Tester)
.\deploy\server\deploy.ps1 -NurPruefen               # Trockenlauf
.\deploy\server\deploy.ps1                        # testen, bauen, hochladen, einspielen (Erststart mit Demoschulen: einige Minuten)
```

**Erster Zugang:** Link zum Passwort-Setzen für die Systemverwaltung der Demoschule (`leon.martens`), danach zweiter Faktor – Befehl in
`umgebung.beispiel`. Weitere Zugänge unter „Zugänge“ bzw. per Zugangscode-Brief (UC-102). Die Klick-Anmeldung mit Demokonten gibt es auf
dem Server nur in einer Lerninstanz (`Instanz__Art=Lernen`); `Anmeldung__Testanmeldung=true` bricht das Ausrollen ab.

## Später: Pilot mit eigenem Hostnamen

Für Gerätezertifikate braucht der Pilot einen eigenen Server-Block bzw. Hostnamen. Dafür liegen die Schritte eines eigenen Servers noch
bei (`schritte/01-docker.sh`, `03-nginx.sh` mit Vorlage `nginx/schulperfekt.conf` inkl. `ssl_verify_client optional`, `05-firewall.sh`, je mit
Rückweg; Hilfen in `schritte/server-gemeinsam.sh`). Die Anwendung kommt dann ebenfalls mit dem Kit (`HOST`, `PFAD`, `NGINX_SITE` in
`konfiguration.env` anpassen). Die früheren Schritte 02 (Einrichten mit Compose) und 04 (Sicherung) sowie das eigene `ausrollen.sh` ersetzt
das Kit.
