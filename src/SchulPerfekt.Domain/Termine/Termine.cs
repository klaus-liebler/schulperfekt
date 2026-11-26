using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Termine;

/// <summary>Elternsprechtag (UC-806, FA-807): Zeitraum, Länge der Zeitfenster, Wunschfrist; veröffentlicht wird eine Planung.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Sprechtag
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public DateOnly Datum { get; set; }

    public TimeOnly Beginn { get; set; }

    public TimeOnly Ende { get; set; }

    public int Minuten { get; set; } = 10;

    /// <summary>Bis wann Eltern Wünsche abgeben können.</summary>
    public DateOnly Wunschfrist { get; set; }

    /// <summary>Veröffentlichte Planung (Eltern und Lehrkräfte sehen ihre Termine).</summary>
    public Guid? VeroeffentlichtePlanungId { get; set; }
}

/// <summary>Lehrkraft am Sprechtag mit Raum (Standard: alle Lehrkräfte mit Unterricht).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(SprechtagId), nameof(PersonId))]
public class Sprechtagsteilnahme : BitemporaleVersion
{
    public Guid SprechtagId { get; set; }

    public Guid PersonId { get; set; }

    public Guid? RaumId { get; set; }
}

/// <summary>Terminwunsch der Eltern für ein Kind bei einer Lehrkraft.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Sprechtagswunsch
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SprechtagId { get; set; }

    /// <summary>Elternteil, das den Wunsch abgibt (Familie für die Planung: dessen Haushalt).</summary>
    public Guid ElternId { get; set; }

    public Guid KindId { get; set; }

    public Guid LehrkraftId { get; set; }

    public bool Dringend { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public DateTimeOffset? ZurueckgezogenUm { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Ein Planungslauf; die Termine gehören zu genau einem Lauf, veröffentlicht wird einer.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Sprechtagsplanung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SprechtagId { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Zugeteilter Termin (Beginn) oder, ohne Beginn, ein erklärter Wunsch ohne Termin.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Sprechtagstermin
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SprechtagsplanungId { get; set; }

    public Guid SprechtagswunschId { get; set; }

    public TimeOnly? Beginn { get; set; }

    public string? Grund { get; set; }
}
