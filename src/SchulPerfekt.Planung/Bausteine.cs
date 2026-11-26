using System.Globalization;

namespace SchulPerfekt.Planung;

public enum Haerte
{
    Weich,
    Hart,
}

/// <summary>Gewichtsstufen mit festen Zahlen (FK-05 R4).</summary>
public enum Gewicht
{
    Gering = 1,
    Mittel = 3,
    Hoch = 10,
    SehrHoch = 30,
}

public enum Parameterart
{
    Person,
    Fach,
    Wochentage,
    Stundenspanne,
    Zahl,
    Text,
    Jahrgang,
    Kind,

    /// <summary>Fachkürzel, mehrere durch Komma, oder Name einer Fächergruppe (z. B. „Hauptfächer“).</summary>
    FachOderGruppe,

    /// <summary>Stunden des Zeitrasters, durch Komma, z. B. „1“ oder „3,4“.</summary>
    Stunden,

    /// <summary>Raummerkmal, z. B. „Sporthalle“.</summary>
    Merkmal,
}

/// <summary>Parameterbeschreibung eines Bausteins.</summary>
public sealed record Parameterbeschreibung(string Name, Parameterart Art, string Bedeutung, bool Optional = false);

/// <summary>Baustein des Katalogs (FK-05, Festlegung F4): fester Name, Parameter, Klartext, Geltungsbereich.</summary>
public sealed record Baustein(string Name, string Bedeutung, IReadOnlyList<Parameterbeschreibung> Parameter, bool Vertretung, bool Stundenplan, bool Klassenbildung,
    bool PersonBezogen)
{
    public IReadOnlySet<string> ParameterNamen => Parameter.Select(p => p.Name).ToHashSet();
}

/// <summary>Eine Regel mit Werten, wie sie die Planungsschicht verarbeitet (aus der Datenbank oder dem KI-Vorschlag).</summary>
public sealed record Regelwerte(Guid Id, string Baustein, Haerte Haerte, Gewicht Gewicht, IReadOnlyDictionary<string, string> Parameter, string Quelle, bool Vertraulich = false)
{
    public string? Wert(string name) => Parameter.TryGetValue(name, out var w) ? w : null;

    public Guid? PersonWert(string name) => Guid.TryParse(Wert(name), out var g) ? g : null;
}

/// <summary>Ergebnis der Gültigkeitsprüfung eines Regelvorschlags.</summary>
public sealed record Regelpruefung(bool Gueltig, string? Fehler);

/// <summary>
/// Der Bausteinkatalog (FK-05 „Bausteinkatalog“). Neue Bausteine entstehen nur durch Entwicklung mit Tests, nie durch die KI (F4).
/// </summary>
public static class Bausteinkatalog
{
    private static readonly Parameterbeschreibung Person = new("person", Parameterart.Person, "Lehrkraft");
    private static readonly Parameterbeschreibung Faecher = new("fach", Parameterart.FachOderGruppe, "Fach, Fächer oder Fächergruppe");
    private static readonly Parameterbeschreibung Jahrgaenge = new("jahrgaenge", Parameterart.Text, "Jahrgänge, z. B. 1,2 (leer = alle)", true);

