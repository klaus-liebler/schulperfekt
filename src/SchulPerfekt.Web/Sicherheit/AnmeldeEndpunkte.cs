using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Identitaet;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Mandanten;
using SchulPerfekt.Domain.Personen;

namespace SchulPerfekt.Web.Sicherheit;

/// <summary>Anmeldung (lokal mit Passwort und TOTP, Testanmeldung in der Entwicklung), Abmelden, Schulwechsel, Übung betreten (FK-11 R13).</summary>
public static class AnmeldeEndpunkte
{
    public static void Abbilden(WebApplication app)
    {
        app.MapPost("/anmelden", async (HttpContext http, KontoDienst konten, Datenbank db, Ausfuehrung a) =>
        {
            var form = await http.Request.ReadFormAsync();
            var ziel = Sicher(form["ReturnUrl"]);
            var ergebnis = await konten.AnmeldenAsync(form["benutzername"].ToString(), form["passwort"].ToString());
            if (ergebnis is null)
            {
                return Results.Redirect($"/anmelden?fehler=1&ReturnUrl={Uri.EscapeDataString(ziel)}");
            }

            if (ergebnis.ZweiterFaktorNoetig)
            {
                var code = form["code"].ToString();
                if (string.IsNullOrWhiteSpace(code))
                {
                    return Results.Redirect($"/anmelden?zweiterfaktor=1&benutzer={Uri.EscapeDataString(ergebnis.Konto.Benutzername)}&ReturnUrl={Uri.EscapeDataString(ziel)}");
                }

                if (!await konten.ZweitenFaktorPruefenAsync(ergebnis.Konto.Id, code))
                {
                    return Results.Redirect($"/anmelden?fehler=2&ReturnUrl={Uri.EscapeDataString(ziel)}");
                }
            }

            await AnmeldenAsync(http, db, a, ergebnis.Konto, ergebnis.ZweiterFaktorNoetig, null);
            return Results.Redirect(ZielFuer(ergebnis.Konto, ziel));
        }).DisableAntiforgery();

        app.MapPost("/anmelden/test", async (HttpContext http, Datenbank db, Ausfuehrung a, IConfiguration konfiguration) =>
        {
            if (!konfiguration.GetValue("Anmeldung:Testanmeldung", false))
            {
                return Results.NotFound();
            }

            var form = await http.Request.ReadFormAsync();
            var konto = await db.Q<Konto>().SingleOrDefaultAsync(k => k.Benutzername == form["benutzername"].ToString());
            if (konto is null)
            {
                return Results.Redirect("/anmelden?fehler=1");
            }

            // Testanmeldung gilt in der Entwicklung als Anmeldung mit zweitem Faktor (Freigaben sind damit möglich).
            await AnmeldenAsync(http, db, a, konto, true, null);
            return Results.Redirect(ZielFuer(konto, Sicher(form["ReturnUrl"])));
        }).DisableAntiforgery();

        app.MapPost("/registrieren", async (HttpContext http, KontoDienst konten) =>
        {
            var form = await http.Request.ReadFormAsync();
            try
            {
                var konto = await konten.EinloesenAsync(form["code"].ToString(), form["passwort"].ToString());
                return Results.Redirect($"/registrieren?benutzer={Uri.EscapeDataString(konto.Benutzername)}");
            }
            catch (FachlicherFehler fehler)
            {
                return Results.Redirect($"/registrieren?fehler={Uri.EscapeDataString(fehler.Message)}");
            }
        }).DisableAntiforgery();

        app.MapPost("/abmelden", async (HttpContext http) =>
        {
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Redirect("/anmelden");
        }).DisableAntiforgery();

        // Übungsumgebung betreten und verlassen (FK-11 R13): Übungsidentität mit derselben Rolle, anderes Farbschema.
        app.MapPost("/uebung/betreten", async (HttpContext http, Datenbank db, Ausfuehrung a) =>
        {
            var echt = Anspruch.Wert(http.User, Anspruch.KontoId);
            var konto = await db.Q<Konto>().SingleOrDefaultAsync(k => k.Id == echt);
            if (konto is null)
            {
                return Results.Redirect("/anmelden");
            }

            var uebungsKonto = await Uebung.IdentitaetAsync(db, konto, a.Heute);
            if (uebungsKonto is null)
            {
                return Results.Redirect("/?uebung=nicht-moeglich");
            }

            await AnmeldenAsync(http, db, a, uebungsKonto, true, konto.Id);
            return Results.Redirect("/");
        }).DisableAntiforgery();

        app.MapPost("/uebung/verlassen", async (HttpContext http, Datenbank db, Ausfuehrung a) =>
        {
            var echt = Anspruch.Wert(http.User, Anspruch.EchteKontoId);
            var konto = await db.Q<Konto>().SingleOrDefaultAsync(k => k.Id == echt);
            if (konto is null)
            {
                return Results.Redirect("/");
            }

            await AnmeldenAsync(http, db, a, konto, true, null);
            return Results.Redirect("/");
        }).DisableAntiforgery();
    }

    private static string Sicher(string? ziel) => string.IsNullOrWhiteSpace(ziel) || !ziel.StartsWith('/') || ziel.StartsWith("//", StringComparison.Ordinal) ? "/" : ziel;

