using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Organisation;

/// <summary>Buchbare Ressource außer Räumen (Tablet-Koffer, Beamer, Dokumentenkamera; FA-1003), mit Heimatraum.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Ressource
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Bezeichnung { get; set; } = string.Empty;

    public Guid? RaumId { get; set; }
}

/// <summary>Buchung eines Raums oder einer Ressource für Stunden eines Tages (UC-1001, FA-1003); Konflikte mit Plan und Buchungen werden geprüft.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Buchung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid? RaumId { get; set; }

    public Guid? RessourceId { get; set; }

    public DateOnly Tag { get; set; }

    public int VonStunde { get; set; }

    public int BisStunde { get; set; }

    public Guid PersonId { get; set; }

    public string Zweck { get; set; } = string.Empty;

    public DateTimeOffset? StorniertUm { get; set; }

    public Guid VorgangId { get; set; }
}

public enum Medienart
{
    Schulbuch,
    Buch,
    [Description("Medium (CD, DVD …)")]
    Medium,
    Spiel,
}

/// <summary>Titel in der Ausleihe (UC-1003, FA-1004): Schulbuch, Bibliotheksbuch, Medium.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Medientitel
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Titel { get; set; } = string.Empty;

    public Medienart Art { get; set; }

    public string? Isbn { get; set; }

    /// <summary>Leihfrist in Tagen (Schulbücher: bis Schuljahresende, dann 0 = Schuljahr).</summary>
    public int Leihfrist { get; set; } = 21;
}

/// <summary>Exemplar mit Code (QR/Barcode-Etikett).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Exemplar
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid MedientitelId { get; set; }

    public string Code { get; set; } = string.Empty;
}

/// <summary>Ausleihe eines Exemplars an eine Person; Rückgabe vermerkt, Mahnungen über Aufgaben.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Ausleihe
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid ExemplarId { get; set; }

    public Guid PersonId { get; set; }

    public DateOnly Von { get; set; }

    public DateOnly Frist { get; set; }

    public DateTimeOffset? ZurueckUm { get; set; }

    /// <summary>Zustand bei Rückgabe, z. B. „Wasserschaden“ (dann Ersatzforderung prüfen).</summary>
    public string? Zustand { get; set; }

    public Guid VorgangId { get; set; }
}

public enum Anlagenart
{
    [Description("elektrisches Gerät")]
    Elektrogeraet,
    Maschine,
    [Description("Feuerlöscher")]
    Feuerloescher,
    [Description("Spiel- und Sportgerät")]
    Spielgeraet,
    [Description("Lüftung bzw. Abzug")]
    Lueftung,
    Sonstige,
}

/// <summary>Anlage bzw. Gerät mit Prüfpflichten (UC-1103, FA-1008, FA-1102): Raum, Art, Kennung.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Anlage
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Bezeichnung { get; set; } = string.Empty;

    public Anlagenart Art { get; set; }

    public Guid? RaumId { get; set; }

    public string? Kennung { get; set; }
}

/// <summary>Prüfpflicht einer Anlage mit Intervall (z. B. Elektroprüfung alle 12 Monate ⚑ DGUV prüfen), versioniert.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(AnlageId), nameof(Pruefart))]
public class Pruefpflicht : BitemporaleVersion
{
    public Guid AnlageId { get; set; }

    public string Pruefart { get; set; } = string.Empty;

    public int IntervallMonate { get; set; }
}

/// <summary>Durchgeführte Prüfung mit Ergebnis; „mangelhaft“ sperrt die Anlage bis zur nächsten bestandenen Prüfung.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Pruefung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid AnlageId { get; set; }

    public string Pruefart { get; set; } = string.Empty;

    public DateOnly Datum { get; set; }

    public bool Bestanden { get; set; }

    /// <summary>Wer geprüft hat (Firma bzw. Person) und Prüfnummer.</summary>
    public string Nachweis { get; set; } = string.Empty;

    public Guid VorgangId { get; set; }
}

public enum Dringlichkeit
{
    Normal,
    Hoch,
    [Description("sofort (Gefahr)")]
    Sofort,
}

/// <summary>Mangelmeldung (UC-1101, FA-1101) zu Raum bzw. Anlage; der Verlauf steht in <see cref="Mangelstatuswechsel"/>.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Mangel
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid? RaumId { get; set; }

    public Guid? AnlageId { get; set; }

    public string Titel { get; set; } = string.Empty;

    public string Beschreibung { get; set; } = string.Empty;

    public Dringlichkeit Dringlichkeit { get; set; }

    public Guid MelderId { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    /// <summary>Foto (JPEG, verkleinert) – optional.</summary>
    public byte[]? Foto { get; set; }
}

public enum Mangelstatus
{
    Gemeldet,
    [Description("in Arbeit")]
    InArbeit,
    [Description("an Träger bzw. Firma weitergegeben")]
    Weitergegeben,
    Erledigt,
    [Description("abgelehnt")]
    Abgelehnt,
}

[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Mangelstatuswechsel
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid MangelId { get; set; }

    public Mangelstatus Status { get; set; }

    public string? Bemerkung { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Schlüssel bzw. Transponder (UC-1105, FA-1104) mit Nummer und Schließbereich.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Schluessel
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Nummer { get; set; } = string.Empty;

    public string Schliessbereich { get; set; } = string.Empty;
}

/// <summary>Ausgabe eines Schlüssels an eine Person; Rückgabe oder Verlust werden vermerkt.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Schluesselausgabe
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchluesselId { get; set; }

    public Guid PersonId { get; set; }

    public DateTimeOffset Ausgabe { get; set; }

    public DateTimeOffset? RueckgabeUm { get; set; }

    public bool Verloren { get; set; }

    public Guid VorgangId { get; set; }
}
