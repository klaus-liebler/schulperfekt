using System.ComponentModel;
namespace SchulPerfekt.Domain.Gemeinsam;

/// <summary>Woher ein Vorgang kommt (FK-00 „Begriffe“).</summary>
public enum Kanal
{
    Verwaltung,
    [Description("Lehrkräfte-App")]
    LehrkraefteApp,
    Elternportal,
    Telefon,
    Sprachagent,
    Import,
    Automatik,
    Geraet,

    /// <summary>KI-Agent über MCP im Namen einer Person (FA-2207).</summary>
    [Description("KI-Agent (MCP)")]
    Agent,
}

/// <summary>Echtbetrieb, Trockenlauf oder Übung (Festlegung F5).</summary>
public enum Ausfuehrungskontext
{
    Echtbetrieb,
    Trockenlauf,
    Uebung,
}

/// <summary>Ob und wie ein Vorgang zurückgenommen werden kann (FK-00 „Vorgang und Protokoll“).</summary>
public enum Umkehrbarkeit
{
    Umkehrbar,
    [Description("nur korrigierbar")]
    NurKorrigierbar,
    [Description("nach außen wirksam")]
    NachAussenWirksam,
}

/// <summary>
/// Eine schreibende Aktion (FK-00): Art, Zeitpunkt, Handelnde (Konto oder Regel), Kanal, Grund, Kontext, Umkehrbarkeit.
/// Jede Version und jedes Ereignis verweist auf den Vorgang, der es angelegt hat; Zeitpunkt und Grund stehen nur hier.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Vorgang
{
    public Guid Id { get; set; } = Ids.Neu();

    /// <summary>Schule, in deren Rahmen der Vorgang stattfand; <c>null</c> bei installationsweiten Vorgängen (Personenkern, Konto).</summary>
    public Guid? SchuleId { get; set; }

    /// <summary>Fachliche Art, z. B. „Krankmeldung erfasst“, „Vertretungsplan freigegeben“.</summary>
    public string Art { get; set; } = string.Empty;

    /// <summary>Erfassungszeit (UTC) = Wissenszeit aller Versionen dieses Vorgangs.</summary>
    public DateTimeOffset Zeitpunkt { get; set; }

    /// <summary>Handelndes Konto; <c>null</c> bei Automatik.</summary>
    public Guid? KontoId { get; set; }

    /// <summary>Bei Abwesenheitsvertretung (FK-09 R3): Konto, in dessen Auftrag gehandelt wurde.</summary>
    public Guid? ImAuftragVonKontoId { get; set; }

    /// <summary>Bei Automatik: die Regel, die gehandelt hat (FK-00 R7).</summary>
    public string? Regel { get; set; }

    public Kanal Kanal { get; set; }

    /// <summary>Pflicht bei Korrektur, Rückdatierung, Sperrenübergehung, Notfallzugriff.</summary>
    public string? Grund { get; set; }

    public Ausfuehrungskontext Kontext { get; set; }

    public Umkehrbarkeit Umkehrbarkeit { get; set; }

    /// <summary>Gegenvorgang: dieser Vorgang macht den genannten rückgängig.</summary>
    public Guid? MachtRueckgaengigId { get; set; }

    public bool IstAutomatik => KontoId is null && Regel is not null;
}

/// <summary>Betroffener Gegenstand eines Vorgangs (normalisiert statt Liste in einer Spalte).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class VorgangBezug
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid VorgangId { get; set; }

    /// <summary>Art des Gegenstands, z. B. „Person“, „Nachricht“, „Abwesenheit“.</summary>
    public string Gegenstandsart { get; set; } = string.Empty;

    public Guid GegenstandId { get; set; }
}
