using SchulPerfekt.Domain.Identitaet;

using CorePerfect.Sprache;

namespace SchulPerfekt.Web.Components.Layout;

/// <summary>Ein Punkt des Hauptmenüs; <see cref="Gesperrt"/> = Grund, warum die Person ihn nicht öffnen darf (sonst <c>null</c>).</summary>
public sealed record Menuepunkt(string Gruppe, string Titel, string Ziel, string? Gesperrt, int? Nummer = null);

/// <summary>
/// Hauptmenü (eine Quelle für <see cref="Hauptlayout"/> und die Befehlssuche aus coreperfect, <see cref="SchulPerfektBefehle"/>). Die Freigabe
/// hängt an den eigenen Rollen; angezeigt wird nach Gruppen in der Reihenfolge ihres ersten Auftretens (<see cref="InMenueReihenfolge"/>).
/// Jeder Punkt hat eine feste Nummer für Alt+Nummer (Alt halten, Ziffern tippen, loslassen) – fest vergeben, nicht aus der Reihenfolge
/// errechnet: 1–10 die häufigsten (Heute, Noten), 11–19 weitere Heute, 21–39 Unterricht, 41–59 Schule, 61–69 Haus, 71–79 Sicherheit,
/// 81–89 Kommunikation, 90–99 Jahresplanung, 101–109 Außen, 111–119 Betrieb, 121–129 Persönlich, 190 Entwicklung.
/// Nummern nie umnummerieren, nur neue vergeben.
/// </summary>
public static class Hauptmenue
{
    // Gruppe und Titel bleiben deutsch (Schlüssel der Sprachpakete, angezeigt über T[…]); der Grund einer Sperre kommt übersetzt.
    private static Texte T => Texte.Aktuell;

