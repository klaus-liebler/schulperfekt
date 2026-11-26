using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Geraete;

/// <summary>
/// Unterrichtsprofil (FA-1509, FA-1510): welche Lern-Apps auf Schul- und Leihgeräten nutzbar sind, optional eine App im Vollbild (Fokus) oder
/// gesperrte Bildschirme („Bitte nach vorne schauen“). Die Apps stehen in <see cref="Profilapp"/>, wer betroffen ist, folgt zur Laufzeit aus
/// Lerngruppe und Geräteausgabe.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Unterrichtsprofil
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Bezeichnung { get; set; } = string.Empty;

    /// <summary>Lern-App, die im Vollbild läuft (Fokus); muss zu den Apps des Profils gehören.</summary>
    public Guid? FokusLernappId { get; set; }

    public bool BildschirmeSperren { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Lern-App, die ein Unterrichtsprofil freigibt (alle anderen startbaren Apps werden ausgesetzt).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Profilapp
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid UnterrichtsprofilId { get; set; }

    public Guid LernappId { get; set; }
}

/// <summary>
/// Grundprofil einer Lerngruppe (FA-1509), versioniert: gilt auf den Schul- und Leihgeräten ihrer Mitglieder, solange keine Stunde ein anderes
/// Profil aktiviert hat; Klassenwechsel wirken sofort, weil die Mitgliedschaft zur Laufzeit gelesen wird.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(LerngruppeId))]
public class Grundprofil : BitemporaleVersion
{
    public Guid LerngruppeId { get; set; }

    public Guid UnterrichtsprofilId { get; set; }
}

/// <summary>Aktivierung eines Profils für eine Stunde (UC-1508): endet automatisch mit der Stunde oder vorher von Hand.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Profilaktivierung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid UnterrichtsprofilId { get; set; }

    public Guid LerngruppeId { get; set; }

    /// <summary>Lehrkraft, die das Profil aktiviert hat.</summary>
    public Guid PersonId { get; set; }

    public Guid? StundeninstanzId { get; set; }

    /// <summary>Begründung, wenn der Plan keine eigene Stunde zeigt (NFA-21).</summary>
    public string? GrundOhnePlan { get; set; }

    public DateTimeOffset Beginn { get; set; }

    public DateTimeOffset Ende { get; set; }

    public DateTimeOffset? BeendetUm { get; set; }

    public Guid VorgangId { get; set; }
}
