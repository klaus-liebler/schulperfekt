using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Querschnitt;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Planung;

namespace SchulPerfekt.Application.Ki;

/// <summary>Anfrage an einen KI-Anbieter: benannte Funktion, pseudonymisierte Eingabe, Kontext (Katalog, Zeitraster, Fächer).</summary>
public sealed record KiAnfrage(string Funktion, string Eingabe, IReadOnlyDictionary<string, string> Kontext);

public sealed record KiAntwort(string Modell, string Ausgabe, decimal KostenEuro);

/// <summary>Port zu einem Sprachmodell (FK-10): Cloud-API oder lokal; liefert strukturierte Ausgabe nach Schema.</summary>
public interface IKiAnbieter
{
    string Name { get; }

    bool Lokal { get; }

    Task<KiAntwort> AufrufenAsync(KiAnfrage anfrage, CancellationToken abbruch);
}

/// <summary>Ausgabeschema „Restriktion übersetzen“ (UC-2201).</summary>
public sealed record KiRegel(string Baustein, Dictionary<string, string> Parameter, string Haerte, string Gewicht, string Klartext);

public sealed record KiNichtAbbildbar(string Text, string Grund);

public sealed record KiUebersetzung(List<KiRegel> Regeln, List<KiNichtAbbildbar> NichtAbbildbar, List<string> Hinweise);

/// <summary>Geprüftes Ergebnis mit Kennzeichnung (R4, R5); bei fehlgeschlagener Prüfung nur die gültigen Teile plus Fallback-Hinweis.</summary>
public sealed record Regelvorschlag(string Baustein, IReadOnlyDictionary<string, string> Parameter, Planung.Haerte Haerte, Gewicht Gewicht, string Klartext);

public sealed record KiErgebnis(Guid? AufrufId, bool KiGenutzt, IReadOnlyList<Regelvorschlag> Regeln, IReadOnlyList<KiNichtAbbildbar> NichtAbbildbar, IReadOnlyList<string> Hinweise,
    string? Fallbackgrund);

/// <summary>Pseudonymisierung für einen Aufruf (FK-10 R2, R3): Namen der Schule → Kürzel, Zuordnung bleibt im System.</summary>
public sealed class Pseudonymisierung
{
    private readonly Dictionary<string, string> hin = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> zurueck = new(StringComparer.Ordinal);

    public string Kuerzel(string klar, string praefix)
    {
        if (!hin.TryGetValue(klar, out var k))
        {
            k = $"{praefix}_{hin.Count + 1:00}";
            hin[klar] = k;
            zurueck[k] = klar;
        }

        return k;
    }

    public string Ersetzen(string text, IEnumerable<string> namen, string praefix)
    {
        foreach (var n in namen.Where(n => n.Length >= 3).OrderByDescending(n => n.Length))
        {
            text = Regex.Replace(text, $@"\b(Herrn?|Frau)?\s*{Regex.Escape(n)}\b", _ => Kuerzel(n, praefix), RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
        }

        return text;
    }

    public string Rueck(string kuerzel) => zurueck.GetValueOrDefault(kuerzel, kuerzel);
}

/// <summary>
/// KI-Funktionen mit Freigabeprüfung, Pseudonymisierung, Schema- und Fachprüfung, Protokoll (FK-10 „Ablauf eines KI-Aufrufs“).
/// KI entscheidet nie; ohne KI greift das Formular aus dem Bausteinkatalog (R7, FA-413).
/// </summary>
public sealed class KiDienst(Datenbank db, Ausfuehrung ausfuehrung, IEnumerable<IKiAnbieter> anbieter)
{
    private static readonly string[] Gesundheitsbegriffe = ["chemo", "therapie", "krank", "diagnose", "arzt", "ärzt", "schwanger", "operation", "reha", "depression", "behinderung", "klinik"];

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>Funktion je Schule ein/aus (Schulregel „Ki.RestriktionUebersetzen“, Standard ein).</summary>
    public async Task<bool> AktivAsync(string funktion, CancellationToken abbruch = default) =>
        !await db.Gueltig<Domain.Mandanten.Schulregel>(ausfuehrung.Heute).AnyAsync(r => r.SchuleId == ausfuehrung.Schule && r.Schluessel == $"Ki.{funktion}" && r.Wert == "nein", abbruch);

