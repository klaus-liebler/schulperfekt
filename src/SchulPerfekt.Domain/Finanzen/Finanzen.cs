using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Finanzen;

/// <summary>
/// Einsammlungsaktion (FA-1606): Zweck, Zielgruppe, Grundbetrag, Frist, Preisregeln (FA-1607). Die Beträge je Kind stehen versioniert in
/// <see cref="Einsammlungsposten"/>, Zahlungen als Ereignisse; Status und Summen werden berechnet.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Einsammlung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Zweck { get; set; } = string.Empty;

    public Guid LerngruppeId { get; set; }

    public Guid? VeranstaltungId { get; set; }

    public decimal Grundbetrag { get; set; }

    /// <summary>Ermäßigung für das zweite und jedes weitere Kind einer Familie in dieser Aktion, in Prozent (0 = keine).</summary>
    public int GeschwisterProzent { get; set; }

    public DateOnly Frist { get; set; }

    /// <summary>Zahlungsaufforderung an die Eltern (entsteht beim Starten).</summary>
    public Guid? NachrichtId { get; set; }

    public DateTimeOffset? GestartetUm { get; set; }

    public DateTimeOffset? AbgeschlossenUm { get; set; }

    public Guid ErstelltDurchId { get; set; }
}

/// <summary>Betrag je Kind mit Begründung (FA-1608), versioniert; Befreiung (Bildung und Teilhabe ⚑) mit Betrag 0.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(EinsammlungId), nameof(KindId))]
public class Einsammlungsposten : BitemporaleVersion
{
    public Guid EinsammlungId { get; set; }

    public Guid KindId { get; set; }

    public decimal Betrag { get; set; }

    public bool Befreit { get; set; }

    public string Begruendung { get; set; } = string.Empty;
}

public enum Zahlungsart
{
    Bar,
    [Description("Überweisung")]
    Ueberweisung,
    Erstattung,
}

/// <summary>Zahlung bzw. Erstattung zu einem Posten; bar mit Quittungsnummer (FA-1609).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Zahlung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid EinsammlungId { get; set; }

    public Guid KindId { get; set; }

    /// <summary>Positiv für Eingang, negativ für Erstattung.</summary>
    public decimal Betrag { get; set; }

    public Zahlungsart Art { get; set; }

    public string? Quittung { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Kassenbuch für Klassen-, Fahrten- oder Veranstaltungskasse (FA-1611) mit verantwortlicher Person.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Kassenbuch
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Bezeichnung { get; set; } = string.Empty;

    public Guid? LerngruppeId { get; set; }

    public Guid VerantwortlichId { get; set; }
}

/// <summary>Buchung im Kassenbuch: Einnahme (positiv) oder Ausgabe (negativ) mit Beleg; Ausgaben über der Grenze brauchen eine zweite Person.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Kassenbuchung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid KassenbuchId { get; set; }

    public DateOnly Datum { get; set; }

    public decimal Betrag { get; set; }

    public string Text { get; set; } = string.Empty;

    public string? Belegnummer { get; set; }

    public Guid? EinsammlungId { get; set; }

    public Guid GebuchtVonId { get; set; }

    /// <summary>Vier-Augen-Freigabe (FA-1611): Person, die eine Ausgabe über der Grenze bestätigt hat.</summary>
    public Guid? FreigegebenVonId { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Auslage einer beschäftigten Person zur Erstattung (FA-1613 ff.) mit Beleg; Prüfsumme gegen doppelte Einreichung.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Auslage
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid PersonId { get; set; }

    public DateOnly Belegdatum { get; set; }

    public decimal Betrag { get; set; }

    public string Haendler { get; set; } = string.Empty;

    public string Zweck { get; set; } = string.Empty;

    /// <summary>Kostenstelle bzw. Budget, z. B. „Fachschaft Sachunterricht“, „Klassenfahrt 4a“ (FA-1614).</summary>
    public string Kostenstelle { get; set; } = string.Empty;

    public byte[] Beleg { get; set; } = [];

    public string BelegArt { get; set; } = "application/pdf";

    public string BelegPruefsumme { get; set; } = string.Empty;
}

public enum Auslagenstatus
{
    Eingereicht,
    [Description("Rückfrage")]
    Rueckfrage,
    Freigegeben,
    Abgelehnt,
    Angewiesen,
    [Description("Geldeingang bestätigt")]
    Erstattet,
}

[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Auslagenstatuswechsel
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid AuslageId { get; set; }

    public Auslagenstatus Status { get; set; }

    public string? Bemerkung { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public Guid VorgangId { get; set; }
}