    /// <param name="hatEine">Ob die Person mindestens eine der Rollen hat.</param>
    /// <param name="testanmeldung">Entwicklung: Postfach (Mock) zeigen.</param>
    public static IReadOnlyList<Menuepunkt> Punkte(Func<Rolle[], bool> hatEine, bool testanmeldung)
    {
        ArgumentNullException.ThrowIfNull(hatEine);
        bool Hat(params Rolle[] r) => hatEine(r);
        string? Nur(string wer, params Rolle[] r) => Hat(r) ? null : T["Nur für {0}.", T[wer]];
        var verwaltung = Nur(Texte.N("Sekretariat und Schulleitung"), Rolle.Schulleitung, Rolle.Sekretariat);
        var lehrkraft = Nur(Texte.N("Lehrkräfte"), Rolle.Lehrkraft, Rolle.Schulleitung);
        List<Menuepunkt> punkte =
        [
            new Menuepunkt(Texte.N("Heute"), Texte.N("Was als Nächstes?"), "", null, 1),
            new Menuepunkt(Texte.N("Heute"), Texte.N("Aufgaben"), "aufgaben", null, 2),
            new Menuepunkt(Texte.N("Heute"), Texte.N("Tagesplan"), "tagesplan", null, 3),
            new Menuepunkt(Texte.N("Heute"), Texte.N("Vertretung"), "vertretung", Nur(Texte.N("Vertretungsplanung und Schulleitung"), Rolle.Vertretungsplanung, Rolle.Schulleitung), 4),
            new Menuepunkt(Texte.N("Heute"), Texte.N("Klassenbuch"), "klassenbuch", lehrkraft, 5),
            new Menuepunkt(Texte.N("Heute"), Texte.N("Bildschirme"), "bildschirme", lehrkraft, 6),
            new Menuepunkt(Texte.N("Heute"), Texte.N("Krankmeldungen"), "krankmeldungen", Nur(Texte.N("Sekretariat, Klassenleitungen und Schulleitung"), Rolle.Sekretariat, Rolle.Schulleitung, Rolle.Klassenleitung), 7),
            new Menuepunkt(Texte.N("Unterricht"), Texte.N("Noten und Kompetenzen"), "leistung", lehrkraft, 10),
            new Menuepunkt(Texte.N("Unterricht"), Texte.N("Zeugnisse"), "zeugnisse", lehrkraft, 21),
            new Menuepunkt(Texte.N("Unterricht"), Texte.N("Portfolio und Wettbewerbe"), "portfolio", lehrkraft, 22),
            new Menuepunkt(Texte.N("Unterricht"), Texte.N("Schulsport"), "sport", lehrkraft, 23),
            new Menuepunkt(Texte.N("Unterricht"), Texte.N("Unterrichts-Apps"), "unterrichts-apps", lehrkraft is null || Hat(Rolle.Paedagogik, Rolle.Systemverwaltung) ? null : lehrkraft, 24),
            new Menuepunkt(Texte.N("Unterricht"), Texte.N("Kurswahl (Oberstufe)"), "kurswahl", Nur(Texte.N("Oberstufe: Schülerinnen und Schüler, Stufenleitung, Beratung, Koordination"), Rolle.Schueler, Rolle.Klassenleitung, Rolle.Beratung, Rolle.Koordination, Rolle.Schulleitung), 25),
            new Menuepunkt(Texte.N("Unterricht"), Texte.N("Wahlen (AG, Projekt)"), "wahlen", Nur(Texte.N("Schülerinnen und Schüler, Klassen- und Stufenleitungen"), Rolle.Schueler, Rolle.Klassenleitung, Rolle.Beratung, Rolle.Koordination, Rolle.Schulleitung), 26),
            new Menuepunkt(Texte.N("Heute"), Texte.N("Ganztag"), "ganztag", Nur(Texte.N("Ganztag, Sekretariat und Schulleitung"), Rolle.Paedagogik, Rolle.Sekretariat, Rolle.Schulleitung), 8),
            new Menuepunkt(Texte.N("Schule"), Texte.N("Arbeitsschutz und Ausbildung"), "arbeitsschutz", Nur(Texte.N("Beschäftigte"), Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat, Rolle.Haustechnik), 41),
            new Menuepunkt(Texte.N("Schule"), Texte.N("Förderverein"), "foerderverein", Nur(Texte.N("den Vorstand des Fördervereins (eigener Bereich, auch nicht für die Schulleitung)"), Rolle.Foerderverein), 42),
            new Menuepunkt(Texte.N("Schule"), Texte.N("Finanzen"), "finanzen", Nur(Texte.N("Beschäftigte"), Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat), 43),
            new Menuepunkt(Texte.N("Schule"), Texte.N("Personal"), "personal", Nur(Texte.N("Beschäftigte"), Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat), 44),
            new Menuepunkt(Texte.N("Haus"), Texte.N("Räume und Buchung"), "raeume", null, 61),
            new Menuepunkt(Texte.N("Haus"), Texte.N("Mängel und Prüffristen"), "maengel", null, 62),
            new Menuepunkt(Texte.N("Haus"), Texte.N("Schlüssel"), "schluessel", Nur(Texte.N("Haustechnik, Sekretariat und Schulleitung"), Rolle.Haustechnik, Rolle.Sekretariat, Rolle.Schulleitung), 63),
            new Menuepunkt(Texte.N("Heute"), Texte.N("Schulbegleitung"), "schulbegleitung", Nur(Texte.N("Schulbegleitungen, Sekretariat und Schulleitung"), Rolle.Schulbegleitung, Rolle.Sekretariat, Rolle.Schulleitung), 9),
            new Menuepunkt(Texte.N("Haus"), Texte.N("Empfang und Campus"), "campus", Nur(Texte.N("Beschäftigte"), Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Sekretariat, Rolle.Schulleitung, Rolle.Haustechnik), 64),
            new Menuepunkt(Texte.N("Haus"), Texte.N("Mensa"), "mensa", Nur(Texte.N("Sekretariat, Ganztag und Schulleitung"), Rolle.Sekretariat, Rolle.Paedagogik, Rolle.Schulleitung), 65),
            new Menuepunkt(Texte.N("Haus"), Texte.N("Fundbüro"), "fundbuero", Nur(Texte.N("Beschäftigte"), Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Sekretariat, Rolle.Schulleitung, Rolle.Haustechnik), 66),
            new Menuepunkt(Texte.N("Haus"), Texte.N("Ausleihe"), "ausleihe", Nur(Texte.N("Beschäftigte"), Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Sekretariat, Rolle.Schulleitung), 67),
            new Menuepunkt(Texte.N("Sicherheit"), Texte.N("Beratung und Kinderschutz"), "beratung", Nur(Texte.N("Beschäftigte"), Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Beratungsteam, Rolle.Schulleitung, Rolle.Sekretariat), 71),
            new Menuepunkt(Texte.N("Sicherheit"), Texte.N("Beschwerden"), "beschwerden", Nur(Texte.N("Beschäftigte"), Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat), 72),
            new Menuepunkt(Texte.N("Unterricht"), Texte.N("Feedback"), "feedback", Nur(Texte.N("Lehrkräfte"), Rolle.Lehrkraft, Rolle.Schulleitung), 27),
            new Menuepunkt(Texte.N("Sicherheit"), Texte.N("Wohlbefinden"), "wohlbefinden", Nur(Texte.N("Klassenleitungen, Beratungsteam und Schulleitung"), Rolle.Klassenleitung, Rolle.Beratungsteam, Rolle.Schulleitung), 73),
            new Menuepunkt(Texte.N("Sicherheit"), Texte.N("Notfall und Lagebild"), "notfall", Nur(Texte.N("Beschäftigte"), Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat, Rolle.Krisenteam), 74),
            new Menuepunkt(Texte.N("Sicherheit"), Texte.N("Verbandbuch"), "verbandbuch", Nur(Texte.N("Beschäftigte"), Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat), 75),
            new Menuepunkt(Texte.N("Kommunikation"), Texte.N("Nachrichten"), "nachrichten", lehrkraft is null || verwaltung is null ? null : T["Nur für Beschäftigte."], 81),
            new Menuepunkt(Texte.N("Kommunikation"), Texte.N("Monitore und Schwarzes Brett"), "monitore", Nur(Texte.N("Sekretariat, Schulleitung und Systemverwaltung"), Rolle.Sekretariat, Rolle.Schulleitung, Rolle.Systemverwaltung), 82),
            new Menuepunkt(Texte.N("Kommunikation"), Texte.N("Telefon"), "telefon", Nur(Texte.N("Sekretariat und Schulleitung"), Rolle.Sekretariat, Rolle.Schulleitung), 83),
            new Menuepunkt(Texte.N("Kommunikation"), Texte.N("Öffentlichkeitsarbeit"), "oeffentlichkeit", Nur(Texte.N("Sekretariat, Schulleitung und Koordination"), Rolle.Sekretariat, Rolle.Schulleitung, Rolle.Koordination), 84),
            new Menuepunkt(Texte.N("Kommunikation"), Texte.N("Beurlaubungen"), "beurlaubungen", Nur(Texte.N("Klassenleitungen und Schulleitung"), Rolle.Klassenleitung, Rolle.Schulleitung, Rolle.Sekretariat), 85),
            new Menuepunkt(Texte.N("Schule"), Texte.N("Personen"), "personen", verwaltung is null || Hat(Rolle.Klassenleitung) ? null : verwaltung, 45),
            new Menuepunkt(Texte.N("Schule"), Texte.N("Neuaufnahme"), "personen/neu", verwaltung, 46),
            new Menuepunkt(Texte.N("Schule"), Texte.N("Import (SchILD)"), "personen/import", verwaltung, 47),
            new Menuepunkt(Texte.N("Schule"), Texte.N("Schuljahr und Kalender"), "schuljahr", Nur(Texte.N("Schulleitung und Stundenplanung"), Rolle.Schulleitung, Rolle.Stundenplanung), 48),
            new Menuepunkt(Texte.N("Schule"), Texte.N("Stundenplan"), "stundenplan", lehrkraft is null || verwaltung is null ? null : T["Nur für Beschäftigte."], 49),
            new Menuepunkt(Texte.N("Schule"), Texte.N("Planung und Wünsche"), "planung", lehrkraft, 50),
            new Menuepunkt(Texte.N("Schule"), Texte.N("Stundenplaner"), "stundenplaner", Nur(Texte.N("Stundenplanung und Schulleitung"), Rolle.Stundenplanung, Rolle.Schulleitung), 51),
            new Menuepunkt(Texte.N("Schule"), Texte.N("Dokumente"), "dokumente", verwaltung is null || Hat(Rolle.Klassenleitung) ? null : verwaltung, 52),
            new Menuepunkt(Texte.N("Jahresplanung"), Texte.N("Termine"), "termine", null, 90),
            new Menuepunkt(Texte.N("Jahresplanung"), Texte.N("Konferenzen und Sitzungen"), "sitzungen", Nur(Texte.N("Beschäftigte"), Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat), 91),
            new Menuepunkt(Texte.N("Jahresplanung"), Texte.N("Ausflüge und Veranstaltungen"), "veranstaltungen", lehrkraft, 92),
            new Menuepunkt(Texte.N("Jahresplanung"), Texte.N("Elternsprechtag"), "sprechtag", lehrkraft, 93),
            new Menuepunkt(Texte.N("Jahresplanung"), Texte.N("Gremien und Wahlen"), "gremien", Nur(Texte.N("Klassenleitungen, Sekretariat und Schulleitung"), Rolle.Klassenleitung, Rolle.Sekretariat, Rolle.Schulleitung), 94),
            new Menuepunkt(Texte.N("Jahresplanung"), Texte.N("Schulprogramm und Fortbildung"), "schulprogramm", lehrkraft is null || Hat(Rolle.Koordination, Rolle.Paedagogik) ? null : lehrkraft, 95),
            new Menuepunkt(Texte.N("Jahresplanung"), Texte.N("Statistik"), "statistik", Nur(Texte.N("Schulleitung und Sekretariat"), Rolle.Schulleitung, Rolle.Sekretariat), 96),
            new Menuepunkt(Texte.N("Jahresplanung"), Texte.N("SmartStatistics"), "smartstatistik", Nur(Texte.N("Rollen mit schulweitem Leserecht (Schulleitung, Sekretariat, Koordination)"), Rolle.Schulleitung, Rolle.Sekretariat, Rolle.Koordination, Rolle.Lehrkraft), 97),
            new Menuepunkt(Texte.N("Unterricht"), Texte.N("Dateien"), "dateien", null, 28),
            new Menuepunkt(Texte.N("Unterricht"), Texte.N("Videoräume"), "video", null, 29),
            new Menuepunkt(Texte.N("Außen"), Texte.N("Schulträger"), "traeger", Nur(Texte.N("den Schulträger"), Rolle.Schultraeger), 101),
            new Menuepunkt(Texte.N("Außen"), Texte.N("Schulaufsicht"), "aufsicht", Nur(Texte.N("Schulleitung und Schulaufsicht"), Rolle.Schulleitung, Rolle.Schulaufsicht), 102),
            new Menuepunkt(Texte.N("Jahresplanung"), Texte.N("Schulanmeldung"), "aufnahme", Nur(Texte.N("Schulleitung und Sekretariat"), Rolle.Schulleitung, Rolle.Sekretariat, Rolle.Koordination), 98),
            new Menuepunkt(Texte.N("Jahresplanung"), Texte.N("Schuljahreswechsel"), "schuljahreswechsel", Nur(Texte.N("Schulleitung und Sekretariat"), Rolle.Schulleitung, Rolle.Sekretariat), 99),
            new Menuepunkt(Texte.N("Betrieb"), Texte.N("Signatur"), "signatur", null, 111),
            new Menuepunkt(Texte.N("Betrieb"), Texte.N("Geräte"), "geraete", Nur(Texte.N("Systemverwaltung und Sekretariat"), Rolle.Systemverwaltung, Rolle.Sekretariat, Rolle.Schulleitung), 112),
            new Menuepunkt(Texte.N("Betrieb"), Texte.N("Einstellungen"), "einstellungen", Nur(Texte.N("Schulleitung und Systemverwaltung"), Rolle.Schulleitung, Rolle.Systemverwaltung), 113),
            new Menuepunkt(Texte.N("Betrieb"), Texte.N("Betriebsstand"), "betrieb", Nur(Texte.N("Systemverwaltung und Schulleitung"), Rolle.Systemverwaltung, Rolle.Schulleitung), 114),
            new Menuepunkt(Texte.N("Betrieb"), Texte.N("Protokoll"), "protokoll", Nur(Texte.N("Datenschutzbeauftragte und Systemverwaltung"), Rolle.Datenschutzbeauftragte, Rolle.Systemverwaltung), 115),
            new Menuepunkt(Texte.N("Betrieb"), Texte.N("Hilfe und Touren"), "hilfe", null, 116),
        ];
        if (testanmeldung)
        {
            punkte.Add(new(Texte.N("Entwicklung"), Texte.N("Postfach (Mock)"), "entwicklung/postfach", null, 190));
        }

        return punkte;
    }

    /// <summary>Reihenfolge wie im Menü: Gruppen in der Reihenfolge ihres ersten Auftretens, darin die Punkte in Listenreihenfolge.</summary>
    public static IReadOnlyList<Menuepunkt> InMenueReihenfolge(IEnumerable<Menuepunkt> punkte) => punkte.GroupBy(p => p.Gruppe).SelectMany(g => g).ToList();
}
