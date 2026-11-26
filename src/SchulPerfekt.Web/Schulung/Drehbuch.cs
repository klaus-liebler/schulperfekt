using System.Globalization;

namespace SchulPerfekt.Web.Schulung;

/// <summary>Ein Schritt des Drehbuchs: eine Szene der Vorführung „Schulwoche“ oder der Alltag eines Schultags (FK-14 Begriffe).</summary>
public sealed record Szene(DateTimeOffset Zeitpunkt, string Tag, string Titel)
{
    /// <summary>Alltag statt Szene der Geschichte.</summary>
    public bool IstAlltag => Tag == Drehbuch.Alltag;
}

/// <summary>Benannter Spielzeitpunkt mit Beschreibung des Zustands; Zustand = Startdaten + alle Szenen bis zum Zeitpunkt (FK-14).</summary>
public sealed record Sprungmarke(string Id, DateTimeOffset Zeitpunkt, string Titel, string Zustand)
{
    /// <summary>Name der Vorlage im PostgreSQL-Container.</summary>
    public string Vorlage(string praefix) => praefix + "_" + Id.Replace('-', '_');
}

/// <summary>
/// Drehbuch der Vorführungswoche „Eine turbulente Schulwoche in der Lindenhofschule“ (Montag 23.11.2026 bis Freitag 27.11.2026) mit den Szenen
/// aus <see cref="Startdaten.Schulwoche"/> und den Sprungmarken des Schulungsbetriebs (FK-14 „Sprungmarken der Vorführungswoche“).
/// </summary>
public static class Drehbuch
{
    public const string Alltag = "alltag";

    private static DateTimeOffset Z(string s) => DateTimeOffset.Parse("2026-11-" + s + ":00+01:00", CultureInfo.InvariantCulture);

    /// <summary>Spielzeit, zu der die Startdaten entstehen (Montag früh).</summary>
    public static readonly DateTimeOffset Beginn = Z("23T06:40");

    /// <summary>Alltag eines Schultags entsteht um 7:00 (auch nach der Woche, solange das Drehbuch an ist).</summary>
    public static readonly TimeOnly Alltagszeit = new(7, 0);

    public static readonly IReadOnlyList<Szene> Szenen =
    [
        new(Z("23T06:45"), "prolog", "Vorgeschichte: Anmeldungen 2027/28, Schuljahreswechsel im Trockenlauf, Wünsche, Stundenplanvariante"),
        new(Z("23T06:46"), "geraete", "Vorgeschichte: 120 Koffer-Tablets zurückgesetzt, Lieferung von 48 Tablets eingerichtet"),
        new(Z("23T07:00"), Alltag, "Alltag des Montags"),
        new(Z("23T07:20"), "montag", "Herr Hansen und Noah krank, Vertretung freigegeben, Tablets und Lern-App für die 2b, Elternbrief"),
        new(Z("23T08:10"), "montag-stunde", "Anwesenheit der 1. Stunde, Unterrichtsprofil aktiviert"),
        new(Z("24T07:00"), Alltag, "Alltag des Dienstags"),
        new(Z("24T10:05"), "dienstag", "Unfall in der Pause, Abholung im Ganztag, Räumungsübung ausgelöst, Mangel, Bücher, Raumbuchung"),
        new(Z("24T10:14"), "dienstag-ende", "Räumungsübung beendet (Bericht)"),
        new(Z("25T07:00"), Alltag, "Alltag des Mittwochs"),
        new(Z("25T07:40"), "mittwoch", "Lernzielkontrolle mit Nachteilsausgleich, Material, Zooausflug, Einsammlung"),
        new(Z("26T07:00"), Alltag, "Alltag des Donnerstags"),
        new(Z("26T10:00"), "podium-start", "Podium-Runde der 2b gestartet"),
        new(Z("26T10:01"), "podium-frage", "Podium: Antworten der Kinder"),
        new(Z("26T10:03"), "podium-ende", "Podium-Runde durchgespielt"),
        new(Z("26T10:04"), "podium-schluss", "Podium: Auswertung übernommen"),
        new(Z("26T11:00"), "werkzeug", "Zeichenfläche in der 2b, Abgaben der Kinder"),
        new(Z("26T13:30"), "donnerstag", "Elternsprechtag, Klassenpflegschaft, Beurlaubung, Fortbildung, Klassenkasse"),
        new(Z("27T07:00"), Alltag, "Alltag des Freitags"),
        new(Z("27T09:30"), "freitag", "Mangel an den Träger, Auftrag, Meldung an die Schulaufsicht, Fortbildung genehmigt"),
        new(Z("27T09:40"), "zeugnis-entwurf", "Zeugnisse der 4d vorbereitet"),
        new(Z("27T09:50"), "zeugnis-fertig", "Zeugnisse der 4d fertig zur Konferenz"),
        new(Z("27T10:00"), "zeugnis-frei", "Zeugnisse der 4d freigegeben und ausgegeben"),
    ];

