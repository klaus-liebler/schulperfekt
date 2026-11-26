using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Gemeinschaft;

/// <summary>Fundstück im Fundbüro (FA-2304): mit Foto, Fundort und Aussonderungsfrist; ohne Namen von Kindern im Text.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Fundstueck
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Beschreibung { get; set; } = string.Empty;

    public string Fundort { get; set; } = string.Empty;

    public DateOnly GefundenAm { get; set; }

    /// <summary>Foto (JPEG, verkleinert) – optional.</summary>
    public byte[]? Foto { get; set; }

    public Guid ErfasstVonId { get; set; }

    public Guid VorgangId { get; set; }

    public DateOnly? AbgeholtAm { get; set; }

    /// <summary>Wer abgeholt hat, in Worten („Mutter von Ben, 1a“).</summary>
    public string? AbgeholtDurch { get; set; }

    /// <summary>Nach Ablauf der Frist gespendet bzw. entsorgt.</summary>
    public DateOnly? AusgesondertAm { get; set; }

    /// <summary>Zurückgezogen (Fehleingabe), mit Grund; der Eintrag bleibt zur Nachvollziehbarkeit erhalten (Korrekturregel).</summary>
    public DateTimeOffset? StorniertUm { get; set; }

    public string? Stornogrund { get; set; }
}

/// <summary>
/// Mitglied des Fördervereins (FA-2301): getrennt vom Schulbetrieb, auch Nicht-Eltern; Verknüpfung zu einer Person nur, wenn sie ohnehin zur
/// Schule gehört. Beitrag je Jahr; Austritt beendet die Mitgliedschaft.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Vereinsmitglied
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Email { get; set; }

    public decimal Jahresbeitrag { get; set; }

    public DateOnly Eintritt { get; set; }

    public DateOnly? Austritt { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Beitragszahlung eines Mitglieds für ein Jahr.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Vereinsbeitrag
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid MitgliedId { get; set; }

    public int Jahr { get; set; }

    public decimal Betrag { get; set; }

    public DateOnly Eingang { get; set; }

    public Guid VorgangId { get; set; }

    /// <summary>Zurückgezogen (Fehleingabe), mit Grund; der Eintrag bleibt zur Nachvollziehbarkeit erhalten (Korrekturregel).</summary>
    public DateTimeOffset? StorniertUm { get; set; }

    public string? Stornogrund { get; set; }
}

/// <summary>Zuschuss des Fördervereins (UC-2301), z. B. für eine Klassenfahrt oder Material; optional für eine Klasse.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Vereinszuschuss
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Zweck { get; set; } = string.Empty;

    public decimal Betrag { get; set; }

    public Guid? LerngruppeId { get; set; }

    public DateOnly Beschlossen { get; set; }

    public Guid VorgangId { get; set; }
}
