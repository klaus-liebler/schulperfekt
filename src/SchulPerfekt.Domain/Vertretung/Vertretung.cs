using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Stundenplan;

namespace SchulPerfekt.Domain.Vertretung;

public enum Betroffenenart
{
    Person,
    Lerngruppe,
    Raum,
}

/// <summary>Art der Abwesenheit (Schlüssel des Landesprofils für die Statistik). Sichtbar nur für berechtigte Rollen (F7).</summary>
public enum Abwesenheitsart
{
    Krank,
    Fortbildung,
    Fahrt,
    Dienstgeschaeft,
    Pruefung,
    Sonderurlaub,
    Elternzeit,
    Praktikum,
    Exkursion,
    [Description("Raum gesperrt")]
    RaumGesperrt,
}

public enum Abwesenheitsstatus
{
    Gemeldet,
    Genehmigt,
    Abgelehnt,
    Zurueckgezogen,
}

/// <summary>Abwesenheit von Person, Lerngruppe oder Raum (FK-06). Zeitraum und Art sind versioniert (früher gesund = Korrektur).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Abwesenheit
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Betroffenenart Betroffenenart { get; set; }

    public Guid? PersonId { get; set; }

    public Guid? LerngruppeId { get; set; }

    public Guid? RaumId { get; set; }

    public Guid GemeldetDurchId { get; set; }
}

/// <summary>
/// Zeitraum der Abwesenheit in Tagen [GueltigVon, GueltigBis), am ersten Tag optional ab Stunde, am letzten Tag optional bis Stunde.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(AbwesenheitId))]
public class Abwesenheitszeitraum : BitemporaleVersion
{
    public Guid AbwesenheitId { get; set; }

    [Schutzstufe(Schutzstufe.Sensibel)]
    public Abwesenheitsart Art { get; set; }

    /// <summary>Erste betroffene Stunde am ersten Tag (z. B. geht um 9:40 nach Hause → ab 3. Stunde).</summary>
    public int? AbStunde { get; set; }

    /// <summary>Letzte betroffene Stunde am letzten Tag.</summary>
    public int? BisStunde { get; set; }

    [Schutzstufe(Schutzstufe.Sensibel)]
    public string? Bemerkung { get; set; }

    /// <summary>Letzter Tag (inklusive), abgeleitet aus GueltigBis.</summary>
    public DateOnly LetzterTag => (GueltigBis ?? DateOnly.MaxValue).AddDays(-1);

    public bool BetrifftStunde(DateOnly tag, int stunde) =>
        GiltAm(tag) && !(tag == GueltigVon && AbStunde is { } ab && stunde < ab) && !(tag == LetzterTag && BisStunde is { } bis && stunde > bis);
}

/// <summary>Statuswechsel einer Abwesenheit (Genehmigung, Ablehnung, Zurückziehen) als Ereignis.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Abwesenheitsentscheidung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid AbwesenheitId { get; set; }

    public Abwesenheitsstatus Status { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Freigegebene Fassung der Maßnahmen eines Tages (Stand 1 um 7:05, Stand 2 um 9:50).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Planstand)]
public class Vertretungsplanstand
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public DateOnly Datum { get; set; }

    public int Nummer { get; set; }

    public Planstatus Status { get; set; }

    public Guid? LaufId { get; set; }

    public Guid ErstelltDurchId { get; set; }

    public Guid? FreigegebenDurchId { get; set; }
}

public enum Massnahmenart
{
    Vertretung,
    Entfall,
    Verlegung,
    Raumtausch,
    Zusammenlegung,
    Betreuung,
    Eva,
}

[Zeitlichkeit(Zeitlichkeitsart.Planstand)]
public class Massnahme
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid VertretungsplanstandId { get; set; }

    public Guid StundeninstanzId { get; set; }

    public Massnahmenart Art { get; set; }

    public Guid? LehrkraftId { get; set; }

    public Guid? RaumId { get; set; }

    /// <summary>Bei Verlegung oder Zusammenlegung: Ziel-Stundeninstanz.</summary>
    public Guid? ZielStundeninstanzId { get; set; }

    /// <summary>Begründung aus den Regeln (FA-406), ohne Abwesenheitsgrund.</summary>
    public string Begruendung { get; set; } = string.Empty;

    /// <summary>Statistikschlüssel aus dem Landesprofil, beim Freigeben gespeichert (FK-06 R10).</summary>
    public string Statistikschluessel { get; set; } = string.Empty;

    /// <summary>Hinweis an die Lerngruppe („Mathe entfällt“).</summary>
    public string? Hinweis { get; set; }
}

/// <summary>Kenntnisnahme einer Vertretung durch die Vertretungslehrkraft.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Vertretungskenntnisnahme
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid MassnahmeId { get; set; }

    public Guid PersonId { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }
}

/// <summary>Material und Aufgabe der abwesenden Lehrkraft zu einer Stundeninstanz (UC-406).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Arbeitsauftrag
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid StundeninstanzId { get; set; }

    public string Text { get; set; } = string.Empty;

    public Guid VorgangId { get; set; }
}
