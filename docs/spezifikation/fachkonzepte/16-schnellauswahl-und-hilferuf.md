# FK-16 Schnellauswahl und Hilferuf

Stand: 24.11.2026 · Entwurf 1 (Idee von Klaus, 24.11.2026)

## Kurzfassung

Im Sekretariat und bei der Schulleitung kommt vieles **jetzt** an: ein Anruf („Noah ist krank“, „Herr Hansen kommt heute nicht“), eine Kollegin
steht in der Tür („In der 2b eskaliert es“), ein Kind ist gestürzt, im schlimmsten Fall eine Bedrohung. Dafür gibt es überall in der
Verwaltung die **Schnellauswahl**: Schaltfläche „⚡ Schnell“ oder Taste <kbd>F8</kbd>, nummerierte Punkte, **Ziffer drücken** (<kbd>1</kbd> …), mit voller
Eingabeunterstützung erfassen. Was automatisch viele Menschen alarmiert, fragt vorher **ein letztes Mal** – auf rotem Vollbild mit großer
„Ja“- und kleiner „Nein“-Schaltfläche. Neu ist der **Hilferuf**: „Lehrkraft braucht Unterstützung“ bzw. „medizinischer Notfall“ ruft die
Zuständigen per Push und roter Leiste, wer kommt, meldet sich mit „Ich komme“.

## Bezug

- Neue Anforderungen FA-3232 bis FA-3234 (Modul 32), FA-1223 bis FA-1226 (Modul 12); nutzt FA-801 ff. (Krankmeldung), FA-401 ff. (Abwesenheit),
  FA-1203 ff. (Lagebild), Ganztag (Abholung)
- Benachbart: [FK-07](07-klassenbuch-und-anwesenheit.md), [FK-08](08-krankmeldung-und-elternkommunikation.md), [FK-06](06-vertretungsplanung.md), [FK-11](11-bedienhilfen.md)

## Punkte der Schnellauswahl

| Nr. | Punkt | Was passiert | Sicherheitsabfrage |
| --- | --- | --- | --- |
| 1 | Krankmeldung | eine Eingabe für **Kind, Lehrkraft oder Personal**; SchulPerfekt erkennt an der Zugehörigkeit, was gemeint ist (Kind: Klassenbuch, Ganztag, Klassenleitung; Beschäftigte: Abwesenheit mit Vertretungsvorschlag) | nein |
| 2 | Medizinischer Notfall | Hilferuf an Ersthelfer/innen, Schulleitung, Krisenteam | **ja (rot)** |
| 3 | Lehrkraft braucht Unterstützung | Hilferuf an Schulleitung und Krisenteam | **ja (rot)** |
| 4 | Bedrohung / Amok – Einschließen | Notfall-Lage „Einschließen“ auslösen, Lagebild öffnet sich | **ja (rot)** |
| 5 | Räumung (Feuer, Gas) | Notfall-Lage „Räumung“ auslösen, Lagebild öffnet sich | **ja (rot)** |
| 6 | Abholung heute anders | Ganztag: fehlt, geht allein, andere Zeit, andere Person | nein |

## Regeln

- **R1** Die Schnellauswahl steht Sekretariat und Schulleitung auf jeder Seite der Verwaltung zur Verfügung (Schaltfläche und <kbd>F8</kbd>; das Tastenkürzel steht
  auf der Schaltfläche und im Hinweis beim Darüberfahren). Die Punkte sind fest nummeriert, damit die Hand sie lernt.
- **R2** Hilferufe gehen an vergebene Rollen: Unterstützung → Schulleitung, Krisenteam; medizinischer Notfall → zusätzlich **Ersthelfer/in** (neue
  vergebene Rolle). Push an alle Gerufenen, rote Leiste in der Verwaltung für Gerufene und Auslösende, bis jemand „Erledigt“ meldet.
- **R3** „Ich komme“ darf nur, wer gerufen wurde; der Erste steht für alle sichtbar dran. „Erledigt“ melden Auslösende, Übernehmende oder die Schulleitung.
- **R4** Krankmeldung: Kinder und Beschäftigte werden gleich bedient; die Unterscheidung trifft SchulPerfekt, nicht die Person am Telefon.
- **R5** Alles, was ohne weiteres Zutun viele Menschen alarmiert (Hilferuf, Lage), fragt vorher auf **rotem Vollbild**: große Schaltfläche „Ja“,
  kleine „Nein“, <kbd>Esc</kbd> = Nein, nichts vorausgewählt. Die Frage nennt Ort und Folgen.
- **R6** SchulPerfekt ersetzt weder Notruf (112/110) noch Alarmanlage; die Schnellauswahl sagt das an der Stelle, an der es zählt.

## Datenmodell

| Gegenstand | Angaben | Zeitlichkeit |
| --- | --- | --- |
| Hilferuf | Schule, Art (Unterstützung, medizinischer Notfall), Ort (Text), Anlass (ohne Diagnose), ausgelöst um/von, übernommen von/um, erledigt um, Vorgang | Ereignis |
| Rollenvergabe „Ersthelfer/in“ | wie alle vergebenen Rollen (bitemporal) | bitemporal |

## Grenzfälle

- **Niemand ist Ersthelfer/in:** der medizinische Hilferuf erreicht Schulleitung und Krisenteam; die Rollenvergabe sollte zu Schuljahresbeginn geprüft werden ⚑.
- **Zwei Personen tippen gleichzeitig „Ich komme“:** die erste Übernahme gilt, die zweite sieht, wer schon unterwegs ist.
- **Lage läuft schon:** Punkt 4/5 zeigt die laufende Lage statt eine zweite auszulösen (wie im Lagebild).
- **Krankmeldung für eine Person ohne Zugehörigkeit als Kind oder Beschäftigte (z. B. Elternteil):** erklärt abgelehnt.
