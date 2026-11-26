using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Video;

/// <summary>
/// Videoraum je Lerngruppe (FA-1404): fester, nicht erratbarer Raumname beim angebundenen Dienst (Jitsi). Teilnahmen werden nicht gespeichert
/// (Datensparsamkeit), nur wer eine Konferenz eröffnet hat (<see cref="Videokonferenz"/>).
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Videoraum
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid LerngruppeId { get; set; }

    public string Raumname { get; set; } = string.Empty;
}

/// <summary>Eröffnung einer Konferenz durch eine moderierende Person (Protokoll Wer/Wann, keine Aufzeichnung).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Videokonferenz
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid VideoraumId { get; set; }

    public Guid PersonId { get; set; }

    public DateTimeOffset Beginn { get; set; }

    public Guid VorgangId { get; set; }
}
