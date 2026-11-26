using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Statistik;

namespace SchulPerfekt.Application.Statistik;

public sealed record Clientzeile(Guid Id, string ClientId, string Name, IReadOnlyList<string> Adressen, bool Gesperrt, int AktiveSitzungen);

public sealed record Sitzungszeile(Guid Id, string Client, DateTimeOffset Beginn, DateTimeOffset Ablauf, DateTimeOffset? LetzteNutzung, bool Aktiv);

/// <summary>Gültige Agentensitzung: in wessen Namen der Agent handelt.</summary>
public sealed record Agentenkontext(Guid SitzungId, Guid KontoId, Guid PersonId, Guid SchuleId, string Client);

/// <summary>
/// KI-Agenten über MCP (FA-2207, FK-13 A4): OAuth 2.1 mit PKCE (S256) für vorab von der Systemverwaltung freigegebene Clients – keine
/// Selbstregistrierung (Entscheidung Klaus 23.11.2026). Der Agent handelt immer im Namen und mit den Rechten der Person, die zugestimmt hat;
/// Sitzungen sind widerrufbar, Clients sperrbar, Codes und Tokens werden nur als Prüfwert gespeichert.
/// </summary>
public sealed class AgentenDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte)
{
    public static readonly TimeSpan Codedauer = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan Sitzungsdauer = TimeSpan.FromHours(8);