    public static readonly IReadOnlyList<Baustein> Alle =
    [
        new("NichtVerfuegbar", "Person ist an Wochentagen in einer Stundenspanne nicht verfügbar",
            [Person, new("tage", Parameterart.Wochentage, "Wochentage, z. B. Di oder Mo,Fr"), new("von", Parameterart.Zahl, "erste Stunde"), new("bis", Parameterart.Zahl, "letzte Stunde")],
            true, true, false, true),
        new("UngernFach", "Person vertritt ein Fach ungern", [Person, new("fach", Parameterart.Fach, "Fachkürzel")], true, true, false, true),
        new("HoechstensJeTag", "höchstens n Vertretungen je Tag", [Person, new("anzahl", Parameterart.Zahl, "Anzahl")], true, false, false, true),
        new("HoechstensJeWoche", "höchstens n Vertretungen je Woche", [Person, new("anzahl", Parameterart.Zahl, "Anzahl")], true, false, false, true),
        new("FachgleichBevorzugt", "Fachvertretung vor fachfremder Vertretung", [], true, false, false, false),
        new("KlassenleitungBevorzugt", "Klassenleitung vertritt bevorzugt in der eigenen Klasse", [], true, false, false, false),
        new("LerngruppeKennt", "Wer die Lerngruppe unterrichtet, vertritt zuerst", [], true, false, false, false),
        new("TeilzeitSchonen", "Teilzeitkräfte werden geschont", [], true, false, false, false),
        new("KeineFreistundeErzeugen", "Person bekommt keine Vertretung, die eine Freistunde erzeugt", [Person], true, false, false, true),
        new("Stabilitaet", "Freigegebene Zuordnungen möglichst nicht ändern", [], true, false, false, false),
        new("VertretungsartVorrang", "kein ersatzloser Entfall bis Jahrgang", [new("bisJahrgang", Parameterart.Jahrgang, "Jahrgang")], true, false, false, false),
        new("NichtInRandstunde", "Fach nicht in Randstunden", [Faecher, Jahrgaenge], false, true, false, false),
        new("Doppelstunde", "Fach als Doppelstunde (Anzahl oder „alle“)", [Faecher, new("anzahl", Parameterart.Zahl, "Anzahl Doppelstunden oder „alle“"), Jahrgaenge],
            false, true, false, false),
        // Räume (FK-05 „RaumMerkmal“): Unterricht in einem Raum mit Merkmal; der Planer wählt den konkreten Raum und achtet auf die Nutzungszeiten
        new("RaumMerkmal", "Fach in einem Raum mit Merkmal (z. B. Sport in einer Sporthalle)", [Faecher, new("merkmal", Parameterart.Merkmal, "Raummerkmal"), Jahrgaenge],
            false, true, false, false),
        // pädagogische Regeln aus dem Stundenplankonzept
        new("FachTaeglich", "Fach möglichst an jedem Unterrichtstag", [Faecher, Jahrgaenge], false, true, false, false),
        new("NichtHintereinander", "Fächer einer Gruppe nicht direkt nacheinander", [Faecher, Jahrgaenge], false, true, false, false),
        new("NichtNachStunde", "Fach nicht nach der n-ten Stunde (z. B. Hauptfächer vormittags)", [Faecher, new("stunde", Parameterart.Zahl, "letzte erlaubte Stunde"), Jahrgaenge],
            false, true, false, false),
        new("NichtInStunden", "Fach nicht in bestimmten Stunden (z. B. Sport nicht in der 1. Stunde)", [Faecher, new("stunden", Parameterart.Stunden, "Stunden"), Jahrgaenge],
            false, true, false, false),
        new("FachHoechstensJeTag", "Fach höchstens n Stunden am Tag", [Faecher, new("anzahl", Parameterart.Zahl, "Anzahl"), Jahrgaenge], false, true, false, false),
        new("NichtAnFolgetagen", "Fach nicht an zwei aufeinanderfolgenden Tagen (gleichmäßig verteilen)", [Faecher, Jahrgaenge], false, true, false, false),
        new("HoechstensSpringstunden", "höchstens n Springstunden je Tag", [Person, new("anzahl", Parameterart.Zahl, "Anzahl")], false, true, false, true),
        new("FreierTag", "Wunsch: freier Tag", [Person, new("tage", Parameterart.Wochentage, "Wochentag")], false, true, false, true),
        new("GemeinsamGetrennt", "Kinder gemeinsam oder getrennt", [new("kindA", Parameterart.Kind, "Kind"), new("kindB", Parameterart.Kind, "Kind"), new("gemeinsam", Parameterart.Text, "ja/nein")], false, false, true, false),
        new("Freundeswunsch", "Kind wünscht sich ein anderes Kind in der Klasse", [new("kind", Parameterart.Kind, "Kind"), new("wunsch", Parameterart.Kind, "gewünschtes Kind"), new("rang", Parameterart.Zahl, "Rang")], false, false, true, false),
        new("MindestensEinWunschErfuellt", "Jedes Kind mit mindestens einem erfüllten Wunsch", [], false, false, true, false),
        new("Trennung", "Kinder nicht in dieselbe Klasse (vertraulich, immer hart)", [new("kindA", Parameterart.Kind, "Kind"), new("kindB", Parameterart.Kind, "Kind")], false, false, true, false),
        new("VerteilenHoechstens", "höchstens n Kinder einer Gruppe je Klasse", [new("gruppe", Parameterart.Text, "Gruppe"), new("anzahl", Parameterart.Zahl, "Anzahl")], false, false, true, false),
        new("Ausgewogen", "Merkmal ausgewogen verteilen", [new("merkmal", Parameterart.Text, "Merkmal"), new("toleranz", Parameterart.Zahl, "Toleranz")], false, false, true, false),
    ];

