# Modul 1 – Identität, Konten und Rechte

Modul 1 der [Anforderungen](../README.md). Anwendungsfälle (UC-1nn) und funktionale Anforderungen (FA-1nn).

## Anwendungsfälle

Jeder Anwendungsfall nennt den Folgeschritt, den das System danach anbietet (Bedienregel aus VhsPerfekt: „Folgeschritte anbieten“).


| ID | Anwendungsfall | Hauptakteur | Angebotener Folgeschritt | Phase |
| --- | --- | --- | --- | --- |
| UC-101 | Konten für neue Schüler/innen und Lehrkräfte automatisch aus den Stammdaten anlegen | System | Zugangsbriefe (mit QR-Code) drucken | 0 |
| UC-102 | Eltern registrieren sich mit Einladungscode und werden ihren Kindern zugeordnet | Eltern | Benachrichtigungswege und Sprache wählen | 0 |
| UC-103 | Anmeldung über Single Sign-On (Schul-Login, LOGINEO, Träger-AD) | alle | zuletzt genutzte Ansicht öffnen | 0 |
| UC-104 | Rolle zeitlich befristet vergeben (Klassenleitung, Krisenteam, Vertretung der Schulleitung) | Schulleitung | betroffene Person informieren | 0 |
| UC-105 | Passwort zurücksetzen durch Lehrkraft für die eigene Klasse (Kinder ohne E-Mail) | Lehrkraft | neuen Zugangsbrief drucken | 0 |
| UC-106 | Konto bei Abgang sperren, Daten nach Frist löschen | System | Löschprotokoll prüfen | 0 |
| UC-107 | Übergang der Elternrechte bei Volljährigkeit | System | Schüler/in und Eltern informieren | 1 |

## Funktionale Anforderungen



| ID | Anforderung | Prio | Phase |
| --- | --- | --- | --- |
| FA-101 | Anmeldung per OIDC/SAML (Schul-IdP, landesweite Identitätsdienste wie LOGINEO NRW ⚑ prüfen bzw. in BW ⚑ prüfen, Träger-AD) und lokal mit Passwort + zweitem Faktor für Beschäftigte | Muss | 0 |
| FA-102 | SchulPerfekt kann selbst Identitätsanbieter (OIDC) für angebundene Dienste sein (Lernplattform, Videokonferenz, Bibliothek) | Soll | 1 |
| FA-103 | Konten, Gruppen (Klasse, Kurs, Fachschaft, Jahrgang, Gremium) und Rollen entstehen automatisch aus Stammdaten und Stundenplan und folgen Änderungen | Muss | 0 |
| FA-104 | Rollen und Gruppenmitgliedschaften sind zeitlich gültig (von/bis) und historisiert | Muss | 0 |
| FA-105 | Rechte bestehen aus Rolle × Bereich (Klasse, Kurs, Jahrgang, Gebäude) × Datenkategorie; Prüfung immer im Dienst, nicht nur in der Oberfläche | Muss | 0 |
| FA-106 | Eltern-Kind-Verknüpfung mit Sorgerechtsstatus; ein Elternkonto für mehrere Kinder, auch an mehreren Schulen derselben Installation | Muss | 0 |
| FA-107 | Zugangsbriefe mit QR-Code und Einmalcode; Passwortrücksetzung durch berechtigte Lehrkraft für jüngere Kinder | Muss | 0 |
| FA-108 | Elternrechte gehen mit Volljährigkeit automatisch über; Eltern behalten nur, was rechtlich zulässig und freigegeben ist ⚑ prüfen | Muss | 1 |
| FA-109 | Befristete, protokollierte Freigaben für Externe (Einmal-Link, Ablaufdatum, Zweckangabe) | Soll | 2 |
| FA-110 | „Notfallzugriff“ (Break-Glass) auf gesperrte Daten mit Begründung, sofortiger Benachrichtigung der Schulleitung und Protokoll | Muss | 2 |
| FA-111 | Gastzugänge ohne Konto für eng begrenzte Zwecke (Video-Sprechstunde, Dateifreigabe, Audience Response, Helferliste) mit Ablauf und ohne Zugriff auf Personendaten | Soll | 2 |
