# SchulPerfekt – Sicherheit und Betrieb

> **Für Technik, Datenschutz und IT-Betrieb des Schulträgers.** Wer sich nur für die Funktionen interessiert, springt direkt zu
> den [34 Modulen](../README.md#die-34-module-auf-einen-blick). Die Zielarchitektur steht in
> [architektur.md](spezifikation/architektur.md), die Servereinrichtung in [README-server.md](../deploy/server/README-server.md).

Stand: 26.11.2026, abgeglichen mit Code und Konfiguration im Repository (nicht mit einem laufenden Server).
✅ umgesetzt · ⚠️ teilweise · ❌ nicht umgesetzt · 🔜 geplant

Wichtig zur Einordnung: Der Abschnitt „Sicherheit“ in `architektur.md` beschreibt den Zielzustand (u. a. „Anmeldung per OIDC“,
„CSP ohne Inline-Skripte“). Diese Seite beschreibt, was davon heute im Code steckt.

## Auf einen Blick

| Ebene | Stand in einem Satz |
|---|---|
| Netz | Eigener Server je Träger; ufw mit 80/443, SSH wahlweise nur aus einem Netz; Anwendung und PostgreSQL nur lokal bzw. im Docker-Netz. |
| Webserver (nginx) | TLS 1.2/1.3, HSTS, nosniff, Referrer-Policy, optional mTLS für Geräte; **kein `server_tokens off`, keine CSP, kein `limit_req`**. |
| Anwendung | Rechte im Dienst, Row-Level Security in PostgreSQL als zweite Linie, Antiforgery, EF Core; **keine CSP und kein Rate-Limit in der Anwendung**. |
| Anmeldung | Lokales Passwort mit TOTP als zweitem Faktor; OIDC/SAML im Konzept, **nicht im Code**. |
| Daten | **AES-256-GCM-Feldverschlüsselung** für Gesundheit/Notfall, Verbandbuch, Förder- und Beratungstexte sowie TOTP-Geheimnisse; Schlüssel außerhalb der Datenbank. Krankmeldungen sind **nicht** verschlüsselt. |
| Betrieb | Docker Compose (App + PostgreSQL 17), nächtliches `pg_dump` mit Rücksicherungsprobe, hash-verkettetes Protokoll; Logs nur lokal. |

## 1. Netz und Erreichbarkeit

| Punkt | Stand | Umsetzung / offen |
|---|---|---|
| Nur intern / VPN | ⚠️ | Nicht vorgesehen: Eltern-App und Portal brauchen Internetzugang. Für die Verwaltungsoberfläche wäre eine Beschränkung per `allow`/`deny` auf das Schulnetz möglich, ist aber nicht eingerichtet. |
| Host-Firewall | ✅/⚠️ | `deploy/server/schritte/05-firewall.sh`: `deny incoming`, 80/443 offen. SSH **nur dann** auf ein Netz beschränkt, wenn es beim Aufruf angegeben wird, sonst von überall. |
| Anwendung nur lokal | ✅ | Kestrel bzw. Container nur auf `127.0.0.1:<PORT>` (Deploy-Kit, `deploy/server/konfiguration.env`; liebler: 5083). |
| Datenbank nicht im Netz | ✅ | PostgreSQL ohne veröffentlichten Port, nur im Compose-Netz. |
| Proxy-Köpfe | ✅ | `X-Forwarded-*` und `X-Client-Zertifikat` gelten nur aus `Proxy:Netze`; nginx setzt `X-Client-Zertifikat` leer, außer unter `/geraet/`. |

## 2. Webserver (nginx)

| Punkt | Stand | Umsetzung / offen |
|---|---|---|
| TLS 1.2/1.3, HTTP → HTTPS | ✅ | `deploy/server/nginx/schulperfekt.conf`. |
| HSTS, nosniff, Referrer-Policy | ✅ | `schulperfekt.conf`. |
| CSP, X-Frame-Options | ❌ | Weder in nginx noch in der Anwendung gesetzt. |
| `server_tokens off` | ❌ | Fehlt in `schulperfekt.conf`. |
| Rate-Limit | ❌ | Kein `limit_req`; auch in der Anwendung kein Rate-Limiter und keine Anmeldebremse gefunden. |
| `client_max_body_size` | ✅ | 20 MB. |
| Gerätezertifikate (mTLS) | ✅ vorbereitet | `ssl_verify_client optional`, aktiv, sobald die Schul-CA hinterlegt ist. |

## 3. Anwendung

| Punkt | Stand | Umsetzung / offen |
|---|---|---|
| Rechte im Dienst | ✅ | `Rechtepruefer` je Tätigkeit und Datenkategorie; Lesezugriffe auf sensible Kategorien werden protokolliert. |
| Mandantentrennung | ✅ | Spalte `SchuleId` plus Row-Level Security (`schule_trennen`) als zweite Linie. |
| SQL-Injection, CSRF | ✅ | EF Core; Antiforgery (`Startkonfiguration.cs`). |
| Protokoll | ✅ | Nur Einfügen, Prüfsummenkette (NFA-14), eigene Verbindung. |

## 4. Anmeldung

| Verfahren | Stand | Umsetzung / offen |
|---|---|---|
| Lokales Passwort | ✅ | PBKDF2-SHA256 mit Salz, Vergleich in konstanter Zeit (`KontoDienst.cs`). |
| Zweiter Faktor TOTP | ✅ | RFC 6238; das TOTP-Geheimnis liegt verschlüsselt in der Datenbank. Rollen mit Freigaben brauchen den zweiten Faktor (FK-01 R6). |
| Einmalcode für Eltern | ✅ | Code nur als SHA-256. |
| OIDC/SAML (z. B. Landesportal, Entra ID) | 🔜 | Im Datenmodell vorgesehen (`Anmeldeverfahren` mit Art und externer Kennung), im Code nicht angebunden. |
| Testanmeldung | ✅ | Klick-Anmeldung nur in einer Lerninstanz bzw. im Schulungsbetrieb; `Anmeldung__Testanmeldung=true` in der Umgebungsdatei bricht das Ausrollen ab (Deploy-Kit, `VERBOTEN_MUSTER`). |
| Mehrere Verfahren je Instanz | 🔜 | Gemeinsamer Baustein für alle vier Systeme in Planung. |

## 5. Daten und Verschlüsselung

| Punkt | Stand | Umsetzung / offen |
|---|---|---|
| Feldverschlüsselung | ✅ | AES-256-GCM in der Anwendung (`Schluesseldienst` in `Infrastructure/Betrieb/Grunddienste.cs`), Spalten als `bytea`. Details: [Fachkonzept 00, Feldverschlüsselung](spezifikation/fachkonzepte/00-grundlagen.md#feldverschlüsselung-technik-und-schlüssel). |
| Was verschlüsselt ist | ⚠️ | Gesundheits- und Notfallangaben (`GesundheitDienst`), Unfälle/Verbandbuch (`UnfallDienst`), Texte der Förderplanung (`FoerderDienst`), Beratungsnotizen (`BeratungDienst`), TOTP-Geheimnisse. **Nicht** verschlüsselt: Krankmeldungen samt Bemerkung (`KommunikationDienst`) und sonderpädagogische Angaben (`SonderpaedagogikDienst`). |
| Schlüsselverwaltung | ⚠️ | Ein Schlüssel für alle Felder und alle Schulen, keine Schlüsselversion, keine Rotation. |
| Sicherungen verschlüsselt | ❌ | `pg_dump`-Dateien liegen unverschlüsselt (0600, root) in `/var/backups/schulperfekt`; verschlüsselte Felder bleiben darin verschlüsselt. |

## 6. Betrieb

| Punkt | Stand | Umsetzung / offen |
|---|---|---|
| Auslieferung | ✅ | Gemeinsames Deploy-Kit (seit 28.11.2026, wie ProfOMat, FraktionPerfekt, VhsPerfekt): nativ mit vorhandener ASP.NET-Core-Runtime 11, self-contained oder als Container; PostgreSQL 17 als eigener Container; Prüflauf, Sicherung mit Rücksicherungsprobe, Beobachtung und automatischer Rückweg. |
| Datenbankschema | ⚠️ | `EnsureCreated` mit Prüfwert, **keine EF-Migrationen** (laut NFA-17 ab dem Produktivbetrieb). |
| Sicherung | ✅ | Nächtlich `pg_dump` (14 Tage, 8 Wochen), SHA-256, Rücksicherungsprobe, Stand unter „Betriebsstand“. |
| Patch-Management | ⚠️ | Neues Abbild bei jedem Ausrollen; Ubuntu-Updates und NuGet-Prüfung nicht automatisiert. |
| Logs und Monitoring | ⚠️ | Serilog-Dateien (30 Tage) im Datenvolume und Container-Ausgabe. `/gesund` antwortet statisch, ohne Datenbankprüfung. Kein zentraler Log-Server, keine Metriken. |

## Nächste Schritte

1. CSP und Sicherheitsheader wie in VhsPerfekt, Rate-Limit und Anmeldebremse, `server_tokens off`.
2. OIDC/SAML neben Passwort + TOTP, je Instanz freischaltbar.
3. Feldverschlüsselung auf alle Felder der Kategorie „besonders“ ausdehnen, Schlüsselversion und Rotation.
4. EF-Migrationen, verschlüsselte Sicherungen, Log-Versand und Metriken.