    private static string Pruefwert(string s) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(s)));

    private static string Zufall(int bytes) => Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private Task VerwaltungAsync(CancellationToken abbruch) =>
        rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Ki, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);

    // ---------- Clients (Systemverwaltung) ----------

    public async Task<string> ClientAnlegenAsync(string name, IReadOnlyList<string> adressen, CancellationToken abbruch = default)
    {
        await VerwaltungAsync(abbruch);
        var gueltig = adressen.Select(a => a.Trim()).Where(a => a.Length > 0).ToList();
        if (string.IsNullOrWhiteSpace(name) || gueltig.Count == 0
            || gueltig.Any(a => !Uri.TryCreate(a, UriKind.Absolute, out var u) || !(u.Scheme == Uri.UriSchemeHttps || u.IsLoopback)))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Name und mindestens eine Rücksprungadresse (https oder http://localhost für Desktop-Clients) angeben.");
        }

        var v = vorgaenge.Neu("KI-Client freigegeben");
        var c = new Agentenclient { SchuleId = ausfuehrung.Schule, ClientId = "sc-" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8)), Name = name.Trim(), VorgangId = v.Id };
        db.Add(c);
        db.AddRange(gueltig.Select(a => new Agentenclientadresse { AgentenclientId = c.Id, Adresse = a }));
        vorgaenge.Bezug(v, nameof(Agentenclient), c.Id);
        await db.SaveChangesAsync(abbruch);
        return c.ClientId;
    }

    public async Task<IReadOnlyList<Clientzeile>> ClientsAsync(CancellationToken abbruch = default)
    {
        await VerwaltungAsync(abbruch);
        var clients = await db.Q<Agentenclient>().Where(c => c.SchuleId == ausfuehrung.Schule).OrderBy(c => c.Name).ToListAsync(abbruch);
        var ids = clients.Select(c => c.Id).ToList();
        var adressen = (await db.Q<Agentenclientadresse>().Where(a => ids.Contains(a.AgentenclientId)).ToListAsync(abbruch)).ToLookup(a => a.AgentenclientId, a => a.Adresse);
        var jetzt = ausfuehrung.Jetzt;
        var aktiv = await db.Q<Agentensitzung>().Where(s => ids.Contains(s.AgentenclientId) && s.WiderrufenUm == null && s.Ablauf > jetzt).GroupBy(s => s.AgentenclientId)
            .Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, abbruch);
        return clients.Select(c => new Clientzeile(c.Id, c.ClientId, c.Name, adressen[c.Id].ToList(), c.GesperrtUm is not null, aktiv.GetValueOrDefault(c.Id))).ToList();
    }

    public async Task SperrenAsync(Guid id, CancellationToken abbruch = default)
    {
        await VerwaltungAsync(abbruch);
        var c = await db.Q<Agentenclient>().SingleAsync(x => x.Id == id && x.SchuleId == ausfuehrung.Schule, abbruch);
        c.GesperrtUm ??= ausfuehrung.Jetzt;
        vorgaenge.Bezug(vorgaenge.Neu("KI-Client gesperrt", Umkehrbarkeit.NurKorrigierbar), nameof(Agentenclient), c.Id);
        await db.SaveChangesAsync(abbruch);
    }

    // ---------- OAuth ----------

    public async Task<Agentenclient?> ClientAsync(string clientId, CancellationToken abbruch = default) =>
        await db.Q<Agentenclient>().FirstOrDefaultAsync(c => c.ClientId == clientId && c.GesperrtUm == null, abbruch);

    public async Task<bool> AdresseErlaubtAsync(Agentenclient c, string adresse, CancellationToken abbruch = default) =>
        await db.Q<Agentenclientadresse>().AnyAsync(a => a.AgentenclientId == c.Id && a.Adresse == adresse, abbruch);

    /// <summary>Zustimmung der angemeldeten Person: einmaliger Code (5 Minuten), gebunden an Client, Rücksprungadresse und PKCE-Challenge.</summary>
    public async Task<string> AutorisierenAsync(string clientId, string adresse, string challenge, string methode, CancellationToken abbruch = default)
    {
        var c = await ClientAsync(clientId, abbruch) ?? throw new FachlicherFehler("CLIENT_UNBEKANNT", "Dieser KI-Client ist nicht freigegeben oder gesperrt.");
        if (!await AdresseErlaubtAsync(c, adresse, abbruch))
        {
            throw new FachlicherFehler("ADRESSE_UNBEKANNT", "Die Rücksprungadresse ist für diesen Client nicht eingetragen.");
        }

        if (methode != "S256" || challenge.Length < 43)
        {
            throw new FachlicherFehler("PKCE", "PKCE mit S256 ist Pflicht.");
        }

        if (c.SchuleId != ausfuehrung.Schule)
        {
            throw new FachlicherFehler("CLIENT_UNBEKANNT", "Dieser KI-Client ist an Ihrer Schule nicht freigegeben.");
        }

        var code = Zufall(32);
        db.Add(new Agentencode
        {
            AgentenclientId = c.Id, KontoId = ausfuehrung.KontoId ?? throw new FachlicherFehler("NICHT_ANGEMELDET", "Bitte anmelden."), SchuleId = ausfuehrung.Schule,
            CodePruefwert = Pruefwert(code), Challenge = challenge, Adresse = adresse, Ablauf = ausfuehrung.Jetzt + Codedauer,
        });
        vorgaenge.Bezug(vorgaenge.Neu("KI-Agent zugelassen", Umkehrbarkeit.Umkehrbar), nameof(Agentenclient), c.Id);
        await db.SaveChangesAsync(abbruch);
        return code;
    }

    /// <summary>Code gegen Zugangs-Token tauschen (ohne Anmeldung; geprüft werden Code, Ablauf, Client, Adresse und PKCE-Verifier).</summary>
    public async Task<(string Token, int Sekunden)> TokenAsync(string code, string verifier, string clientId, string adresse, CancellationToken abbruch = default)
    {
        var pw = Pruefwert(code);
        var c = await db.Q<Agentencode>().SingleOrDefaultAsync(x => x.CodePruefwert == pw, abbruch);
        var client = c is null ? null : await db.Q<Agentenclient>().SingleOrDefaultAsync(x => x.Id == c.AgentenclientId && x.GesperrtUm == null, abbruch);
        var challenge = Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier ?? ""))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        if (c is null || client is null || c.EingeloestUm is not null || c.Ablauf < ausfuehrung.Jetzt || client.ClientId != clientId || c.Adresse != adresse
            || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(challenge), Encoding.ASCII.GetBytes(c.Challenge)))
        {
            throw new FachlicherFehler("invalid_grant", "Code ungültig, abgelaufen oder schon benutzt.");
        }

        c.EingeloestUm = ausfuehrung.Jetzt;
        var token = Zufall(32);
        db.Add(new Agentensitzung
        {
            AgentenclientId = client.Id, KontoId = c.KontoId, SchuleId = c.SchuleId, TokenPruefwert = Pruefwert(token), Beginn = ausfuehrung.Jetzt,
            Ablauf = ausfuehrung.Jetzt + Sitzungsdauer,
        });
        await db.SaveChangesAsync(abbruch);
        return (token, (int)Sitzungsdauer.TotalSeconds);
    }

    /// <summary>Token prüfen (für jede MCP-Anfrage): gültig, nicht widerrufen, Client nicht gesperrt, Konto aktiv.</summary>
    public async Task<Agentenkontext?> SitzungAsync(string token, CancellationToken abbruch = default)
    {
        var pw = Pruefwert(token);
        var s = await db.Q<Agentensitzung>().SingleOrDefaultAsync(x => x.TokenPruefwert == pw, abbruch);
        if (s is null || s.WiderrufenUm is not null || s.Ablauf < ausfuehrung.Jetzt)
        {
            return null;
        }

        var client = await db.Q<Agentenclient>().SingleAsync(c => c.Id == s.AgentenclientId, abbruch);
        var konto = await db.Q<Konto>().SingleAsync(k => k.Id == s.KontoId, abbruch);
        if (client.GesperrtUm is not null)
        {
            return null;
        }

        s.LetzteNutzung = ausfuehrung.Jetzt;
        await db.SaveChangesAsync(abbruch);
        return new Agentenkontext(s.Id, konto.Id, konto.PersonId, s.SchuleId, client.Name);
    }

    // ---------- eigene Sitzungen ----------

    public async Task<IReadOnlyList<Sitzungszeile>> MeineSitzungenAsync(CancellationToken abbruch = default)
    {
        var konto = ausfuehrung.KontoId;
        var liste = await (from s in db.Q<Agentensitzung>().Where(s => s.KontoId == konto)
                           join c in db.Q<Agentenclient>() on s.AgentenclientId equals c.Id
                           orderby s.Beginn descending
                           select new { s, c.Name }).Take(50).ToListAsync(abbruch);
        return liste.Select(x => new Sitzungszeile(x.s.Id, x.Name, x.s.Beginn, x.s.Ablauf, x.s.LetzteNutzung, x.s.WiderrufenUm is null && x.s.Ablauf > ausfuehrung.Jetzt)).ToList();
    }

    public async Task WiderrufenAsync(Guid sitzung, CancellationToken abbruch = default)
    {
        var s = await db.Q<Agentensitzung>().SingleOrDefaultAsync(x => x.Id == sitzung && x.KontoId == ausfuehrung.KontoId, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Sitzung gibt es nicht.");
        s.WiderrufenUm ??= ausfuehrung.Jetzt;
        vorgaenge.Bezug(vorgaenge.Neu("KI-Agent getrennt", Umkehrbarkeit.NurKorrigierbar), nameof(Agentensitzung), s.Id);
        await db.SaveChangesAsync(abbruch);
    }
}
