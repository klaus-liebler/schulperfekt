using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Lernen;

public enum Portfolioart
{
    [Description("Arbeit")]
    Arbeit,
    [Description("Reflexion")]
    Reflexion,
    [Description("Zertifikat")]
    Zertifikat,
    [Description("Bescheinigung")]
    Bescheinigung,
    [Description("Wettbewerb")]
    Wettbewerb,
}

/// <summary>
/// Eintrag im ePortfolio eines Kindes (FA-2601): Arbeiten und Reflexionen schreibt das Kind selbst, Zertifikate, Bescheinigungen und
/// Wettbewerbsergebnisse tragen Lehrkräfte ein. Das Portfolio gehört dem Kind: Es gibt einzelne Einträge für Bewerbungen frei und nimmt beim
/// Abgang alles als offene Datei mit.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Portfolioeintrag
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid KindId { get; set; }

    public Portfolioart Art { get; set; }

    public string Titel { get; set; } = string.Empty;

    public string? Inhalt { get; set; }

    public DateOnly Datum { get; set; }

    public Guid ErstelltVonId { get; set; }

    /// <summary>Vom Kind für Bewerbungen freigegeben (Export „Bewerbung“ enthält nur diese).</summary>
    public bool Freigegeben { get; set; }

    /// <summary>Vom Kind entfernt (nur eigene Arbeiten und Reflexionen).</summary>
    public bool Entfernt { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Wettbewerb bzw. Zertifikatsprüfung (FA-2605), z. B. Känguru der Mathematik, Lesewettbewerb.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Wettbewerb
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Name { get; set; } = string.Empty;

    public DateOnly Datum { get; set; }

    public Guid VerantwortlichId { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Teilnahme eines Kindes; mit dem Ergebnis entsteht ein Eintrag im Portfolio.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Wettbewerbsteilnahme
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid WettbewerbId { get; set; }

    public Guid KindId { get; set; }

    public string? Ergebnis { get; set; }

    public Guid? PortfolioeintragId { get; set; }
}
