using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Mandanten;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Web.Sicherheit;

using CorePerfect.Sicherheit;

namespace SchulPerfekt.Web.Zugang;

/// <summary>
/// Brücke des Bausteins „Anmeldung“ zu SchulPerfekt (systemeigen, seit 28.11.2026): Konten sind die Konten des Fachmodells (FK-01, eines je
/// Person); die Sitzung trägt dieselben Angaben wie bisher (Konto, Person, Schule, Kontext, Kontoart), sodass Rechteprüfung, Mandantentrennung
/// und Übungsumgebung unverändert bleiben. Passwort, zweiter Faktor, Passkeys und externe Anbieter verwaltet ASP.NET Core Identity.
/// </summary>
internal sealed class SchulPerfektBruecke(Datenbank db, Ausfuehrung ausfuehrung, IProtokoll protokoll, IConfiguration k)
    : IAnmeldeBruecke
{
    /// <summary>Rollen, die Freigaben erteilen oder das System verwalten (FK-01 R6): zweiter Faktor Pflicht.</summary>
    public static readonly IReadOnlySet<Rolle> PflichtZumZweitenFaktor = new HashSet<Rolle>
    {
        Rolle.Schulleitung, Rolle.Vertretungsplanung, Rolle.Stundenplanung, Rolle.Systemverwaltung,
    };

    private sealed record Stand(Konto Konto, string Name, Guid? Schule, Ausfuehrungskontext Kontext, IReadOnlyList<Rolle> Rollen, bool Aktiv);

    // Je Anfrage zwischengespeichert: Claims() folgt in der Anmeldung immer direkt auf KontoAsync()
    private readonly Dictionary<Guid, Stand> stand = [];

    public string Produkt => "SchulPerfekt";

    /// <summary>Klick-Anmeldung: Testsystem bzw. Entwicklung (Anmeldung:Testanmeldung), Schulungsbetrieb (FK-14) und Lerninstanz.</summary>
    public bool TestanmeldungErlaubt =>
        k.GetValue("Anmeldung:Testanmeldung", false) || k.GetValue("Schulung:Aktiv", false)
        || string.Equals(k["Instanz:Art"], "Lernen", StringComparison.OrdinalIgnoreCase);

    private async Task<Stand?> StandAsync(Konto? konto, CancellationToken abbruch)
    {
        if (konto is null)
        {
            return null;
        }

        if (stand.TryGetValue(konto.Id, out var s))
        {
            return s;
        }

        var heute = ausfuehrung.Heute;
        var name = konto.Dienstbezeichnung
                   ?? await db.Gueltig<Personenname>(heute).Where(n => n.PersonId == konto.PersonId).Select(n => (n.Rufname ?? n.Vorname) + " " + n.Nachname)
                       .FirstOrDefaultAsync(abbruch)
                   ?? konto.Benutzername;
        var (schule, kontext) = await Sicherheit.AnmeldeEndpunkte.SchuleAsync(db, konto.PersonId, heute);
        var rollen = await db.Gueltig<Rollenvergabe>(heute).Where(r => r.PersonId == konto.PersonId).Select(r => r.Rolle).Distinct().ToListAsync(abbruch);
        var status = await db.Gueltig<KontoStatusVersion>(heute).Where(v => v.KontoId == konto.Id).Select(v => (Kontostatus?)v.Status).FirstOrDefaultAsync(abbruch);
        s = new Stand(konto, name, schule, kontext, rollen, status is not (Kontostatus.Gesperrt or Kontostatus.Geloescht));
        stand[konto.Id] = s;
        return s;
    }

    private static Fachkonto Fach(Stand s, string? beschreibung = null) => new(s.Konto.Id, s.Konto.Benutzername, s.Name, null,
        beschreibung is not null ? [beschreibung] : [KontoartText(s.Konto.Art), .. s.Rollen.Select(r => r.ToString())], s.Aktiv,
        s.Rollen.Any(PflichtZumZweitenFaktor.Contains));

    private static string KontoartText(Kontoart art) => art switch
    {
        Kontoart.Beschaeftigte => "Beschäftigte",
        Kontoart.Schueler => "Schüler/in",
        _ => art.ToString(),
    };

    public async Task<Fachkonto?> KontoAsync(Guid id, CancellationToken abbruch = default)
        => await StandAsync(await db.Q<Konto>().SingleOrDefaultAsync(x => x.Id == id, abbruch), abbruch) is { } s ? Fach(s) : null;

    public async Task<Fachkonto?> KontoNachKennungAsync(string kennung, CancellationToken abbruch = default)
    {
        var name = kennung.Trim().ToLowerInvariant();
        return await StandAsync(await db.Q<Konto>().SingleOrDefaultAsync(x => x.Benutzername == name, abbruch), abbruch) is { } s ? Fach(s) : null;
    }

    /// <summary>Konten tragen keine Mailadresse (sie steht an der Person) – keine Zuordnung über die Mail.</summary>
    public Task<Fachkonto?> KontoNachMailAsync(string email, CancellationToken abbruch = default) => Task.FromResult<Fachkonto?>(null);

    /// <summary>Übungszugang: ausgewählte Konten der Demoschulen mit Beschreibung (wie die frühere Testanmeldung).</summary>
    public async Task<IReadOnlyList<Fachkonto>> KontenAsync(CancellationToken abbruch = default)
    {
        var liste = new List<Fachkonto>();
        foreach (var (benutzername, beschreibung) in await Uebungskonten.AuswahlAsync(db, ausfuehrung.Heute, abbruch))
        {
            if (await StandAsync(await db.Q<Konto>().SingleOrDefaultAsync(x => x.Benutzername == benutzername, abbruch), abbruch) is { } s)
            {
                liste.Add(Fach(s, beschreibung));
            }
        }

        return liste;
    }

    public IEnumerable<Claim> Claims(Fachkonto konto)
    {
        ArgumentNullException.ThrowIfNull(konto);
        if (!stand.TryGetValue(konto.Id, out var s))
        {
            s = StandAsync(db.Q<Konto>().Single(x => x.Id == konto.Id), CancellationToken.None).GetAwaiter().GetResult()!;
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, s.Name),
            new(ClaimTypes.NameIdentifier, s.Konto.Id.ToString()),
            new(Anspruch.KontoId, s.Konto.Id.ToString()),
            new(Anspruch.PersonId, s.Konto.PersonId.ToString()),
            new(Anspruch.Kontext, s.Kontext.ToString()),
            new(ClaimTypes.Role, s.Konto.Art.ToString()),
        };
        if (s.Schule is { } schule)
        {
            claims.Add(new(Anspruch.SchuleId, schule.ToString()));
        }

        return claims;
    }

    /// <summary>
    /// Sitzung neu gebildet (Stempelprüfung): Angaben der Übungsumgebung übernehmen – die Übungsidentität kennt das echte Konto nur aus der
    /// Sitzung (FK-11 R13).
    /// </summary>
    public static void SitzungUebernehmen(ClaimsPrincipal alt, ClaimsIdentity neu)
    {
        ArgumentNullException.ThrowIfNull(alt);
        ArgumentNullException.ThrowIfNull(neu);
        if (alt.FindFirst(Anspruch.EchteKontoId) is { } echt && !neu.HasClaim(c => c.Type == Anspruch.EchteKontoId))
        {
            neu.AddClaim(new Claim(echt.Type, echt.Value));
        }
    }

    public bool IstVerwaltung(ClaimsPrincipal benutzer)
    {
        ArgumentNullException.ThrowIfNull(benutzer);
        return Anspruch.Wert(benutzer, Anspruch.PersonId) is { } person
               && db.Gueltig<Rollenvergabe>(ausfuehrung.Heute).Any(r => r.PersonId == person && r.Rolle == Rolle.Systemverwaltung);
    }

    public async Task ProtokollierenAsync(string art, Guid? konto, string text, CancellationToken abbruch = default)
        => await protokoll.SchreibenAsync(Protokollart.Anmeldung, null, konto, "Konto", konto, $"{art}: {text}", abbruch);
}

