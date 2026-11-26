using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Foerderung;

/// <summary>Förderschwerpunkte (NRW nach AO-SF ⚑ prüfen; andere Länder über das Landesprofil).</summary>
public enum Foerderschwerpunkt
{
    Lernen,
    Sprache,
    [Description("Emotionale und soziale Entwicklung")]
    EmotionaleSozialeEntwicklung,
    [Description("Geistige Entwicklung")]
    GeistigeEntwicklung,
    [Description("Körperliche und motorische Entwicklung")]
    KoerperlicheMotorischeEntwicklung,
    [Description("Hören und Kommunikation")]
    Hoeren,
    Sehen,
}

public enum Verfahrensstand
{
    [Description("Verfahren beantragt")]
    Beantragt,
    [Description("Gutachten in Arbeit")]
    Gutachten,
    [Description("Bedarf festgestellt")]
    Festgestellt,
    [Description("nicht festgestellt")]
    NichtFestgestellt,
    [Description("aufgehoben")]
    Aufgehoben,
}

public enum Foerderort
{
    [Description("Gemeinsames Lernen")]
    GemeinsamesLernen,
    [Description("Förderschule")]
    Foerderschule,
}

/// <summary>
/// Sonderpädagogischer Unterstützungsbedarf (UC-702, FA-702) je Kind und Förderschwerpunkt, versioniert: Verfahrensstand, Förderort,
/// Bescheid und jährliche Überprüfung. Gültig heißt hier: der Stand gilt ab diesem Tag.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(PersonId), nameof(Schwerpunkt))]
public class Foerderbedarf : BitemporaleVersion
{
    public Guid PersonId { get; set; }

    public Foerderschwerpunkt Schwerpunkt { get; set; }

    public Verfahrensstand Stand { get; set; }

    public Foerderort? Foerderort { get; set; }

    public DateOnly? BescheidVom { get; set; }

    public DateOnly? UeberpruefenBis { get; set; }
}

/// <summary>
/// Schulbegleitung bzw. Integrationshilfe (UC-705, FA-705): eine Person des Trägers der Eingliederungshilfe begleitet ein Kind. Sie erhält daraus
/// die Rolle „Schulbegleitung“ nur für dieses Kind (Stundenplan, Notfallinformationen, Nachteilsausgleich, Förderplan lesen) und nur in der Laufzeit.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Schulbegleitung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid KindId { get; set; }

    public Guid BegleitpersonId { get; set; }

    /// <summary>Träger bzw. Dienst, z. B. „Lebenshilfe Lindenbrück“.</summary>
    public string Traeger { get; set; } = string.Empty;

    public decimal Wochenstunden { get; set; }

    public DateOnly Von { get; set; }

    public DateOnly? Bis { get; set; }
}