    public static Baustein? Finden(string name) => Alle.FirstOrDefault(b => b.Name == name);

    private static readonly Dictionary<string, DayOfWeek> Tage = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Mo"] = DayOfWeek.Monday, ["Di"] = DayOfWeek.Tuesday, ["Mi"] = DayOfWeek.Wednesday, ["Do"] = DayOfWeek.Thursday, ["Fr"] = DayOfWeek.Friday,
    };

    public static IReadOnlyList<DayOfWeek> Wochentage(string? text) =>
        (text ?? "").Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries).Select(t => Tage.TryGetValue(t.Trim(), out var d) ? d : (DayOfWeek?)null)
            .Where(d => d is not null).Select(d => d!.Value).ToList();

    public static string TageText(IEnumerable<DayOfWeek> tage) => string.Join(", ", tage.Select(t => Tage.First(x => x.Value == t).Key));

    /// <summary>Prüft einen Regelvorschlag gegen den Katalog (FK-10 „deterministische Prüfung“): Baustein existiert, Parameter gültig.</summary>
    public static Regelpruefung Pruefen(string baustein, IReadOnlyDictionary<string, string> parameter, IReadOnlySet<string> faecher, int hoechsteStunde,
        IReadOnlySet<Guid> personen, IReadOnlySet<string>? gruppen = null, IReadOnlySet<string>? merkmale = null)
    {
        var b = Finden(baustein);
        if (b is null)
        {
            return new(false, $"Baustein „{baustein}“ gibt es nicht im Katalog.");
        }

        foreach (var p in b.Parameter)
        {
            if (!parameter.TryGetValue(p.Name, out var wert) || string.IsNullOrWhiteSpace(wert))
            {
                if (p.Optional)
                {
                    continue;
                }

                return new(false, $"Parameter „{p.Name}“ fehlt.");
            }

            var ok = p.Art switch
            {
                Parameterart.FachOderGruppe => gruppen?.Contains(wert.Trim()) == true || Liste(wert).All(faecher.Contains),
                Parameterart.Stunden => Liste(wert).All(x => int.TryParse(x, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= 1 && n <= hoechsteStunde),
                Parameterart.Merkmal => merkmale is null || merkmale.Contains(wert.Trim()),
                Parameterart.Zahl when p.Name == "anzahl" && baustein == "Doppelstunde" && wert.Trim() == "alle" => true,
                Parameterart.Person => Guid.TryParse(wert, out var g) && personen.Contains(g),
                Parameterart.Fach => faecher.Contains(wert),
                Parameterart.Wochentage => Wochentage(wert).Count > 0,
                Parameterart.Zahl or Parameterart.Jahrgang => int.TryParse(wert, NumberStyles.Integer, CultureInfo.InvariantCulture, out var z) && z >= 0
                    && (p.Name is not ("von" or "bis") || (z >= 1 && z <= hoechsteStunde)),
                _ => true,
            };
            if (!ok)
            {
                return new(false, $"Parameter „{p.Name}“ hat einen ungültigen Wert „{wert}“.");
            }
        }

        if (parameter.Keys.Except(b.ParameterNamen).FirstOrDefault() is { } fremd)
        {
            return new(false, $"Parameter „{fremd}“ gehört nicht zum Baustein {baustein}.");
        }

        if (b.Name == "NichtVerfuegbar" && int.Parse(parameter["von"], CultureInfo.InvariantCulture) > int.Parse(parameter["bis"], CultureInfo.InvariantCulture))
        {
            return new(false, "„von“ liegt nach „bis“.");
        }

        return new(true, null);
    }

    /// <summary>Liste aus einem Text mit Komma, Leerzeichen oder Semikolon als Trenner.</summary>
    public static IReadOnlyList<string> Liste(string? text) =>
        (text ?? "").Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Klartext einer Regel (FK-05: Klartext lässt den Unterschied erkennen, z. B. Uhrzeit der Stunde).</summary>
    public static string Klartext(string baustein, IReadOnlyDictionary<string, string> p, Haerte haerte, Func<Guid, string>? person = null)
    {
        var moeglichst = haerte == Haerte.Weich ? "möglichst " : "";
        string F() => p.GetValueOrDefault("fach") ?? "?";
        string J() => p.TryGetValue("jahrgaenge", out var j) && !string.IsNullOrWhiteSpace(j) ? $" (Jahrgang {j})" : "";
        string Wer() => p.TryGetValue("person", out var x) && Guid.TryParse(x, out var g) && person is not null ? person(g) : "die Person";
        return baustein switch
        {
            "NichtVerfuegbar" => $"{TageText(Wochentage(p["tage"]))}: {(p["von"] == p["bis"] ? $"in der {p["von"]}. Stunde" : $"{p["von"]}.–{p["bis"]}. Stunde")} {moeglichst}nicht ({Wer()})",
            "UngernFach" => $"{Wer()}: möglichst keine Vertretung in {p["fach"]}",
            "HoechstensJeTag" => $"{Wer()}: höchstens {p["anzahl"]} Vertretung(en) je Tag",
            "HoechstensJeWoche" => $"{Wer()}: höchstens {p["anzahl"]} Vertretung(en) je Woche",
            "VertretungsartVorrang" => $"Klassen bis Jahrgang {p["bisJahrgang"]}: kein ersatzloser Entfall",
            "FreierTag" => $"{Wer()}: {moeglichst}frei am {TageText(Wochentage(p["tage"]))}",
            "Trennung" => "zwei Kinder nicht in dieselbe Klasse (vertraulich)",
            "Freundeswunsch" => $"Freundeswunsch (Rang {p.GetValueOrDefault("rang", "1")})",
            "NichtInRandstunde" => $"{F()}{J()}: {moeglichst}nicht in der ersten oder letzten Stunde",
            "Doppelstunde" => p.GetValueOrDefault("anzahl") == "alle" ? $"{F()}{J()}: {moeglichst}immer als Doppelstunde" : $"{F()}{J()}: {moeglichst}{p.GetValueOrDefault("anzahl", "1")} Doppelstunde(n)",
            "RaumMerkmal" => $"{F()}{J()}: {moeglichst}in einem Raum mit Merkmal „{p.GetValueOrDefault("merkmal")}“",
            "FachTaeglich" => $"{F()}{J()}: {moeglichst}an jedem Unterrichtstag",
            "NichtHintereinander" => $"{F()}{J()}: {moeglichst}nicht direkt nacheinander",
            "NichtNachStunde" => $"{F()}{J()}: {moeglichst}nicht nach der {p.GetValueOrDefault("stunde")}. Stunde",
            "NichtInStunden" => $"{F()}{J()}: {moeglichst}nicht in der {string.Join(".–", Liste(p.GetValueOrDefault("stunden")))}. Stunde",
            "FachHoechstensJeTag" => $"{F()}{J()}: {moeglichst}höchstens {p.GetValueOrDefault("anzahl")} Stunde(n) am Tag",
            "NichtAnFolgetagen" => $"{F()}{J()}: {moeglichst}nicht an zwei aufeinanderfolgenden Tagen",
            _ => Finden(baustein)?.Bedeutung ?? baustein,
        };
    }
}