    private static string ZielFuer(Konto k, string ziel) => ziel != "/" ? ziel : k.Art is Kontoart.Eltern or Kontoart.Schueler ? "/app/" : "/";

    /// <summary>Schule der Anmeldung: Zugehörigkeit der Person, sonst Schule eines Kindes (Elternkonto für mehrere Schulen, FA-216).</summary>
    public static async Task<(Guid? SchuleId, Ausfuehrungskontext Kontext)> SchuleAsync(Datenbank db, Guid personId, DateOnly tag)
    {
        var eigene = await db.Gueltig<Zugehoerigkeit>(tag).Where(z => z.PersonId == personId).Select(z => (Guid?)z.SchuleId).FirstOrDefaultAsync();
        var kinder = db.Q<Sorgebeziehung>().Where(s => s.PersonId == personId).Select(s => s.KindId);
        var schule = eigene ?? await db.Gueltig<Zugehoerigkeit>(tag).Where(z => kinder.Contains(z.PersonId)).Select(z => (Guid?)z.SchuleId).FirstOrDefaultAsync();
        var kontext = schule is null ? Ausfuehrungskontext.Echtbetrieb : await db.Q<Schule>().Where(s => s.Id == schule).Select(s => s.Kontext).SingleAsync();
        return (schule, kontext);
    }

    private static async Task AnmeldenAsync(HttpContext http, Datenbank db, Ausfuehrung a, Konto konto, bool zweiterFaktor, Guid? echtesKonto)
    {
        // eine noch vorhandene ältere Anmeldung (etwa aus einer inzwischen neu angelegten Datenbank) darf die neue nicht beeinflussen
        (a.KontoId, a.PersonId, a.SchuleId) = (null, null, null);
        var (schule, kontext) = await SchuleAsync(db, konto.PersonId, a.Heute);
        var name = await db.Gueltig<Personenname>(a.Heute).Where(n => n.PersonId == konto.PersonId).Select(n => (n.Rufname ?? n.Vorname) + " " + n.Nachname).FirstOrDefaultAsync() ?? konto.Benutzername;
        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, name),
            new(ClaimTypes.NameIdentifier, konto.Id.ToString()),
            new(Anspruch.KontoId, konto.Id.ToString()),
            new(Anspruch.PersonId, konto.PersonId.ToString()),
            new(Anspruch.Kontext, kontext.ToString()),
            new(Anspruch.ZweiterFaktor, zweiterFaktor ? "ja" : "nein"),
            new(ClaimTypes.Role, konto.Art.ToString()),
        };
        if (schule is { } s)
        {
            claims.Add(new(Anspruch.SchuleId, s.ToString()));
        }

        if (echtesKonto is { } e)
        {
            claims.Add(new(Anspruch.EchteKontoId, e.ToString()));
        }

        await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(new ClaimsIdentity(claims, "SchulPerfekt")));
    }
}

/// <summary>Übungsidentität (FK-11 R13): Person der Übungsschule mit derselben Rolle wie im Echtbetrieb.</summary>
public static class Uebung
{
    public static async Task<Konto?> IdentitaetAsync(Datenbank db, Konto echt, DateOnly tag)
    {
        var verknuepft = await db.Q<Domain.Querschnitt.Uebungsidentitaet>().Where(u => u.KontoId == echt.Id).Select(u => (Guid?)u.UebungsPersonId).FirstOrDefaultAsync();
        var uebungsschule = await db.Q<Schule>().Where(s => s.Kontext == Ausfuehrungskontext.Uebung).Select(s => s.Id).FirstOrDefaultAsync();
        if (verknuepft is null)
        {
            // gleiche Rolle: Beschäftigte → Lehrkraft mit Klassenleitung bzw. gleiche vergebene Rolle; Eltern → Elternteil
            var rollen = await db.Gueltig<Rollenvergabe>(tag).Where(r => r.PersonId == echt.PersonId).Select(r => r.Rolle).ToListAsync();
            var kandidat = echt.Art switch
            {
                Kontoart.Eltern => await db.Q<Konto>().Where(k => k.Art == Kontoart.Eltern && db.Gueltig<Zugehoerigkeit>(tag).Any(z => z.SchuleId == uebungsschule
                    && db.Q<Sorgebeziehung>().Any(s => s.PersonId == k.PersonId && s.KindId == z.PersonId))).Select(k => (Guid?)k.PersonId).FirstOrDefaultAsync(),
                _ when rollen.Count > 0 => await db.Gueltig<Rollenvergabe>(tag).Where(r => r.SchuleId == uebungsschule && r.Rolle == rollen[0]).Select(r => (Guid?)r.PersonId).FirstOrDefaultAsync(),
                _ => await db.Gueltig<Domain.Stundenplan.Klassenleitung>(tag).Join(db.Q<Domain.Stundenplan.Lerngruppe>().Where(g => g.SchuleId == uebungsschule),
                    k => k.KlasseId, g => g.Id, (k, g) => (Guid?)k.PersonId).FirstOrDefaultAsync(),
            };
            if (kandidat is null)
            {
                return null;
            }

            db.Add(new Domain.Querschnitt.Uebungsidentitaet { KontoId = echt.Id, UebungsPersonId = kandidat.Value });
            await db.SaveChangesAsync();
            verknuepft = kandidat;
        }

        return await db.Q<Konto>().SingleOrDefaultAsync(k => k.PersonId == verknuepft);
    }
}
