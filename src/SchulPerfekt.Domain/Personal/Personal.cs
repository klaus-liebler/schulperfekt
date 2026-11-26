using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Personal;

/// <summary>
/// Ermäßigung bzw. Anrechnung auf das Deputat einer Lehrkraft je Schuljahr (UC-1301, FA-1301), z. B. Altersermäßigung, Schwerbehinderung,
/// Leitungszeit ⚑ Landesrecht prüfen. Nur schulorganisatorisch Nötiges, keine Personalakte (FA-1305).
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(PersonId), nameof(SchuljahrId), nameof(Grund))]
public class Anrechnung : BitemporaleVersion
{
    public Guid PersonId { get; set; }

    public Guid SchuleId { get; set; }

    public Guid SchuljahrId { get; set; }

    public string Grund { get; set; } = string.Empty;

    public decimal Stunden { get; set; }
}

/// <summary>Fortbildungsantrag (UC-1303, FA-1303); die Entscheidung ist ein eigenes Ereignis.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Fortbildungsantrag
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid PersonId { get; set; }

    public string Titel { get; set; } = string.Empty;

    public string Anbieter { get; set; } = string.Empty;

    public DateOnly Von { get; set; }

    public DateOnly Bis { get; set; }

    public decimal? Kosten { get; set; }

    public Guid VorgangId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Fortbildungsentscheidung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid AntragId { get; set; }

    public bool Genehmigt { get; set; }

    public string? Grund { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public Guid VorgangId { get; set; }
}

public enum Nachweisart
{
    [Description("Belehrung nach Infektionsschutzgesetz")]
    Infektionsschutz,
    [Description("erweitertes Führungszeugnis")]
    Fuehrungszeugnis,
    [Description("Erste-Hilfe-Kurs")]
    ErsteHilfe,
    [Description("Datenschutzschulung")]
    Datenschutz,
    [Description("Fortbildung")]
    Fortbildung,
}

/// <summary>Nachweis bzw. Belehrung einer beschäftigten Person mit Gültigkeit (UC-1304, FA-1304); nur Datum und Art, kein Inhalt.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Personalnachweis
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid PersonId { get; set; }

    public Nachweisart Art { get; set; }

    public DateOnly Datum { get; set; }

    public DateOnly? GueltigBis { get; set; }

    /// <summary>z. B. Titel der Fortbildung; nie Inhalte eines Führungszeugnisses.</summary>
    public string? Bemerkung { get; set; }

    public Guid VorgangId { get; set; }
}
