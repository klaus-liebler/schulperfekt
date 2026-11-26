using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Mandanten;

namespace SchulPerfekt.Application.Landesprofile;

/// <summary>
/// Landesprofil (FK-00): versionierte Schlüsseltabellen und Regeln eines Bundeslandes als Daten im Repository
/// (<c>landesprofile/nrw</c>, <c>landesprofile/bw</c>). Rechtliche Angaben sind konfigurierbare Regeln; Unverifiziertes trägt „⚑ prüfen“.
/// </summary>
public sealed record Landesprofil
{
    public required string Kuerzel { get; init; }

    public required string Name { get; init; }

    public int Version { get; init; }

    public DateOnly GueltigAb { get; init; }

    public string Landesprogramm { get; init; } = string.Empty;

    public IReadOnlyList<Schluesseleintrag> Schulformen { get; init; } = [];

    public IReadOnlyList<Fachvorgabe> Faecher { get; init; } = [];

    public IReadOnlyList<Stundentafelzeile> Stundentafeln { get; init; } = [];

    public IReadOnlyList<Ferienzeitraum> Ferien { get; init; } = [];

    public IReadOnlyList<Feiertag> Feiertage { get; init; } = [];

    public IReadOnlyList<Schluesseleintrag> Abgangsgruende { get; init; } = [];

    public IReadOnlyList<Schluesseleintrag> Massnahmenstatistik { get; init; } = [];

    public IReadOnlyList<Regelrahmen> Regeln { get; init; } = [];

    public IReadOnlyList<Merkmalvorgabe> Merkmalarten { get; init; } = [];

    public IReadOnlyList<Kriteriumvorgabe> Aufnahmekriterien { get; init; } = [];

    public IReadOnlyList<Schluesseleintrag> Nachweisarten { get; init; } = [];

    public int Volljaehrigkeit { get; init; } = 18;

    public int Einschulungsalter { get; init; } = 6;

    /// <summary>Stichtag für das Einschulungsalter (Monat/Tag), z. B. „09-30“.</summary>
    public string EinschulungsStichtag { get; init; } = "09-30";

    /// <summary>Beginn des zweiten Schulhalbjahres (Monat-Tag), z. B. „02-01“ ⚑ prüfen.</summary>
    public string HalbjahrBeginn { get; init; } = "02-01";

    /// <summary>Welche Zeugnisse es je Jahrgang und Halbjahr gibt (FA-606, FA-610).</summary>
    public IReadOnlyList<Zeugnisregel> Zeugnisse { get; init; } = [];

    /// <summary>Kompetenzbereiche je Fach laut Lehrplan (Kompetenzraster, FA-610).</summary>
    public IReadOnlyList<Kompetenzvorgabe> Kompetenzbereiche { get; init; } = [];

    /// <summary>Gymnasiale Oberstufe (FA-308, FA-602, FA-604): Stufen, Fächer, Belegregeln, Klausurgrenzen; leer, wenn das Profil keine hat.</summary>
    public Oberstufenvorgabe? Oberstufe { get; init; }

    /// <summary>Ab diesem Jahrgang werden Leistungen in Punkten (0–15) statt Noten dargestellt.</summary>
    public bool Punkte(int jahrgang) => Oberstufe is { } o && jahrgang >= o.PunkteAbJahrgang;

    /// <summary>Halbjahr (1 oder 2) eines Tages im Schuljahr, das am <paramref name="schuljahrBeginn"/> beginnt.</summary>
    public int Halbjahr(DateOnly schuljahrBeginn, DateOnly tag)
    {
        var teile = HalbjahrBeginn.Split('-');
        var grenze = new DateOnly(schuljahrBeginn.Year + 1, int.Parse(teile[0], CultureInfo.InvariantCulture), int.Parse(teile[1], CultureInfo.InvariantCulture));
        return tag < grenze ? 1 : 2;
    }

    public Regelrahmen Regel(string schluessel) =>
        Regeln.FirstOrDefault(r => r.Schluessel == schluessel)
        ?? throw new InvalidOperationException($"Regel „{schluessel}“ fehlt im Landesprofil {Kuerzel}.");
}

public sealed record Schluesseleintrag(string Schluessel, string Text, string? Hinweis = null);

public sealed record Fachvorgabe(string Kuerzel, string Name, string Landesschluessel);

public sealed record Stundentafelzeile(string Schulform, int Jahrgang, string Fach, decimal Wochenstunden);

public sealed record Ferienzeitraum(string Name, DateOnly Von, DateOnly Bis);

public sealed record Feiertag(DateOnly Datum, string Name);