/// <summary>Ausgewählte Konten der Demoschulen für den Übungszugang (Grundschule am Lindenhof, Demo-Gymnasium Oberstufe).</summary>
public static class Uebungskonten
{
    private static readonly (string Beschreibung, string Vorname, string Nachname, string Gruppe)[] Wichtige =
    [
        ("Schulleitung", "Annette", "Brenner", "Schulleitung und Verwaltung"),
        ("Konrektor, Vertretungs- und Stundenplanung, Klassenleitung 1a", "Tobias", "Kranz", "Schulleitung und Verwaltung"),
        ("Sekretariat", "Birgit", "Hartmann", "Schulleitung und Verwaltung"),
        ("Systemverwaltung, Datenschutz", "Leon", "Martens", "Schulleitung und Verwaltung"),
        ("Offener Ganztag", "Tanja", "Roth", "Schulleitung und Verwaltung"),
        ("Hausmeister", "Ralf", "Kuhn", "Schulleitung und Verwaltung"),
        ("Schulverwaltungsamt der Stadt Lindenbrück", "Doris", "Lehmann", "Träger und Aufsicht"),
        ("Schulamt", "Markus", "Feld", "Träger und Aufsicht"),
        ("Klassenleitung 1b, Mutter von Emre (1a)", "Selin", "Yilmaz", "Lehrkräfte"),
        ("Klassenleitung 2b", "Katrin", "Lorenz", "Lehrkräfte"),
        ("Fachlehrkraft Sport", "Jonas", "Brandt", "Lehrkräfte"),
        ("Fachlehrkraft Englisch, Teilzeit", "Peter", "Hansen", "Lehrkräfte"),
        ("Klassenleitung 4d", "Carina", "Vogel", "Lehrkräfte"),
        ("Religion, Vertrauenslehrkraft (Kummerkasten)", "Ruth", "Sommer", "Lehrkräfte"),
        ("Schülerin der 4d (Schüler-App)", "Lena", "Vogt", "Kinder"),
        ("Mutter von Mia (2b), Wechselmodell", "Julia", "Berger", "Eltern"),
        ("Vater von Mia (2b), Wechselmodell", "Stefan", "Krause", "Eltern"),
        ("Mutter von Noah (1a), alleiniges Sorgerecht", "Sandra", "Schäfer", "Eltern"),
        ("Mutter von Ben (1a) und Lena (4d)", "Katharina", "Vogt", "Eltern"),
    ];