    public static readonly IReadOnlyList<Sprungmarke> Marken =
    [
        new("ausgangslage", Beginn, "Montag 6:40 – Ausgangslage", "Nur die Startdaten der Grundschule am Lindenhof und des Gymnasiums Lindenbrück."),
        new("mo-0715", Z("23T07:15"), "Montag 7:15 – vor den Krankmeldungen",
            "Vorgeschichte erledigt (Anmeldungen, Schuljahreswechsel im Trockenlauf, Stundenplanvariante, Geräte), Alltag des Montags. Herr Hansen und Noah haben sich noch nicht gemeldet."),
        new("mo-0730", Z("23T07:30"), "Montag 7:30 – Krankmeldungen da, Vertretung steht",
            "Herr Hansen und Noah krank gemeldet, Vertretung geplant und freigegeben, Tablets der 2b ausgegeben, Elternbrief zum Elternabend verschickt."),
        new("mo-0815", Z("23T08:15"), "Montag 8:15 – erste Stunde läuft", "Anwesenheit der 1. Stunde in der 2b erfasst, Unterrichtsprofil auf den Tablets aktiv."),
        new("di-0745", Z("24T07:45"), "Dienstag 7:45 – Schulbeginn", "Dienstagmorgen mit dem Alltag des Tages."),
        new("di-1010", Z("24T10:10"), "Dienstag 10:10 – Räumungsübung läuft",
            "Unfall in der Pause gemeldet, Oma holt Mia ab, Räumungsübung ausgelöst – das Lagebild ist live, Rückmeldungen vom Sammelplatz laufen ein."),
        new("di-1430", Z("24T14:30"), "Dienstag 14:30 – nach der Übung",
            "Räumungsübung beendet mit Bericht, klemmende Fluchttür als Mangel gemeldet, Schulbücher ausgeliehen, Raum gebucht."),
        new("mi-0800", Z("25T08:00"), "Mittwoch 8:00 – Unterricht und Ausflug",
            "Lernzielkontrolle mit Nachteilsausgleich, Material für die 2b, Zooausflug geplant und genehmigt, Einsammlung von 8 € läuft."),
        new("do-0955", Z("26T09:55"), "Donnerstag 9:55 – vor der Podium-Runde", "Alles bis Mittwoch und der Alltag des Donnerstags; die Podium-Runde der 2b beginnt um 10:00."),
        new("do-1030", Z("26T10:30"), "Donnerstag 10:30 – Podium ausgewertet", "Podium-Runde der 2b gespielt, ausgewertet und ins Notenbuch übernommen."),
        new("do-1400", Z("26T14:00"), "Donnerstag 14:00 – Nachmittag",
            "Zeichenfläche im Unterricht, Elternsprechtag angelegt und geplant, Klassenpflegschaft gewählt, Beurlaubung und Fortbildung beantragt, Klassenkasse."),
        new("fr-0935", Z("27T09:35"), "Freitag 9:35 – Träger und Schulaufsicht",
            "Mangel an den Schulträger weitergegeben, Auftrag vergeben, Meldung an die Schulaufsicht, Fortbildung genehmigt."),
        new("fr-1030", Z("27T10:30"), "Freitag 10:30 – Ende der Woche", "Zeugnisse der 4d vorbereitet, fertig zur Konferenz, freigegeben und ausgegeben."),
    ];

    public static Sprungmarke? Marke(string id) => Marken.FirstOrDefault(m => m.Id == id);

    /// <summary>Szenen mit Zeitpunkt in (von, bis], in Reihenfolge.</summary>
    public static IEnumerable<Szene> Zwischen(DateTimeOffset von, DateTimeOffset bis) => Szenen.Where(s => s.Zeitpunkt > von && s.Zeitpunkt <= bis);
}