/// <summary>Zeugnis eines Jahrgangs und Halbjahres: Art (Bericht, Noten oder beides), Arbeits- und Sozialverhalten, Empfehlung für die weiterführende Schule.</summary>
public sealed record Zeugnisregel(int Jahrgang, int Halbjahr, string Art, bool ArbeitsSozialverhalten, bool Empfehlung, string? Hinweis);

public sealed record Kompetenzvorgabe(string Fach, IReadOnlyList<string> Bereiche);

/// <summary>Vorgaben der gymnasialen Oberstufe aus dem Landesprofil (APO-GOSt in NRW ⚑ prüfen).</summary>
public sealed record Oberstufenvorgabe
{
    public string Quelle { get; init; } = string.Empty;

    public string? Hinweis { get; init; }

    public IReadOnlyList<Oberstufenstufe> Stufen { get; init; } = [];

    public int PunkteAbJahrgang { get; init; } = 11;

    public int GrundkursStunden { get; init; } = 3;

    public int LeistungskursStunden { get; init; } = 5;

    public int KlausurenProTag { get; init; } = 1;

    public int KlausurenProWoche { get; init; } = 3;

    public IReadOnlyList<Oberstufenfach> Faecher { get; init; } = [];

    public IReadOnlyList<SchulPerfekt.Fachregeln.Belegregel> Belegregeln { get; init; } = [];

    public Oberstufenstufe? Stufe(int jahrgang) => Stufen.FirstOrDefault(s => s.Jahrgang == jahrgang);

    public int Wochenstunden(SchulPerfekt.Fachregeln.Fachwahl w) => w.Niveau == SchulPerfekt.Fachregeln.Kursniveau.LK ? LeistungskursStunden : GrundkursStunden;
}

public sealed record Oberstufenstufe(string Kuerzel, int Jahrgang);

/// <summary>Fach der Oberstufe mit Aufgabenfeld (I, II, III, Rel, SP) und ob es als Leistungskurs angeboten werden darf.</summary>
public sealed record Oberstufenfach(string Fach, string Aufgabenfeld, bool Leistungskurs);

public sealed record Merkmalvorgabe(string Schluessel, string Name, string Werttyp, bool PflichtFuerSchueler, string Schutzstufe, IReadOnlyList<string>? Auswahl);

public sealed record Kriteriumvorgabe(int Reihenfolge, string Baustein, int? Parameter, string Quelle);

/// <summary>
/// Rahmen einer Regel (FK-00 R16): Standardwert und erlaubte Spanne bzw. Richtung (nur verschärfen). Typ „zahl“, „uhrzeit“, „janein“.
/// </summary>
public sealed record Regelrahmen(
    string Schluessel,
    string Name,
    string Typ,
    string Standard,
    string? Minimum,
    string? Maximum,
    string Quelle,
    bool Pruefen,
    string? Beschreibung);

/// <summary>Zugriff auf die geladenen Landesprofile.</summary>
public interface ILandesprofile
{
    Landesprofil Profil(string kuerzel);

    IReadOnlyList<Landesprofil> Alle { get; }
}

/// <summary>Wert einer Regel mit Quelle für Begründungen (FK-00 R17).</summary>
public sealed record Regelwert(string Schluessel, string Name, string Wert, string Quelle)
{
    public int AlsZahl => int.Parse(Wert, CultureInfo.InvariantCulture);

    public TimeOnly AlsUhrzeit => TimeOnly.ParseExact(Wert, "HH:mm", CultureInfo.InvariantCulture);

    public bool AlsJaNein => Wert is "ja" or "true";

    public string Begruendung => $"{Quelle} „{Name}“ = {Wert}";
}

/// <summary>Schulregeln innerhalb des Landesrahmens lesen und setzen (FK-00 R16, R17).</summary>
public sealed class Schulregeln(Datenbank db, ILandesprofile profile)
{
    public async Task<Landesprofil> ProfilAsync(Guid schuleId, CancellationToken abbruch = default)
    {
        var kuerzel = await db.Q<Schule>().Where(s => s.Id == schuleId).Select(s => s.Landesprofil).SingleAsync(abbruch);
        return profile.Profil(kuerzel);
    }

