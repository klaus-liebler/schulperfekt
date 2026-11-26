using System.ComponentModel;
namespace SchulPerfekt.Domain.Gemeinsam;

/// <summary>Wie eine Version entstanden ist (wie VibeVHS).</summary>
public enum Erfassungsart
{
    Ersterfassung,
    [Description("Änderung ab Datum")]
    AenderungAbDatum,
    Korrektur,
    Abgrenzung,
}
