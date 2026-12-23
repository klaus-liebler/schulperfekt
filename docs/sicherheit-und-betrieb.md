# SchulPerfekt – Sicherheit und Betrieb

> **Für Technik, Datenschutz und IT-Betrieb des Schulträgers.** Zielbild, Anforderungen und Präsentation stehen gemeinsam für
> alle Systeme auf Basis von coreperfect:
> [Präsentation (PDF)](https://github.com/klaus-liebler/coreperfect/blob/main/docs/praesentation/sicherheit-datenschutz-betrieb/sicherheit-datenschutz-betrieb.pdf) ·
> [Zielbild](https://github.com/klaus-liebler/coreperfect/blob/main/docs/sicherheit-und-betrieb/zielbild.md) ·
> [Anforderungen WK-…](https://github.com/klaus-liebler/coreperfect/blob/main/docs/sicherheit-und-betrieb/anforderungen.md).
> Diese Seite nennt nur, was in SchulPerfekt anders ist (Systemprofil), und wie weit das Zielbild umgesetzt ist (Ist-Stand).
> Architektur: [architektur.md](spezifikation/architektur.md), Servereinrichtung: [README-server.md](../deploy/server/README-server.md).

## Systemprofil

| Punkt | In SchulPerfekt |
|---|---|
| Öffentliche Teile (WK-106) | Elternportal und Eltern-App, PWA für Lehrkräfte und Kinder, Geräteanmeldung, Anmeldung |
| Typischer Identitätsdienst | Identitätsdienst des Landes (z. B. LOGINEO NRW, soweit angebunden) oder des Schulträgers (Entra ID, Keycloak); Eltern per Zugangsbrief |
| Privilegierte Rollen (WK-308) | Schulleitung, Vertretungsplanung, Stundenplanung, Systemverwaltung (FK-01 R6) |
| Vier-Augen-Schritte (WK-314) | Löschläufe, Exporte, Aufnahmeentscheidungen, Zahlungsfreigaben |
| Mandanten (WK-402) | mehrere Schulen je Installation, getrennt durch Spalte `SchuleId` und Row-Level Security |
| Besonders schutzbedürftige Daten (WK-401, WK-403) | Gesundheits- und Notfallangaben, Verbandbuch, Krankmeldungen, Förder- und Beratungstexte, sonderpädagogischer Förderbedarf |
| Löschfristen nach (WK-409) | SchulG NRW, VO-DV I und II (Landesprofil) |
| Freigeschaltete Fremddienste (WK-107) | keine (Cloud-KI nur mit pseudonymisierten Daten und nur nach Freischaltung, FK-10) |
| Zusätzlich | Gerätezertifikate (mTLS) für Schulgeräte; Signatur ausgehender Dokumente (NFA-19) |

## Ist-Stand

Stand: 03.12.2026, abgeglichen mit Code und Konfiguration im Repository (nicht mit einem laufenden Server).
✅ umgesetzt · ⚠️ teilweise · ❌ nicht umgesetzt. Lücken stehen als NFA-22 bis NFA-29 in den
[nichtfunktionalen Anforderungen](spezifikation/anforderungen/08-nichtfunktionale-anforderungen.md#sicherheit-und-betrieb-umsetzung-des-zielbilds).

### 1. Infrastruktur

| Nr. | Stand | Umsetzung / offen |
|---|---|---|
| WK-101 | ✅ | Deploy-Kit aus coreperfect, eigene Dateien in `deploy/server`: framework, self-contained, docker. |
| WK-102 | ✅ | PostgreSQL 17 im eigenen Container, kein veröffentlichter Port. |
| WK-103 | ✅ | Kestrel bzw. Container nur auf `127.0.0.1`. |
| WK-104 | ✅ | `X-Forwarded-*` und `X-Client-Zertifikat` nur aus `Proxy:Netze`. |
| WK-105 | ✅ | nginx-Vorlagen (`deploy/server/nginx/`) und Einrichtungsskript. |
| WK-106 | ❌ | Keine Netzbeschränkung in der Anwendung. → NFA-22 |
| WK-107 | ✅ | Keine Telemetrie, keine Herstellerverbindung. |
| Gerätezertifikate | ✅ vorbereitet | `ssl_verify_client optional`, aktiv, sobald die Schul-CA hinterlegt ist; die Anwendung prüft, dass Token und Zertifikat zusammenpassen. |

### 2. Webschutz

| Nr. | Stand | Umsetzung / offen |
|---|---|---|
| WK-201 | ⚠️ | HSTS nur in der nginx-Vorlage, nicht in der Anwendung. → NFA-23 |
| WK-202 | ❌ | Keine CSP und kein `frame-ancestors` in der Anwendung; nosniff und Referrer-Policy nur in nginx. → NFA-23 |
| WK-203 | ❌ | Kein Rate-Limiter in der Anwendung. → NFA-23 |
| WK-204 | ✅ | Anmeldebremse je IP und Kennung (`CorePerfect.Sicherheit`). |
| WK-205 | ✅ | EF Core mit Parametern, Antiforgery. |
| WK-206 | ⚠️ | Uploads mit Größenlimit, Dateisignatur teilweise geprüft; Formelschutz für CSV und DTD-Sperre für XML nicht gefunden. → NFA-23 |
| WK-207 | ⚠️ | TLS 1.2/1.3 und Umleitung in der Vorlage; `server_tokens off` und `limit_req` fehlen in `schulperfekt.conf`. → NFA-23 |

### 3. Anmeldung und Rechte

| Nr. | Stand | Umsetzung / offen |
|---|---|---|
| WK-301 | ✅ | ASP.NET Core Identity über den Baustein `CorePerfect.Sicherheit` (`AddAnmeldung` in `Startkonfiguration.cs`); systemeigen nur `Zugang/SchulPerfektBruecke.cs`. |
| WK-302 | ✅ | `Anmeldung:Verfahren` (Saml, Oidc, Passwort, Passkey), getrennte Kacheln. |
| WK-303 | ✅ | Sustainsys.Saml2 (`CorePerfect.Sicherheit`). Nicht gegen den Identitätsdienst des Landes geprüft. |
| WK-304 | ✅ | OpenID Connect mit Code-Flow. Nicht gegen einen echten Anbieter geprüft. |
| WK-305 | ✅ | Mindestlänge 12; Zugangsbrief-Codes nur als SHA-256. |
| WK-306 | ✅ | Identity-Sperre nach Fehlversuchen. |
| WK-307 | ✅ | TOTP mit Wiederherstellungscodes; Geheimnis verschlüsselt. |
| WK-308 | ✅ | Pflicht für die privilegierten Rollen laut Systemprofil (`SchulPerfektBruecke.PflichtZumZweitenFaktor`). |
| WK-309 | ✅ | Passkeys mit Nutzerprüfung im Gerät. |
| WK-310 | ✅ | `Anmeldung:MfaBeiSsoVerlangen`. |
| WK-311 | ✅ | Sicherheitsstempel, Prüfung jede Minute. |
| WK-312 | ✅ | Klick-Anmeldung nur in Lerninstanz, Schulungsbetrieb und Entwicklung; das Ausrollen bricht bei eingeschalteter Testanmeldung ab. |
| WK-313 | ✅ | `Rechtepruefer` je Tätigkeit und Datenkategorie im Dienst. |
| WK-314 | ⚠️ | Vier-Augen-Prinzip für Aufnahme und Zahlungsfreigaben; für Löschläufe und Exporte nicht gefunden. → NFA-24 |
| WK-315 | ⚠️ | Passwortkonto mit TOTP möglich, aber kein ausgewiesenes Notfallkonto. → NFA-24 |
| WK-316 | ❌ | Kein Einrichtungscode für das erste Konto. → NFA-24 |
| WK-317 | ✅ | Zugangsbrief mit Einmalcode für Eltern (`KontoDienst`). |

### 4. Daten

| Nr. | Stand | Umsetzung / offen |
|---|---|---|
| WK-401 | ✅ | Datenkategorien im Rechtemodell; Lesezugriffe auf sensible Kategorien werden protokolliert. |
| WK-402 | ✅ | Row-Level Security (`schule_trennen`) auf allen Tabellen mit `SchuleId`, eigene Datenbankrolle der Anwendung. |
| WK-403 | ⚠️ | AES-256-GCM (`Schluesseldienst` in `Infrastructure/Betrieb/Grunddienste.cs`) für Gesundheit und Notfall, Verbandbuch, Förder- und Beratungstexte, TOTP-Geheimnisse. **Nicht** verschlüsselt: Krankmeldungen samt Bemerkung, sonderpädagogische Angaben. → NFA-25 |
| WK-404 | ❌ | Ein Schlüssel für alle Felder und Schulen, ohne Schlüsselversion und Rotation, kein Schlüssel je Schule. → NFA-25 |
| WK-405 | ⚠️ | Schlüssel aus Konfiguration bzw. `feldschluessel.txt` im Datenordner, nicht als systemd-Credential bzw. Docker Secret. → NFA-25 |
| WK-406 | ✅ | `pg_dump` nachts und vor jedem Update, `age`-Verschlüsselung und Kopie außer Haus per Konfiguration (Kit). |
| WK-407 | ✅ | Rücksicherungsprobe bei jeder Sicherung, Stand unter „Betriebsstand“. |
| WK-408 | ⚠️ | Keine Gesamtauskunft nach Art. 15 auf Knopfdruck gefunden. → NFA-26 |
| WK-409 | ⚠️ | Löschfristen nur in einzelnen Modulen (Campus, Telefonie), kein allgemeiner Löschlauf. → NFA-26 |
| WK-410 | ✅ | Pseudonyme aus dem Hash der Id (NFA-20). |

### 5. Betrieb

| Nr. | Stand | Umsetzung / offen |
|---|---|---|
| WK-501 | ✅ | Deploy-Kit mit Prüfphase, Sicherung, Countdown und Rückweg. Kit aus coreperfect (Submodul `extern/coreperfect`), hier nur die eigenen Dateien. |
| WK-502 | ⚠️ | `EnsureCreated` mit Prüfwert, keine EF-Migrationen (NFA-17: ab dem ersten Produktivbetrieb). |
| WK-503 | ✅ | systemd-Härtung bzw. Container ohne Root (Kit). |
| WK-504 | ✅ | SHA-256 und SBOM je Paket. |
| WK-505 | ⚠️ | Neues Abbild bei jedem Ausrollen; Abhängigkeitsprüfung nicht in der CI. → NFA-27 |
| WK-506 | ⚠️ | Serilog-Dateien und Container-Ausgabe; kein JSON-Format. → NFA-27 |
| WK-507 | ❌ | Kein OpenTelemetry. → NFA-27 |
| WK-508 | ❌ | Kein `/metrics`. → NFA-27 |
| WK-509 | ❌ | `/gesund` antwortet statisch, ohne Datenbankprüfung. → NFA-27 |
| WK-510 | ⚠️ | Testanmeldung wird beim Ausrollen geprüft; keine allgemeine Meldung von Lockerungen beim Start. → NFA-28 |

### 6. Audit

| Nr. | Stand | Umsetzung / offen |
|---|---|---|
| WK-601 | ⚠️ | Protokoll nur anfügend mit Prüfsummenkette (NFA-14), eigene Verbindung; kein getrenntes Sicherheitsprotokoll. → NFA-28 |
| WK-602 | ❌ | → NFA-28 |
| WK-603 | ❌ | Keine Rolle „Revision“. → NFA-28 |
| WK-604 | ❌ | Kein Sicherheitsbericht. → NFA-28 |
| WK-605 | ❌ | Rollen-Rechte-Matrix nicht aus dem Code erzeugt. → NFA-28 |
| WK-606 | ✅ | `deploy/server/werkzeuge/pruefer-konto.sh`. |
| WK-607 | ❌ | Kein `security.txt`. → NFA-28 |
| WK-608 | ⚠️ | DSFA je Modul vorbereitet (NFA-08); TOM und ASVS-Checkliste fehlen. → NFA-28 |
