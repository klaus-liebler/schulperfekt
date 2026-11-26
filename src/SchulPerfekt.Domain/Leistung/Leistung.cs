using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Leistung;

public enum Leistungsnachweisart
{
    Klassenarbeit,
    /// <summary>Klausur in der Oberstufe (Klausurplan, FA-602).</summary>
    Klausur,
    Lernzielkontrolle,
    Test,
    [Description("mündliche und sonstige Mitarbeit")]
    Sonstige,
}

/// <summary>Leistungsnachweis einer Lerngruppe in einem Fach (UC-601, FA-601, FA-604): Datum, Art, Gewicht im Notenbuch.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Leistungsnachweis
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid LerngruppeId { get; set; }

    public Guid FachId { get; set; }

    public DateOnly Datum { get; set; }

    public Leistungsnachweisart Art { get; set; }

    public string Titel { get; set; } = string.Empty;

    /// <summary>Gewicht im Notenbuch (z. B. Klassenarbeit 2, Test 1).</summary>
    public int Gewicht { get; set; } = 1;

    public Guid VorgangId { get; set; }
}

/// <summary>Bewertung eines Kindes in einem Leistungsnachweis (FA-604); Korrekturen ersetzen die Version mit Grund.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(LeistungsnachweisId), nameof(PersonId))]
public class Bewertung : BitemporaleVersion
{
    public Guid LeistungsnachweisId { get; set; }

    public Guid PersonId { get; set; }

    /// <summary>Notenstufe 1 bis 6; null = nicht teilgenommen.</summary>
    [Schutzstufe(Schutzstufe.Sensibel)]
    public int? Note { get; set; }

    /// <summary>−1 („minus“), 0, +1 („plus“).</summary>
    public int Tendenz { get; set; }

    public string? Bemerkung { get; set; }
}

public enum Kompetenzstufe
{
    [Description("noch nicht")]
    NochNicht,
    [Description("teilweise")]
    Teilweise,
    [Description("überwiegend sicher")]
    Ueberwiegend,
    [Description("sicher")]
    Sicher,
}

/// <summary>
/// Einschätzung eines Kindes in einem Kompetenzbereich je Halbjahr (Kompetenzraster, FA-610). Ohne Fach: Arbeits- bzw. Sozialverhalten.
/// Bereiche kommen aus dem Landesprofil (Lehrplan).
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(PersonId), nameof(SchuljahrId), nameof(Halbjahr), nameof(FachId), nameof(Bereich))]
public class Kompetenzeinschaetzung : BitemporaleVersion
{
    public Guid PersonId { get; set; }

    public Guid SchuljahrId { get; set; }

    public int Halbjahr { get; set; }

    public Guid? FachId { get; set; }

    public string Bereich { get; set; } = string.Empty;

    [Schutzstufe(Schutzstufe.Sensibel)]
    public Kompetenzstufe Stufe { get; set; }

    /// <summary>Beobachtung in eigenen Worten (wird Baustein für den Bericht).</summary>
    [Schutzstufe(Schutzstufe.Sensibel)]
    public string? Beobachtung { get; set; }
}

public enum Zeugnisart
{
    [Description("Berichtszeugnis")]
    Bericht,
    [Description("Notenzeugnis")]
    Noten,
    [Description("Noten mit Bericht")]
    NotenUndBericht,
}

/// <summary>Zeugnis eines Kindes für ein Halbjahr (UC-609, FA-606, FA-610). Inhalte in <see cref="Zeugniseintrag"/>, Status als Ereignisse.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Zeugnis
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid PersonId { get; set; }

    public Guid SchuljahrId { get; set; }

    public int Halbjahr { get; set; }

    public Guid KlasseId { get; set; }

    public Zeugnisart Art { get; set; }

    public bool ArbeitsSozialverhalten { get; set; }

    public bool Empfehlung { get; set; }
}

public enum Zeugnisabschnitt
{
    Fach,
    Arbeitsverhalten,
    Sozialverhalten,
    Bemerkung,
    [Description("begründete Empfehlung")]
    Empfehlung,
}

/// <summary>Ein Abschnitt des Zeugnisses: Fachnote und bzw. oder Text, versioniert (jede Änderung bis zur Freigabe nachvollziehbar).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(ZeugnisId), nameof(Abschnitt), nameof(FachId))]
public class Zeugniseintrag : BitemporaleVersion
{
    public Guid ZeugnisId { get; set; }

    public Zeugnisabschnitt Abschnitt { get; set; }

    public Guid? FachId { get; set; }

    [Schutzstufe(Schutzstufe.Sensibel)]
    public int? Note { get; set; }

    [Schutzstufe(Schutzstufe.Sensibel)]
    public string Text { get; set; } = string.Empty;
}

public enum Zeugnisstatus
{
    Entwurf,
    [Description("fertig zur Konferenz")]
    Fertig,
    Freigegeben,
    Ausgegeben,
}

/// <summary>Statuswechsel eines Zeugnisses; bei der Freigabe mit dem versiegelten Dokument.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Zeugnisstatuswechsel
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid ZeugnisId { get; set; }

    public Zeugnisstatus Status { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public Guid? DokumentId { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>
/// Warnung bei Versetzungsgefährdung („blauer Brief“, UC-607, FA-607): je Kind und Halbjahr mit den gefährdeten Fächern, als versiegeltes Schreiben
/// an die Eltern mit Lesebestätigung (Zustellnachweis). Ohne rechtzeitige Warnung darf die Versetzung nach Landesrecht ggf. nicht wegen dieses Fachs
/// versagt werden (⚑ Landesprofil prüfen).
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Leistungswarnung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid KindId { get; set; }

    public Guid SchuljahrId { get; set; }

    public int Halbjahr { get; set; }

    public DateOnly ErteiltAm { get; set; }

    public Guid DokumentId { get; set; }

    public Guid NachrichtId { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Gefährdetes Fach einer Warnung mit der Note zum Zeitpunkt der Warnung.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Leistungswarnungsfach
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid LeistungswarnungId { get; set; }

    public Guid FachId { get; set; }

    public int? Note { get; set; }
}