    /// <summary>„Restriktion übersetzen“ (UC-2201): Wunschtext der Lehrkraft → Bausteine mit Parametern.</summary>
    public async Task<KiErgebnis> RestriktionUebersetzenAsync(Guid personId, string wunschtext, CancellationToken abbruch = default)
    {
        var tag = ausfuehrung.Heute;
        var hinweise = new List<string>();
        var ki = anbieter.FirstOrDefault();
        if (ki is null || !await AktivAsync("RestriktionUebersetzen", abbruch))
        {
            return new(null, false, [], [], [], "Die KI-Funktion ist an dieser Schule ausgeschaltet. Bitte die Regel im Formular anlegen.");
        }

        // Vorprüfung: Begründungen mit Gesundheitsbezug werden vor dem Aufruf entfernt (Grenzfall „Chemotherapie“).
        var saetze = Regex.Split(wunschtext, @"(?<=[.!?;])\s+|,\s*(?=weil|da\b)", RegexOptions.None, TimeSpan.FromSeconds(1)).ToList();
        var bereinigt = new List<string>();
        foreach (var satz in saetze)
        {
            var teil = satz;
            var grund = Regex.Match(teil, @"\b(weil|da|wegen)\b.*$", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
            if (grund.Success)
            {
                if (Gesundheitsbegriffe.Any(g => grund.Value.Contains(g, StringComparison.OrdinalIgnoreCase)))
                {
                    hinweise.Add("Ein Grund mit Gesundheitsbezug wurde vor dem Aufruf entfernt und wird nicht gespeichert. Harte Regeln bestätigt nur die Schulleitung (FK-05 R3).");
                }
                else
                {
                    hinweise.Add($"Der Grund „{grund.Value.Trim().TrimEnd('.')}“ wird nicht gespeichert.");
                }

                teil = teil[..grund.Index];
            }

            bereinigt.Add(teil.Trim());
        }

        // Pseudonymisieren: Personen, Lerngruppen, Räume der Schule → Kürzel (R2)
        var p = new Pseudonymisierung();
        var ich = p.Kuerzel(personId.ToString(), "L");
        var namen = await db.Gueltig<Personenname>(tag).Join(db.Gueltig<Zugehoerigkeit>(tag).Where(z => z.SchuleId == ausfuehrung.Schule), n => n.PersonId, z => z.PersonId, (n, z) => n.Nachname)
            .Distinct().ToListAsync(abbruch);
        var text = p.Ersetzen(string.Join(". ", bereinigt.Where(b => b.Length > 0)), namen, "L");
        var zeiten = await db.Gueltig<Zeitfenster>(tag).Where(z => z.Art == Zeitfensterart.Stunde)
            .Join(db.Q<Zeitraster>().Where(r => r.SchuleId == ausfuehrung.Schule), z => z.ZeitrasterId, r => r.Id, (z, r) => z).OrderBy(z => z.Nummer).ToListAsync(abbruch);
        var faecher = await db.Gueltig<Fachangaben>(tag).Join(db.Q<Fach>().Where(f => f.SchuleId == ausfuehrung.Schule), a => a.FachId, f => f.Id, (a, f) => a)
            .Select(a => new { a.Kuerzel, a.Name }).ToListAsync(abbruch);
        var gruppen = await db.Gueltig<Faechergruppenangaben>(tag).Join(db.Q<Faechergruppe>().Where(g => g.SchuleId == ausfuehrung.Schule), n => n.FaechergruppeId, g => g.Id, (n, g) => n.Name)
            .ToListAsync(abbruch);
        var merkmale = await db.Gueltig<Raummerkmal>(tag).Join(db.Q<Raum>().Where(r => r.SchuleId == ausfuehrung.Schule), m => m.RaumId, r => r.Id, (m, r) => m.Merkmal).Distinct()
            .ToListAsync(abbruch);
        var kontext = new Dictionary<string, string>
        {
            ["faechergruppen"] = string.Join(";", gruppen),
            ["raummerkmale"] = string.Join(";", merkmale),
            ["person"] = ich,
            ["katalog"] = string.Join(";", Bausteinkatalog.Alle.Where(b => b.Vertretung || b.Stundenplan).Select(b => $"{b.Name}({string.Join(",", b.Parameter.Select(x => x.Name))})")),
            ["zeitraster"] = string.Join(";", zeiten.Select(z => $"{z.Nummer}={z.Beginn:HH\\:mm}-{z.Ende:HH\\:mm}")),
            ["faecher"] = string.Join(";", faecher.Select(f => $"{f.Kuerzel}={f.Name}")),
        };
        var eingabe = new KiAnfrage("RestriktionUebersetzen", text, kontext);
        var pruefwert = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
        string ergebnisText;
        KiAntwort? antwort = null;
        KiUebersetzung? uebersetzung = null;
        try
        {
            antwort = await ki.AufrufenAsync(eingabe, abbruch);
            uebersetzung = JsonSerializer.Deserialize<KiUebersetzung>(antwort.Ausgabe, Json);
            ergebnisText = uebersetzung is null ? "Schema verletzt" : "geprüft";
        }
        catch (Exception fehler) when (fehler is JsonException or HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            ergebnisText = "Fallback (Anbieter nicht erreichbar oder Schema verletzt)";
        }

        var gueltig = new List<Regelvorschlag>();
        var fehlerhaft = 0;
        foreach (var r in uebersetzung?.Regeln ?? [])
        {
            var parameter = r.Parameter.ToDictionary(x => x.Key, x => x.Key == "person" ? (p.Rueck(x.Value) is var g && Guid.TryParse(g, out _) ? g : x.Value) : x.Value);
            var pruefung = Bausteinkatalog.Pruefen(r.Baustein, parameter, faecher.Select(f => f.Kuerzel).ToHashSet(), zeiten.Select(z => z.Nummer).DefaultIfEmpty(6).Max(),
                new HashSet<Guid> { personId }, gruppen.ToHashSet(), merkmale.ToHashSet());
            if (!pruefung.Gueltig)
            {
                fehlerhaft++;
                continue;
            }

            var haerte = Planung.Haerte.Weich; // Wünsche sind standardmäßig weich (FK-05 R3)
            var gewicht = Enum.TryParse<Gewicht>(r.Gewicht, true, out var gw) ? gw : Gewicht.Mittel;
            gueltig.Add(new Regelvorschlag(r.Baustein, parameter, haerte, gewicht, Bausteinkatalog.Klartext(r.Baustein, parameter, haerte, _ => "Sie")));
        }

        if (fehlerhaft > 0)
        {
            ergebnisText = "Prüfung teilweise fehlgeschlagen";
        }

        var aufruf = new KiAufruf
        {
            SchuleId = ausfuehrung.Schule, Funktion = "RestriktionUebersetzen", Anbieter = ki.Name, Modell = antwort?.Modell ?? "–", Zeitpunkt = ausfuehrung.Jetzt,
            EingabePruefwert = pruefwert, Ergebnis = ergebnisText, KostenEuro = antwort?.KostenEuro ?? 0, KontoId = ausfuehrung.KontoId,
        };
        db.Add(aufruf);
        await db.SaveChangesAsync(abbruch);
        var nichtAbbildbar = (uebersetzung?.NichtAbbildbar ?? []).Select(n => n with { Text = n.Text }).ToList();
        hinweise.AddRange(uebersetzung?.Hinweise ?? []);
        var fallback = uebersetzung is null ? "Die KI konnte das nicht sicher übersetzen. Bitte die Regel im Formular anlegen."
            : fehlerhaft > 0 ? $"Die KI konnte {fehlerhaft} Teil(e) nicht sicher übersetzen; das Formular ist mit den gültigen Teilen vorausgefüllt." : null;
        return new(aufruf.Id, true, gueltig, nichtAbbildbar, hinweise.Distinct().ToList(), fallback);
    }
}
