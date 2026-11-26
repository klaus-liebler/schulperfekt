using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Netz;

/// <summary>
/// Zeitlich begrenzte Freischaltung des Internetzugangs für eine Lerngruppe (FA-1514, UC-1502), z. B. für private Geräte (BYOD) in der Stunde.
/// SchulPerfekt ist Quelle der Regel; durchgesetzt wird sie vom Netz (Captive Portal bzw. RADIUS), das die Freigaben abfragt.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Netzfreigabe
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid LerngruppeId { get; set; }

    /// <summary>Lehrkraft, die freigeschaltet hat.</summary>
    public Guid PersonId { get; set; }

    public Guid? StundeninstanzId { get; set; }

    public string? GrundOhnePlan { get; set; }

    public DateTimeOffset Beginn { get; set; }

    public DateTimeOffset Ende { get; set; }

    public DateTimeOffset? BeendetUm { get; set; }

    public Guid VorgangId { get; set; }
}
