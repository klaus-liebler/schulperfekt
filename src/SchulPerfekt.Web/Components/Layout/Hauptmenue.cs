using SchulPerfekt.Domain.Identitaet;

namespace SchulPerfekt.Web.Components.Layout;

/// <summary>Ein Punkt des Hauptmenüs; <see cref="Gesperrt"/> = Grund, warum die Person ihn nicht öffnen darf (sonst <c>null</c>).</summary>
public sealed record Menuepunkt(string Gruppe, string Titel, string Ziel, string? Gesperrt, int? Nummer = null);

/// <summary>
/// Hauptmenü (eine Quelle für <see cref="Hauptlayout"/> und die Befehlssuche aus webkern, <see cref="SchulPerfektBefehle"/>). Die Freigabe
/// hängt an den eigenen Rollen; angezeigt wird nach Gruppen in der Reihenfolge ihres ersten Auftretens (<see cref="InMenueReihenfolge"/>).
/// Jeder Punkt hat eine feste Nummer für Alt+Nummer (Alt halten, Ziffern tippen, loslassen) – fest vergeben, nicht aus der Reihenfolge
/// errechnet: 1–10 die häufigsten (Heute, Noten), 11–19 weitere Heute, 21–39 Unterricht, 41–59 Schule, 61–69 Haus, 71–79 Sicherheit,
/// 81–89 Kommunikation, 90–99 Jahresplanung, 101–109 Außen, 111–119 Betrieb, 121–129 Persönlich, 190 Entwicklung.
/// Nummern nie umnummerieren, nur neue vergeben.
/// </summary>
public static class Hauptmenue
{
    /// <param name="hatEine">Ob die Person mindestens eine der Rollen hat.</param>
    /// <param name="testanmeldung">Entwicklung: Postfach (Mock) zeigen.</param>
    public static IReadOnlyList<Menuepunkt> Punkte(Func<Rolle[], bool> hatEine, bool testanmeldung)
    {
        ArgumentNullException.ThrowIfNull(hatEine);
        bool Hat(params Rolle[] r) => hatEine(r);
        string? Nur(string wer, params Rolle[] r) => Hat(r) ? null : $"Nur für {wer}.";
        var verwaltung = Nur("Sekretariat und Schulleitung", Rolle.Schulleitung, Rolle.Sekretariat);
        var lehrkraft = Nur("Lehrkräfte", Rolle.Lehrkraft, Rolle.Schulleitung);
        List<Menuepunkt> punkte =
        [
            new Menuepunkt("Heute", "Was als Nächstes?", "", null, 1),
            new Menuepunkt("Heute", "Aufgaben", "aufgaben", null, 2),
            new Menuepunkt("Heute", "Tagesplan", "tagesplan", null, 3),
            new Menuepunkt("Heute", "Vertretung", "vertretung", Nur("Vertretungsplanung und Schulleitung", Rolle.Vertretungsplanung, Rolle.Schulleitung), 4),
            new Menuepunkt("Heute", "Klassenbuch", "klassenbuch", lehrkraft, 5),
            new Menuepunkt("Heute", "Bildschirme", "bildschirme", lehrkraft, 6),
            new Menuepunkt("Heute", "Krankmeldungen", "krankmeldungen", Nur("Sekretariat, Klassenleitungen und Schulleitung", Rolle.Sekretariat, Rolle.Schulleitung, Rolle.Klassenleitung), 7),
            new Menuepunkt("Unterricht", "Noten und Kompetenzen", "leistung", lehrkraft, 10),
            new Menuepunkt("Unterricht", "Zeugnisse", "zeugnisse", lehrkraft, 21),
            new Menuepunkt("Unterricht", "Portfolio und Wettbewerbe", "portfolio", lehrkraft, 22),
            new Menuepunkt("Unterricht", "Schulsport", "sport", lehrkraft, 23),
            new Menuepunkt("Unterricht", "Unterrichts-Apps", "unterrichts-apps", lehrkraft is null || Hat(Rolle.Paedagogik, Rolle.Systemverwaltung) ? null : lehrkraft, 24),
            new Menuepunkt("Unterricht", "Kurswahl (Oberstufe)", "kurswahl", Nur("Oberstufe: Schülerinnen und Schüler, Stufenleitung, Beratung, Koordination", Rolle.Schueler, Rolle.Klassenleitung, Rolle.Beratung, Rolle.Koordination, Rolle.Schulleitung), 25),
            new Menuepunkt("Unterricht", "Wahlen (AG, Projekt)", "wahlen", Nur("Schülerinnen und Schüler, Klassen- und Stufenleitungen", Rolle.Schueler, Rolle.Klassenleitung, Rolle.Beratung, Rolle.Koordination, Rolle.Schulleitung), 26),
            new Menuepunkt("Heute", "Ganztag", "ganztag", Nur("Ganztag, Sekretariat und Schulleitung", Rolle.Paedagogik, Rolle.Sekretariat, Rolle.Schulleitung), 8),
            new Menuepunkt("Schule", "Arbeitsschutz und Ausbildung", "arbeitsschutz", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat, Rolle.Haustechnik), 41),
            new Menuepunkt("Schule", "Förderverein", "foerderverein", Nur("den Vorstand des Fördervereins (eigener Bereich, auch nicht für die Schulleitung)", Rolle.Foerderverein), 42),
            new Menuepunkt("Schule", "Finanzen", "finanzen", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat), 43),
            new Menuepunkt("Schule", "Personal", "personal", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat), 44),
            new Menuepunkt("Haus", "Räume und Buchung", "raeume", null, 61),
            new Menuepunkt("Haus", "Mängel und Prüffristen", "maengel", null, 62),
            new Menuepunkt("Haus", "Schlüssel", "schluessel", Nur("Haustechnik, Sekretariat und Schulleitung", Rolle.Haustechnik, Rolle.Sekretariat, Rolle.Schulleitung), 63),
            new Menuepunkt("Heute", "Schulbegleitung", "schulbegleitung", Nur("Schulbegleitungen, Sekretariat und Schulleitung", Rolle.Schulbegleitung, Rolle.Sekretariat, Rolle.Schulleitung), 9),
            new Menuepunkt("Haus", "Empfang und Campus", "campus", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Sekretariat, Rolle.Schulleitung, Rolle.Haustechnik), 64),
            new Menuepunkt("Haus", "Mensa", "mensa", Nur("Sekretariat, Ganztag und Schulleitung", Rolle.Sekretariat, Rolle.Paedagogik, Rolle.Schulleitung), 65),
            new Menuepunkt("Haus", "Fundbüro", "fundbuero", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Sekretariat, Rolle.Schulleitung, Rolle.Haustechnik), 66),
            new Menuepunkt("Haus", "Ausleihe", "ausleihe", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Sekretariat, Rolle.Schulleitung), 67),
            new Menuepunkt("Sicherheit", "Beratung und Kinderschutz", "beratung", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Beratungsteam, Rolle.Schulleitung, Rolle.Sekretariat), 71),
            new Menuepunkt("Sicherheit", "Beschwerden", "beschwerden", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat), 72),
            new Menuepunkt("Unterricht", "Feedback", "feedback", Nur("Lehrkräfte", Rolle.Lehrkraft, Rolle.Schulleitung), 27),
            new Menuepunkt("Sicherheit", "Wohlbefinden", "wohlbefinden", Nur("Klassenleitungen, Beratungsteam und Schulleitung", Rolle.Klassenleitung, Rolle.Beratungsteam, Rolle.Schulleitung), 73),
            new Menuepunkt("Sicherheit", "Notfall und Lagebild", "notfall", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat, Rolle.Krisenteam), 74),
            new Menuepunkt("Sicherheit", "Verbandbuch", "verbandbuch", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat), 75),
            new Menuepunkt("Kommunikation", "Nachrichten", "nachrichten", lehrkraft is null || verwaltung is null ? null : "Nur für Beschäftigte.", 81),
            new Menuepunkt("Kommunikation", "Monitore und Schwarzes Brett", "monitore", Nur("Sekretariat, Schulleitung und Systemverwaltung", Rolle.Sekretariat, Rolle.Schulleitung, Rolle.Systemverwaltung), 82),
            new Menuepunkt("Kommunikation", "Telefon", "telefon", Nur("Sekretariat und Schulleitung", Rolle.Sekretariat, Rolle.Schulleitung), 83),
            new Menuepunkt("Kommunikation", "Öffentlichkeitsarbeit", "oeffentlichkeit", Nur("Sekretariat, Schulleitung und Koordination", Rolle.Sekretariat, Rolle.Schulleitung, Rolle.Koordination), 84),
            new Menuepunkt("Kommunikation", "Beurlaubungen", "beurlaubungen", Nur("Klassenleitungen und Schulleitung", Rolle.Klassenleitung, Rolle.Schulleitung, Rolle.Sekretariat), 85),
            new Menuepunkt("Schule", "Personen", "personen", verwaltung is null || Hat(Rolle.Klassenleitung) ? null : verwaltung, 45),
            new Menuepunkt("Schule", "Neuaufnahme", "personen/neu", verwaltung, 46),
            new Menuepunkt("Schule", "Import (SchILD)", "personen/import", verwaltung, 47),
            new Menuepunkt("Schule", "Schuljahr und Kalender", "schuljahr", Nur("Schulleitung und Stundenplanung", Rolle.Schulleitung, Rolle.Stundenplanung), 48),
            new Menuepunkt("Schule", "Stundenplan", "stundenplan", lehrkraft is null || verwaltung is null ? null : "Nur für Beschäftigte.", 49),
            new Menuepunkt("Schule", "Planung und Wünsche", "planung", lehrkraft, 50),
            new Menuepunkt("Schule", "Stundenplaner", "stundenplaner", Nur("Stundenplanung und Schulleitung", Rolle.Stundenplanung, Rolle.Schulleitung), 51),
            new Menuepunkt("Schule", "Dokumente", "dokumente", verwaltung is null || Hat(Rolle.Klassenleitung) ? null : verwaltung, 52),
            new Menuepunkt("Jahresplanung", "Termine", "termine", null, 90),
            new Menuepunkt("Jahresplanung", "Konferenzen und Sitzungen", "sitzungen", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat), 91),
            new Menuepunkt("Jahresplanung", "Ausflüge und Veranstaltungen", "veranstaltungen", lehrkraft, 92),
            new Menuepunkt("Jahresplanung", "Elternsprechtag", "sprechtag", lehrkraft, 93),
            new Menuepunkt("Jahresplanung", "Gremien und Wahlen", "gremien", Nur("Klassenleitungen, Sekretariat und Schulleitung", Rolle.Klassenleitung, Rolle.Sekretariat, Rolle.Schulleitung), 94),
            new Menuepunkt("Jahresplanung", "Schulprogramm und Fortbildung", "schulprogramm", lehrkraft is null || Hat(Rolle.Koordination, Rolle.Paedagogik) ? null : lehrkraft, 95),
            new Menuepunkt("Jahresplanung", "Statistik", "statistik", Nur("Schulleitung und Sekretariat", Rolle.Schulleitung, Rolle.Sekretariat), 96),
            new Menuepunkt("Jahresplanung", "SmartStatistics", "smartstatistik", Nur("Rollen mit schulweitem Leserecht (Schulleitung, Sekretariat, Koordination)", Rolle.Schulleitung, Rolle.Sekretariat, Rolle.Koordination, Rolle.Lehrkraft), 97),
            new Menuepunkt("Unterricht", "Dateien", "dateien", null, 28),
            new Menuepunkt("Unterricht", "Videoräume", "video", null, 29),
            new Menuepunkt("Außen", "Schulträger", "traeger", Nur("den Schulträger", Rolle.Schultraeger), 101),
            new Menuepunkt("Außen", "Schulaufsicht", "aufsicht", Nur("Schulleitung und Schulaufsicht", Rolle.Schulleitung, Rolle.Schulaufsicht), 102),
            new Menuepunkt("Jahresplanung", "Schulanmeldung", "aufnahme", Nur("Schulleitung und Sekretariat", Rolle.Schulleitung, Rolle.Sekretariat, Rolle.Koordination), 98),
            new Menuepunkt("Jahresplanung", "Schuljahreswechsel", "schuljahreswechsel", Nur("Schulleitung und Sekretariat", Rolle.Schulleitung, Rolle.Sekretariat), 99),
            new Menuepunkt("Betrieb", "Signatur", "signatur", null, 111),
            new Menuepunkt("Betrieb", "Geräte", "geraete", Nur("Systemverwaltung und Sekretariat", Rolle.Systemverwaltung, Rolle.Sekretariat, Rolle.Schulleitung), 112),
            new Menuepunkt("Betrieb", "Einstellungen", "einstellungen", Nur("Schulleitung und Systemverwaltung", Rolle.Schulleitung, Rolle.Systemverwaltung), 113),
            new Menuepunkt("Betrieb", "Betriebsstand", "betrieb", Nur("Systemverwaltung und Schulleitung", Rolle.Systemverwaltung, Rolle.Schulleitung), 114),
            new Menuepunkt("Betrieb", "Protokoll", "protokoll", Nur("Datenschutzbeauftragte und Systemverwaltung", Rolle.Datenschutzbeauftragte, Rolle.Systemverwaltung), 115),
            new Menuepunkt("Betrieb", "Hilfe und Touren", "hilfe", null, 116),
        ];
        if (testanmeldung)
        {
            punkte.Add(new("Entwicklung", "Postfach (Mock)", "entwicklung/postfach", null, 190));
        }

        return punkte;
    }

    /// <summary>Reihenfolge wie im Menü: Gruppen in der Reihenfolge ihres ersten Auftretens, darin die Punkte in Listenreihenfolge.</summary>
    public static IReadOnlyList<Menuepunkt> InMenueReihenfolge(IEnumerable<Menuepunkt> punkte) => punkte.GroupBy(p => p.Gruppe).SelectMany(g => g).ToList();
}