    public async Task<Regelwert> WertAsync(Guid schuleId, string schluessel, DateOnly tag, CancellationToken abbruch = default)
    {
        var profil = await ProfilAsync(schuleId, abbruch);
        var rahmen = profil.Regel(schluessel);
        var schulwert = await db.Gueltig<Schulregel>(tag).Include(r => r.ErfasstDurch)
            .Where(r => r.SchuleId == schuleId && r.Schluessel == schluessel).SingleOrDefaultAsync(abbruch);
        return schulwert is null
            ? new Regelwert(schluessel, rahmen.Name, rahmen.Standard, $"Landesprofil {profil.Kuerzel.ToUpperInvariant()}{(rahmen.Pruefen ? " (⚑ prüfen)" : "")}")
            : new Regelwert(schluessel, rahmen.Name, schulwert.Wert, $"Schulregel, gültig seit {schulwert.GueltigVon:dd.MM.yyyy}");
    }

    /// <summary>Prüft, ob ein Wert im Rahmen des Landesprofils liegt (R16).</summary>
    public static Freigabe ImRahmen(Regelrahmen rahmen, string wert)
    {
        switch (rahmen.Typ)
        {
            case "zahl":
                if (!int.TryParse(wert, NumberStyles.Integer, CultureInfo.InvariantCulture, out var z))
                {
                    return Freigabe.Nein("REGEL_WERT_UNGUELTIG", $"„{wert}“ ist keine ganze Zahl.");
                }

                if (rahmen.Minimum is { } min && z < int.Parse(min, CultureInfo.InvariantCulture)
                    || rahmen.Maximum is { } max && z > int.Parse(max, CultureInfo.InvariantCulture))
                {
                    return Freigabe.Nein("REGEL_AUSSERHALB_RAHMEN",
                        $"„{rahmen.Name}“ muss laut Landesprofil zwischen {rahmen.Minimum ?? "–"} und {rahmen.Maximum ?? "–"} liegen.");
                }

                return Freigabe.Ja;
            case "uhrzeit":
                if (!TimeOnly.TryParseExact(wert, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var u))
                {
                    return Freigabe.Nein("REGEL_WERT_UNGUELTIG", $"„{wert}“ ist keine Uhrzeit (SS:MM).");
                }

                if (rahmen.Minimum is { } umin && u < TimeOnly.ParseExact(umin, "HH:mm", CultureInfo.InvariantCulture)
                    || rahmen.Maximum is { } umax && u > TimeOnly.ParseExact(umax, "HH:mm", CultureInfo.InvariantCulture))
                {
                    return Freigabe.Nein("REGEL_AUSSERHALB_RAHMEN", $"„{rahmen.Name}“ muss zwischen {rahmen.Minimum} und {rahmen.Maximum} liegen.");
                }

                return Freigabe.Ja;
            case "janein":
                return wert is "ja" or "nein" ? Freigabe.Ja : Freigabe.Nein("REGEL_WERT_UNGUELTIG", "Bitte „ja“ oder „nein“.");
            default:
                return Freigabe.Ja;
        }
    }
}

/// <summary>Bekannte Regelschlüssel (Landesprofil-Datei „regeln“).</summary>
public static class Regelschluessel
{
    public const string NachfrageNachStunde = "Nachfrage.NachStunde";
    public const string EskalationUhrzeit = "Nachfrage.Eskalation";
    public const string KrankmeldungEntschuldigt = "Krankmeldung.EntschuldigtBisBeginn";
    public const string EntschuldigungsfristTage = "Entschuldigung.FristTage";
    public const string AttestAbTag = "Attest.AbTag";
    public const string BeurlaubungKlassenleitungTage = "Beurlaubung.KlassenleitungBisTage";
    public const string BestaetigungsfristTage = "Bestaetigung.FristTage";
    public const string KontoUebergangTage = "Konto.UebergangsfristTage";
    public const string PasswortAltersgrenze = "Passwort.AltersgrenzeLehrkraft";
    public const string BeweglicheFerientage = "Kalender.BeweglicheFerientageHoechstens";
    public const string VertretungsplanungDarfFreigeben = "Vertretung.PlanungDarfFreigeben";
    public const string KenntnisnahmeMinuten = "Vertretung.KenntnisnahmeMinutenVorher";
    public const string NieEntfallBisJahrgang = "Vertretung.NieEntfallBisJahrgang";
    public const string ErfassungOhneGrundTage = "Klassenbuch.ErfassungOhneGrundTage";
    public const string FreundeswuenscheHoechstens = "Klassenbildung.FreundeswuenscheHoechstens";
    public const string Klassenhoechstgroesse = "Klassenbildung.Hoechstgroesse";
    public const string TrockenlaufAufbewahrungTage = "Trockenlauf.AufbewahrungTage";
    public const string AnnahmefristTage = "Aufnahme.AnnahmefristTage";
    public const string FehlzeitenEinsichtAb = "Fehlzeiten.EinsichtSchuelerAb";
}
