using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Kommunikation;

/// <summary>
/// Telefonnotiz (FA-3108) – vom Sekretariat oder als Zusammenfassung des Sprachagenten (FA-3104, ohne Tonaufnahme); mit Rückrufbitte bis zur
/// Erledigung. Zusammenfassungen des Agenten haben eine kurze Löschfrist (FA-3107, 30 Tage ⚑).
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Telefonnotiz
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Rufnummer { get; set; } = string.Empty;

    /// <summary>Zugeordnete Person, nur bei eindeutiger Rufnummer.</summary>
    public Guid? PersonId { get; set; }

    public string Zusammenfassung { get; set; } = string.Empty;

    public bool Rueckruf { get; set; }

    public bool VomSprachagenten { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public DateTimeOffset? ErledigtUm { get; set; }

    public DateOnly LoeschenAb { get; set; }
}