    /// <returns>Benutzername und Beschreibung (Gruppe · Aufgabe) in der Reihenfolge der Anmeldeseite.</returns>
    public static async Task<IReadOnlyList<(string Benutzername, string Beschreibung)>> AuswahlAsync(Datenbank db, DateOnly heute, CancellationToken abbruch = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        var liste = new List<(string, string)>();
        var demo = await db.Q<Schule>().Where(s => s.Schulnummer == "199001").Select(s => s.Id).FirstOrDefaultAsync(abbruch);
        var personenDerDemo = db.Gueltig<Zugehoerigkeit>(heute).Where(z => z.SchuleId == demo).Select(z => z.PersonId);
        var elternDerDemo = db.Q<Sorgebeziehung>().Where(s => personenDerDemo.Contains(s.KindId)).Select(s => s.PersonId);
        foreach (var w in Wichtige)
        {
            var konto = await (from k in db.Q<Konto>()
                               join n in db.Q<Personenname>().Where(n => n.ErsetztDurchId == null) on k.PersonId equals n.PersonId
                               where n.Vorname == w.Vorname && n.Nachname == w.Nachname && (personenDerDemo.Contains(k.PersonId) || elternDerDemo.Contains(k.PersonId))
                               select k.Benutzername).FirstOrDefaultAsync(abbruch);
            if (konto is not null)
            {
                liste.Add((konto, $"{w.Gruppe} · {w.Beschreibung}"));
            }
        }

        // Demo-Gymnasium (Oberstufe): Leitung, Stufenleitungen, Beratung und die Schülerkonten
        var gy = await db.Q<Schule>().Where(s => s.Schulnummer == "199002").Select(s => s.Id).FirstOrDefaultAsync(abbruch);
        if (gy != Guid.Empty)
        {
            var personenGy = db.Gueltig<Zugehoerigkeit>(heute).Where(z => z.SchuleId == gy).Select(z => z.PersonId);
            var gymnasium = await (from k in db.Q<Konto>()
                                   join n in db.Q<Personenname>().Where(n => n.ErsetztDurchId == null) on k.PersonId equals n.PersonId
                                   where personenGy.Contains(k.PersonId)
                                   select new { k.Benutzername, k.Art, n.Vorname, n.Nachname }).ToListAsync(abbruch);
            var rollen = new Dictionary<string, string>
            {
                ["Albrecht"] = "Schulleitung", ["Oberhaus"] = "Stufenleitung Q1, Oberstufenkoordination", ["Kowalski"] = "Stufenleitung EF", ["Arslan"] = "Beratungslehrkraft",
            };
            foreach (var k in gymnasium.Where(k => rollen.ContainsKey(k.Nachname) || k.Art == Kontoart.Schueler).OrderBy(k => k.Art).ThenBy(k => k.Nachname, StringComparer.Ordinal))
            {
                liste.Add((k.Benutzername, $"Gymnasium Lindenbrück (Oberstufe) · {rollen.GetValueOrDefault(k.Nachname, "Schüler/in der Oberstufe")}"));
            }
        }

        return liste;
    }
}
