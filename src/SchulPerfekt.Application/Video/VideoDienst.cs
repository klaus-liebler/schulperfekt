using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Video;

namespace SchulPerfekt.Application.Video;

/// <summary>
/// Anbindung eines Videodienstes (FA-1404). Jitsi Meet: Adresse des Servers, optional App-Kennung und Geheimnis für die Anmeldung per Token
/// (JWT, HS256) – dann kommt nur hinein, wer über SchulPerfekt kommt, und Moderationsrechte haben nur Lehrkräfte. Ohne Adresse ist Video aus.
/// </summary>
public sealed class Videooptionen
{
    public string? Adresse { get; set; }

    public string? AppId { get; set; }

    public string? Geheimnis { get; set; }

    public bool Angebunden => !string.IsNullOrWhiteSpace(Adresse);
}

public sealed record Videozugang(string Adresse, string Raum, bool Moderation, DateTimeOffset GueltigBis);

public sealed record Videoraumzeile(Guid LerngruppeId, string Lerngruppe, bool Moderation);

/// <summary>
/// Videokonferenz je Lerngruppe (UC-1404): Lehrkräfte der Gruppe eröffnen und moderieren, Mitglieder und ihre Eltern (z. B. digitaler
/// Elternabend) treten bei. Raumnamen sind zufällig und bleiben gleich; Zugänge mit Token gelten 4 Stunden. Keine Aufzeichnung durch SchulPerfekt.
/// </summary>
public sealed class VideoDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, StundenplanDienst plan, Personenverzeichnis verzeichnis,
    Videooptionen optionen, Familienmodell familie)
{
    public bool Angebunden => optionen.Angebunden;

    private async Task<HashSet<Guid>> ElternGruppenAsync(CancellationToken abbruch)
    {
        var heute = ausfuehrung.Heute;
        var gruppen = new HashSet<Guid>();
        foreach (var kind in await familie.KinderVonAsync(ausfuehrung.Person, Befugnis.Auskunft, heute, abbruch))
        {
            gruppen.UnionWith(await plan.LerngruppenVonAsync(kind, heute, abbruch));
        }

        return gruppen;
    }

    private async Task<(bool Betreten, bool Moderation)> RechtAsync(Guid lerngruppe, CancellationToken abbruch)
    {
        var rollen = await rechte.EigeneRollenAsync(abbruch);
        if (rollen.Any(r => r.Rolle == Rolle.Schulleitung || r.Rolle is Rolle.Klassenleitung or Rolle.Unterrichtend && r.Bereich.Contains(lerngruppe)))
        {
            return (true, true);
        }

        return ((await plan.LerngruppenVonAsync(ausfuehrung.Person, ausfuehrung.Heute, abbruch)).Contains(lerngruppe)
                || (await ElternGruppenAsync(abbruch)).Contains(lerngruppe), false);
    }

    /// <summary>Lerngruppen, deren Raum die angemeldete Person betreten darf.</summary>
    public async Task<IReadOnlyList<Videoraumzeile>> RaeumeAsync(CancellationToken abbruch = default)
    {
        var heute = ausfuehrung.Heute;
        var rollen = await rechte.EigeneRollenAsync(abbruch);
        var lehrend = rollen.Where(r => r.Rolle is Rolle.Klassenleitung or Rolle.Unterrichtend).SelectMany(r => r.Bereich).ToHashSet();
        var kandidaten = (await plan.LerngruppenVonAsync(ausfuehrung.Person, heute, abbruch)).Concat(lehrend).Concat(await ElternGruppenAsync(abbruch)).ToHashSet();
        var namen = await db.Gueltig<Domain.Stundenplan.Lerngruppenangaben>(heute).Where(a => kandidaten.Contains(a.LerngruppeId))
            .ToDictionaryAsync(a => a.LerngruppeId, a => a.Name, abbruch);
        var leitung = rollen.Any(r => r.Rolle == Rolle.Schulleitung);
        return namen.OrderBy(n => n.Value, StringComparer.CurrentCulture).Select(n => new Videoraumzeile(n.Key, n.Value, leitung || lehrend.Contains(n.Key))).ToList();
    }

    /// <summary>Zugang zum Raum der Lerngruppe: für Lehrkräfte mit Moderation (und Protokoll der Eröffnung), sonst als Teilnehmende.</summary>
    public async Task<Videozugang> BetretenAsync(Guid lerngruppe, CancellationToken abbruch = default)
    {
        if (!optionen.Angebunden)
        {
            throw new FachlicherFehler("NICHT_ANGEBUNDEN", "Es ist kein Videodienst angebunden (Betrieb: „Video:Adresse“, z. B. ein Jitsi-Server des Trägers).", "Systemverwaltung");
        }

        var (betreten, moderation) = await RechtAsync(lerngruppe, abbruch);
        if (!betreten)
        {
            throw new FachlicherFehler("KEIN_RECHT", "Den Videoraum betreten Mitglieder der Lerngruppe, ihre Eltern und die Lehrkräfte der Gruppe.");
        }

        var raum = await db.Q<Videoraum>().FirstOrDefaultAsync(r => r.SchuleId == ausfuehrung.Schule && r.LerngruppeId == lerngruppe, abbruch);
        if (raum is null)
        {
            raum = new Videoraum { SchuleId = ausfuehrung.Schule, LerngruppeId = lerngruppe, Raumname = "sc-" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(12)) };
            db.Add(raum);
        }

        if (moderation)
        {
            var v = vorgaenge.Neu("Videokonferenz eröffnet");
            vorgaenge.Bezug(v, "Lerngruppe", lerngruppe);
            db.Add(new Videokonferenz { VideoraumId = raum.Id, PersonId = ausfuehrung.Person, Beginn = v.Zeitpunkt, VorgangId = v.Id });
        }

        await db.SaveChangesAsync(abbruch);
        var bis = ausfuehrung.Jetzt.AddHours(4);
        var adresse = optionen.Adresse!.TrimEnd('/') + "/" + raum.Raumname;
        if (!string.IsNullOrWhiteSpace(optionen.AppId) && !string.IsNullOrWhiteSpace(optionen.Geheimnis))
        {
            var name = await verzeichnis.NameAsync(ausfuehrung.Person, ausfuehrung.Heute, abbruch);
            adresse += "?jwt=" + Token(raum.Raumname, name, moderation, Realzeit.Jetzt.AddHours(4)); // Jitsi prüft gegen die echte Uhr (FK-14 R6)
        }

        return new Videozugang(adresse, raum.Raumname, moderation, bis);
    }

    /// <summary>JWT für Jitsi (HS256): Raum, Anzeigename, Moderation; ohne E-Mail-Adresse oder Kennung der Person.</summary>
    public string Token(string raum, string anzeigename, bool moderation, DateTimeOffset bis)
    {
        static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var kopf = B64(JsonSerializer.SerializeToUtf8Bytes(new { alg = "HS256", typ = "JWT" }));
        var inhalt = B64(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["aud"] = "jitsi", ["iss"] = optionen.AppId!, ["sub"] = new Uri(optionen.Adresse!).Host, ["room"] = raum, ["exp"] = bis.ToUnixTimeSeconds(),
            ["moderator"] = moderation, ["context"] = new { user = new { name = anzeigename, moderator = moderation ? "true" : "false" } },
        }));
        var signatur = B64(HMACSHA256.HashData(Encoding.UTF8.GetBytes(optionen.Geheimnis!), Encoding.ASCII.GetBytes($"{kopf}.{inhalt}")));
        return $"{kopf}.{inhalt}.{signatur}";
    }
}
