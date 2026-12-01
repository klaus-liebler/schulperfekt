using SchulPerfekt.Domain.Identitaet;

namespace SchulPerfekt.Web.Components.Layout;

/// <summary>Ein Punkt des Hauptmenüs; <see cref="Gesperrt"/> = Grund, warum die Person ihn nicht öffnen darf (sonst <c>null</c>).</summary>
public sealed record Menuepunkt(string Gruppe, string Titel, string Ziel, string? Gesperrt);

/// <summary>
/// Hauptmenü (eine Quelle für <see cref="Hauptlayout"/> und die Befehlssuche aus webkern, <see cref="SchulPerfektBefehle"/>). Die Freigabe
/// hängt an den eigenen Rollen; angezeigt wird nach Gruppen in der Reihenfolge ihres ersten Auftretens (<see cref="InMenueReihenfolge"/>).
/// Die ersten zehn Punkte in dieser Reihenfolge bekommen Alt+1 … Alt+9, Alt+0.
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
            new Menuepunkt("Heute", "Was als Nächstes?", "", null),
            new Menuepunkt("Heute", "Aufgaben", "aufgaben", null),
            new Menuepunkt("Heute", "Tagesplan", "tagesplan", null),
            new Menuepunkt("Heute", "Vertretung", "vertretung", Nur("Vertretungsplanung und Schulleitung", Rolle.Vertretungsplanung, Rolle.Schulleitung)),
            new Menuepunkt("Heute", "Klassenbuch", "klassenbuch", lehrkraft),
            new Menuepunkt("Heute", "Bildschirme", "bildschirme", lehrkraft),
            new Menuepunkt("Heute", "Krankmeldungen", "krankmeldungen", Nur("Sekretariat, Klassenleitungen und Schulleitung", Rolle.Sekretariat, Rolle.Schulleitung, Rolle.Klassenleitung)),
            new Menuepunkt("Unterricht", "Noten und Kompetenzen", "leistung", lehrkraft),
            new Menuepunkt("Unterricht", "Zeugnisse", "zeugnisse", lehrkraft),
            new Menuepunkt("Unterricht", "Portfolio und Wettbewerbe", "portfolio", lehrkraft),
            new Menuepunkt("Unterricht", "Schulsport", "sport", lehrkraft),
            new Menuepunkt("Unterricht", "Unterrichts-Apps", "unterrichts-apps", lehrkraft is null || Hat(Rolle.Paedagogik, Rolle.Systemverwaltung) ? null : lehrkraft),
            new Menuepunkt("Unterricht", "Kurswahl (Oberstufe)", "kurswahl", Nur("Oberstufe: Schülerinnen und Schüler, Stufenleitung, Beratung, Koordination", Rolle.Schueler, Rolle.Klassenleitung, Rolle.Beratung, Rolle.Koordination, Rolle.Schulleitung)),
            new Menuepunkt("Unterricht", "Wahlen (AG, Projekt)", "wahlen", Nur("Schülerinnen und Schüler, Klassen- und Stufenleitungen", Rolle.Schueler, Rolle.Klassenleitung, Rolle.Beratung, Rolle.Koordination, Rolle.Schulleitung)),
            new Menuepunkt("Heute", "Ganztag", "ganztag", Nur("Ganztag, Sekretariat und Schulleitung", Rolle.Paedagogik, Rolle.Sekretariat, Rolle.Schulleitung)),
            new Menuepunkt("Schule", "Arbeitsschutz und Ausbildung", "arbeitsschutz", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat, Rolle.Haustechnik)),
            new Menuepunkt("Schule", "Förderverein", "foerderverein", Nur("den Vorstand des Fördervereins (eigener Bereich, auch nicht für die Schulleitung)", Rolle.Foerderverein)),
            new Menuepunkt("Schule", "Finanzen", "finanzen", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat)),
            new Menuepunkt("Schule", "Personal", "personal", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat)),
            new Menuepunkt("Haus", "Räume und Buchung", "raeume", null),
            new Menuepunkt("Haus", "Mängel und Prüffristen", "maengel", null),
            new Menuepunkt("Haus", "Schlüssel", "schluessel", Nur("Haustechnik, Sekretariat und Schulleitung", Rolle.Haustechnik, Rolle.Sekretariat, Rolle.Schulleitung)),
            new Menuepunkt("Heute", "Schulbegleitung", "schulbegleitung", Nur("Schulbegleitungen, Sekretariat und Schulleitung", Rolle.Schulbegleitung, Rolle.Sekretariat, Rolle.Schulleitung)),
            new Menuepunkt("Haus", "Empfang und Campus", "campus", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Sekretariat, Rolle.Schulleitung, Rolle.Haustechnik)),
            new Menuepunkt("Haus", "Mensa", "mensa", Nur("Sekretariat, Ganztag und Schulleitung", Rolle.Sekretariat, Rolle.Paedagogik, Rolle.Schulleitung)),
            new Menuepunkt("Haus", "Fundbüro", "fundbuero", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Sekretariat, Rolle.Schulleitung, Rolle.Haustechnik)),
            new Menuepunkt("Haus", "Ausleihe", "ausleihe", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Sekretariat, Rolle.Schulleitung)),
            new Menuepunkt("Sicherheit", "Beratung und Kinderschutz", "beratung", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Beratungsteam, Rolle.Schulleitung, Rolle.Sekretariat)),
            new Menuepunkt("Sicherheit", "Beschwerden", "beschwerden", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat)),
            new Menuepunkt("Unterricht", "Feedback", "feedback", Nur("Lehrkräfte", Rolle.Lehrkraft, Rolle.Schulleitung)),
            new Menuepunkt("Sicherheit", "Wohlbefinden", "wohlbefinden", Nur("Klassenleitungen, Beratungsteam und Schulleitung", Rolle.Klassenleitung, Rolle.Beratungsteam, Rolle.Schulleitung)),
            new Menuepunkt("Sicherheit", "Notfall und Lagebild", "notfall", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat, Rolle.Krisenteam)),
            new Menuepunkt("Sicherheit", "Verbandbuch", "verbandbuch", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat)),
            new Menuepunkt("Kommunikation", "Nachrichten", "nachrichten", lehrkraft is null || verwaltung is null ? null : "Nur für Beschäftigte."),
            new Menuepunkt("Kommunikation", "Monitore und Schwarzes Brett", "monitore", Nur("Sekretariat, Schulleitung und Systemverwaltung", Rolle.Sekretariat, Rolle.Schulleitung, Rolle.Systemverwaltung)),
            new Menuepunkt("Kommunikation", "Telefon", "telefon", Nur("Sekretariat und Schulleitung", Rolle.Sekretariat, Rolle.Schulleitung)),
            new Menuepunkt("Kommunikation", "Öffentlichkeitsarbeit", "oeffentlichkeit", Nur("Sekretariat, Schulleitung und Koordination", Rolle.Sekretariat, Rolle.Schulleitung, Rolle.Koordination)),
            new Menuepunkt("Kommunikation", "Beurlaubungen", "beurlaubungen", Nur("Klassenleitungen und Schulleitung", Rolle.Klassenleitung, Rolle.Schulleitung, Rolle.Sekretariat)),
            new Menuepunkt("Schule", "Personen", "personen", verwaltung is null || Hat(Rolle.Klassenleitung) ? null : verwaltung),
            new Menuepunkt("Schule", "Neuaufnahme", "personen/neu", verwaltung),
            new Menuepunkt("Schule", "Import (SchILD)", "personen/import", verwaltung),
            new Menuepunkt("Schule", "Schuljahr und Kalender", "schuljahr", Nur("Schulleitung und Stundenplanung", Rolle.Schulleitung, Rolle.Stundenplanung)),
            new Menuepunkt("Schule", "Stundenplan", "stundenplan", lehrkraft is null || verwaltung is null ? null : "Nur für Beschäftigte."),
            new Menuepunkt("Schule", "Planung und Wünsche", "planung", lehrkraft),
            new Menuepunkt("Schule", "Stundenplaner", "stundenplaner", Nur("Stundenplanung und Schulleitung", Rolle.Stundenplanung, Rolle.Schulleitung)),
            new Menuepunkt("Schule", "Dokumente", "dokumente", verwaltung is null || Hat(Rolle.Klassenleitung) ? null : verwaltung),
            new Menuepunkt("Jahresplanung", "Termine", "termine", null),
            new Menuepunkt("Jahresplanung", "Konferenzen und Sitzungen", "sitzungen", Nur("Beschäftigte", Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Beschaeftigt, Rolle.Schulleitung, Rolle.Sekretariat)),
            new Menuepunkt("Jahresplanung", "Ausflüge und Veranstaltungen", "veranstaltungen", lehrkraft),
            new Menuepunkt("Jahresplanung", "Elternsprechtag", "sprechtag", lehrkraft),
            new Menuepunkt("Jahresplanung", "Gremien und Wahlen", "gremien", Nur("Klassenleitungen, Sekretariat und Schulleitung", Rolle.Klassenleitung, Rolle.Sekretariat, Rolle.Schulleitung)),
            new Menuepunkt("Jahresplanung", "Schulprogramm und Fortbildung", "schulprogramm", lehrkraft is null || Hat(Rolle.Koordination, Rolle.Paedagogik) ? null : lehrkraft),
            new Menuepunkt("Jahresplanung", "Statistik", "statistik", Nur("Schulleitung und Sekretariat", Rolle.Schulleitung, Rolle.Sekretariat)),
            new Menuepunkt("Jahresplanung", "SmartStatistics", "smartstatistik", Nur("Rollen mit schulweitem Leserecht (Schulleitung, Sekretariat, Koordination)", Rolle.Schulleitung, Rolle.Sekretariat, Rolle.Koordination, Rolle.Lehrkraft)),
            new Menuepunkt("Unterricht", "Dateien", "dateien", null),
            new Menuepunkt("Unterricht", "Videoräume", "video", null),
            new Menuepunkt("Außen", "Schulträger", "traeger", Nur("den Schulträger", Rolle.Schultraeger)),
            new Menuepunkt("Außen", "Schulaufsicht", "aufsicht", Nur("Schulleitung und Schulaufsicht", Rolle.Schulleitung, Rolle.Schulaufsicht)),
            new Menuepunkt("Jahresplanung", "Schulanmeldung", "aufnahme", Nur("Schulleitung und Sekretariat", Rolle.Schulleitung, Rolle.Sekretariat, Rolle.Koordination)),
            new Menuepunkt("Jahresplanung", "Schuljahreswechsel", "schuljahreswechsel", Nur("Schulleitung und Sekretariat", Rolle.Schulleitung, Rolle.Sekretariat)),
            new Menuepunkt("Betrieb", "Signatur", "signatur", null),
            new Menuepunkt("Betrieb", "Geräte", "geraete", Nur("Systemverwaltung und Sekretariat", Rolle.Systemverwaltung, Rolle.Sekretariat, Rolle.Schulleitung)),
            new Menuepunkt("Betrieb", "Einstellungen", "einstellungen", Nur("Schulleitung und Systemverwaltung", Rolle.Schulleitung, Rolle.Systemverwaltung)),
            new Menuepunkt("Betrieb", "Betriebsstand", "betrieb", Nur("Systemverwaltung und Schulleitung", Rolle.Systemverwaltung, Rolle.Schulleitung)),
            new Menuepunkt("Betrieb", "Protokoll", "protokoll", Nur("Datenschutzbeauftragte und Systemverwaltung", Rolle.Datenschutzbeauftragte, Rolle.Systemverwaltung)),
            new Menuepunkt("Betrieb", "Hilfe und Touren", "hilfe", null),
        ];
        if (testanmeldung)
        {
            punkte.Add(new("Entwicklung", "Postfach (Mock)", "entwicklung/postfach", null));
        }

        return punkte;
    }

    /// <summary>Reihenfolge wie im Menü: Gruppen in der Reihenfolge ihres ersten Auftretens, darin die Punkte in Listenreihenfolge.</summary>
    public static IReadOnlyList<Menuepunkt> InMenueReihenfolge(IEnumerable<Menuepunkt> punkte) => punkte.GroupBy(p => p.Gruppe).SelectMany(g => g).ToList();
}
