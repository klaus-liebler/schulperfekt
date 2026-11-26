namespace SchulPerfekt.Fachregeln;

/// <summary>Art der Sorgebeziehung (Spiegel von Domain.Personen.Sorgeart, damit die PWA ohne Fachmodell auskommt).</summary>
public enum SorgeartRegel
{
    GemeinsamesSorgerecht,
    AlleinigesSorgerecht,
    ElternteilOhneSorgerecht,
    Vormundschaft,
    Pflegeeltern,
    Erziehungsbeauftragt,
}

public enum BefugnisRegel
{
    Auskunft,
    Zustellung,
    Krankmeldung,
    Einwilligung,
    Zahlung,
    Abholung,
}

/// <summary>Standardbefugnisse je Art (FK-02 R1, Tabelle „Standardbefugnisse je Art“ ⚑ prüfen) und Volljährigkeit (R6).</summary>
public static class Befugnisregel
{
    public static bool Standard(SorgeartRegel art, BefugnisRegel befugnis) => art switch
    {
        SorgeartRegel.GemeinsamesSorgerecht or SorgeartRegel.AlleinigesSorgerecht or SorgeartRegel.Vormundschaft => true,
        SorgeartRegel.Pflegeeltern => befugnis != BefugnisRegel.Einwilligung,
        SorgeartRegel.Erziehungsbeauftragt => befugnis is BefugnisRegel.Krankmeldung or BefugnisRegel.Abholung,
        _ => false,
    };

    /// <summary>Befugnisse, die mit der Volljährigkeit des Kindes enden (R6 ⚑ prüfen).</summary>
    public static bool EndetMitVolljaehrigkeit(BefugnisRegel befugnis) =>
        befugnis is BefugnisRegel.Auskunft or BefugnisRegel.Zustellung or BefugnisRegel.Einwilligung or BefugnisRegel.Krankmeldung;

    public static string Text(SorgeartRegel art) => art switch
    {
        SorgeartRegel.GemeinsamesSorgerecht => "gemeinsames Sorgerecht",
        SorgeartRegel.AlleinigesSorgerecht => "alleiniges Sorgerecht",
        SorgeartRegel.ElternteilOhneSorgerecht => "Elternteil ohne Sorgerecht",
        SorgeartRegel.Vormundschaft => "Vormundschaft",
        SorgeartRegel.Pflegeeltern => "Pflegeeltern",
        _ => "Erziehungsbeauftragte/r",
    };
}

/// <summary>Alter und Volljährigkeit, immer zur Laufzeit zum Stichtag berechnet (FK-00 R3).</summary>
public static class Lebensalter
{
    public static int Alter(DateOnly geburtsdatum, DateOnly stichtag)
    {
        var alter = stichtag.Year - geburtsdatum.Year;
        return stichtag < geburtsdatum.AddYears(alter) ? alter - 1 : alter;
    }

    public static bool Volljaehrig(DateOnly geburtsdatum, DateOnly stichtag, int grenze = 18) => Alter(geburtsdatum, stichtag) >= grenze;
}

/// <summary>Zuständigkeit für Beurlaubungen (FK-08: Klassenleitung bis Grenze, Schulleitung darüber und an Ferienrändern ⚑ prüfen).</summary>
public static class Beurlaubungsregel
{
    public sealed record Zustaendigkeit(bool Klassenleitung, string Grund);

    public static Zustaendigkeit Bestimmen(DateOnly von, DateOnly bis, int unterrichtstage, int klassenleitungBisTage,
        IReadOnlyCollection<(DateOnly Von, DateOnly Bis)> ferien)
    {
        var amFerienrand = ferien.Any(f => f.Von.AddDays(-1) == bis || f.Von.AddDays(-3) <= bis && bis < f.Von
                                           || f.Bis.AddDays(1) == von || f.Bis < von && von <= f.Bis.AddDays(3));
        if (amFerienrand)
        {
            return new(false, "unmittelbar vor oder nach Ferien entscheidet die Schulleitung");
        }

        return unterrichtstage <= klassenleitungBisTage
            ? new(true, $"bis {klassenleitungBisTage} Unterrichtstag(e) entscheidet die Klassenleitung")
            : new(false, $"mehr als {klassenleitungBisTage} Unterrichtstag(e): Schulleitung");
    }
}
