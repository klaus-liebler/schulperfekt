using System.ComponentModel;
namespace SchulPerfekt.Domain.Gemeinsam;

/// <summary>Die vier Zeitlichkeiten aus FK-00 „Zeitlichkeit der Daten“, plus Stammsatz (stabile Identität ohne veränderliche Angaben).</summary>
public enum Zeitlichkeitsart
{
    /// <summary>Stabile Identität eines Gegenstands (z. B. Person); veränderliche Angaben stehen in bitemporalen Versionen.</summary>
    Stammsatz,

    /// <summary>Gültigkeitszeit und Wissenszeit; Versionen werden nie geändert, nur ersetzt.</summary>
    Bitemporal,

    /// <summary>Tatsache mit Zeitpunkt, unveränderlich; Korrektur nur durch Gegen- oder Korrekturereignis.</summary>
    Ereignis,

    /// <summary>Fassung eines Plans (Entwurf → freigegeben → abgelöst); freigegebene Fassungen sind unveränderlich.</summary>
    Planstand,

    /// <summary>Erzeugtes Dokument mit aufgelösten Daten und Prüfsumme.</summary>
    Eingefroren,
}

/// <summary>
/// Weist die Zeitlichkeit einer Tabelle aus (FK-00: „Das Datenmodell muss sie je Tabelle ausweisen“). Ein Architekturtest prüft,
/// dass jede Entität genau eine Zeitlichkeit trägt. Bei bitemporalen Tabellen nennt <see cref="Schluessel"/> die Spalten, die den
/// Gegenstand bilden; über sie legt die Datenbank eine Ausschlussbedingung (keine überlappenden gültigen Versionen).
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ZeitlichkeitAttribute(Zeitlichkeitsart art, params string[] schluessel) : Attribute
{
    public Zeitlichkeitsart Art { get; } = art;

    public IReadOnlyList<string> Schluessel { get; } = schluessel;
}

/// <summary>Schutzstufe der Daten einer Tabelle bzw. Spalte (FK-00 „Datenkategorien und Schutzstufen“).</summary>
public enum Schutzstufe
{
    [Description("öffentlich in der Schule")]
    OeffentlichInDerSchule,
    Intern,
    Sensibel,
    Besonders,
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Property, Inherited = false)]
public sealed class SchutzstufeAttribute(Schutzstufe stufe) : Attribute
{
    public Schutzstufe Stufe { get; } = stufe;
}
