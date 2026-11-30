# Schnittstellen

Alle Schnittstellen laufen über austauschbare Adapter; in frühen Phasen als Mocks mit realistischem Datenformat (Vorgehen wie VhsPerfekt).

| Partner | Richtung | Inhalt | Format/Weg | Phase |
| --- | --- | --- | --- | --- |
| Landesprogramm Schulverwaltung (NRW: SchILD-NRW; BW: ASV-BW) | beidseitig | Stammdaten, Laufbahn, Noten, Statistik | Import/Export der Landesschnittstelle ⚑ prüfen | 0 |
| Amtliche Statistik | Export | Stichtagsdaten, Unterrichtsausfall | Landesformat, XSchule ⚑ prüfen | 2 |
| Stundenplanprogramme (Untis u. a.) | Import, später Export | Unterricht, Räume, Zeitraster, Vertretungen | Untis-Export (XML/GPU) ⚑ prüfen | 1 |
| Identitätsanbieter (landesweite Dienste ⚑ prüfen, Träger-AD, eigener IdP) | beidseitig | Anmeldung, Konten, Gruppen | OIDC, SAML, LDAP, SCIM | 0 |
| Lernplattformen (Moodle, LOGINEO LMS) | Export | Kurse, Mitglieder | LTI 1.3, OneRoster, Moodle-API | 3 |
| Alarmsysteme / Alarm-Apps | Eingang und Ausgang | Alarmauslösung, Lagebild-Link | Webhook/REST | 2 |
| Unfallkasse | Export | Unfallanzeige | Formular/elektronischer Weg ⚑ prüfen | 2 |
| Gesundheitsamt | Export | Meldungen (Masern, meldepflichtige Krankheiten) | Formular ⚑ prüfen | 3 |
| Mensa-Anbieter | beidseitig | Bestellungen, Abmeldungen | REST/CSV | 3 |
| Android-Geräte (eigene SchulPerfekt-Geräte-App) | beidseitig | Richtlinien, Befehle, Gerätestatus | eigene verschlüsselte Verbindung, Android Enterprise als Device Owner | 3 |
| Gebäudeleittechnik | Export | Raumbelegung | MQTT/REST-Gateway | 4 |
| Kalender | Export | Stundenplan, Termine | iCal/CalDAV | 1 |
| Übersetzung, KI | beidseitig | Texte, Planungsdaten (pseudonymisiert) | Adapter | 1 |
| Haushalt des Trägers, Bank | Export | Buchungen, Zahlungen | CSV, camt.053 | 3 |
| Offene API von SchulPerfekt | beidseitig | alle Fachobjekte nach Rechten | REST + Webhooks, dokumentiert | 1 |
