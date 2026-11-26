using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Monitore;

public enum Monitorprofil
{
    /// <summary>Lehrerzimmer: Vertretungsplan mit Kürzeln, alle Termine.</summary>
    Lehrerzimmer,

    /// <summary>Foyer und Flure: Schülerinnen und Schüler sehen hin – nur Klasse, Stunde, Fach, Raum, Maßnahme; Kürzel nur, wenn eingeschaltet.</summary>
    [Description("öffentlich (Foyer)")]
    Oeffentlich,
}

/// <summary>
/// Monitor im Schulgebäude (FA-415 ff.): ein Bildschirm ohne Personenanmeldung, der über ein geheimes, widerrufbares Token in der Adresse
/// angesprochen wird (gespeichert wird nur der Prüfwert). Profil und Takt bestimmen, was er zeigt und wie er mit Präsentationen wechselt.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Schulmonitor
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Bezeichnung { get; set; } = string.Empty;

    public Monitorprofil Profil { get; set; }

    public string TokenPruefwert { get; set; } = string.Empty;

    public DateTimeOffset? WiderrufenUm { get; set; }

    /// <summary>Lehrkraftkürzel auf dem öffentlichen Monitor zeigen (Standard aus; im Lehrerzimmer immer an).</summary>
    public bool KuerzelZeigen { get; set; }

    /// <summary>Ab dieser Uhrzeit zeigt der Monitor zusätzlich den Plan des nächsten Unterrichtstags.</summary>
    public TimeOnly MorgenAb { get; set; } = new(12, 0);

    /// <summary>Sekunden je Seite der SchulPerfekt-Ansicht (Plan und „Demnächst“).</summary>
    public int PlanSekunden { get; set; } = 20;

    /// <summary>Sekunden je Folie einer Präsentation.</summary>
    public int FolieSekunden { get; set; } = 10;

    /// <summary>Nach so vielen Folien kommt wieder die Plan-Ansicht; 0 = erst nach allen Folien.</summary>
    public int PlanNachFolien { get; set; }

    /// <summary>Nur diese Jahrgänge zeigen (z. B. Monitor im Unterstufentrakt); leer = alle.</summary>
    public int? JahrgangVon { get; set; }

    public int? JahrgangBis { get; set; }

    /// <summary>Spalten des Vertretungsplans: 2 auf breiten Bildschirmen („Demnächst“ dann auf einer eigenen Seite), 1 für schmale.</summary>
    public int Spalten { get; set; } = 2;

    public Guid VorgangId { get; set; }
}

/// <summary>Präsentation für einen Monitor (FA-417): Folienbilder in <see cref="Monitorfolie"/>, gültig in einem Zeitraum, Reihenfolge festlegbar.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Monitorpraesentation
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchulmonitorId { get; set; }

    public string Titel { get; set; } = string.Empty;

    public DateOnly GueltigVon { get; set; }

    /// <summary>Letzter Tag (inklusive); leer = ohne Ende.</summary>
    public DateOnly? GueltigBis { get; set; }

    public int Reihenfolge { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Eine Folie als Bild (PNG/JPEG); der Inhalt liegt dedupliziert in <see cref="Dateien.Dateiinhalt"/>. Ausgeliefert wird nur als Bild.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Monitorfolie
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid MonitorpraesentationId { get; set; }

    public int Nummer { get; set; }

    public Guid DateiinhaltId { get; set; }

    public string Inhaltstyp { get; set; } = "image/png";
}

/// <summary>Ankündigung am Schwarzen Brett (UC-808): sichtbar bis zum Ablaufdatum, wahlweise auch auf öffentlichen Monitoren.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Aushang
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Titel { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;

    public DateOnly Von { get; set; }

    /// <summary>Letzter Tag (inklusive), danach verschwindet der Aushang von selbst.</summary>
    public DateOnly Bis { get; set; }

    public bool Oeffentlich { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>
/// Kurzlebige Vorschau-Adresse eines Monitors für die Verwaltung (FA-412): eigenes Token, nur 30 Minuten Echtzeit gültig, gespeichert nur als Prüfwert.
/// Die geheime Adresse des Monitors selbst bleibt unbekannt (sie wird nie gespeichert).
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Monitorvorschau
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchulmonitorId { get; set; }

    public string Pruefwert { get; set; } = string.Empty;

    public DateTimeOffset GueltigBis { get; set; }
}
