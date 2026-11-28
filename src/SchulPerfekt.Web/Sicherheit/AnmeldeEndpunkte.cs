using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Identitaet;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Mandanten;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Application.Zugang;
using SchulPerfekt.Web.Zugang;

namespace SchulPerfekt.Web.Sicherheit;

/// <summary>SchulPerfekt-eigene Wege rund um die Anmeldung: Klick-Anmeldung für Werkzeuge, Zugangscode einlösen, Übung betreten und verlassen (FK-11 R13).</summary>
public static class AnmeldeEndpunkte
{
    public static void Abbilden(WebApplication app)
    {
        // Anmelden mit Passwort, zweitem Faktor, Passkey, SAML/OIDC und Abmelden: Baustein Zugang (ASP.NET Core Identity, MapAnmeldung).

        // Klick-Anmeldung für Werkzeuge und Touren (wie der Übungszugang der Anmeldeseite; nur Testsystem, Schulungsbetrieb, Lerninstanz)
        app.MapPost("/anmelden/test", async (HttpContext http, Datenbank db, IAnmeldeBruecke bruecke, Zugaenge zugaenge, Anmeldeabschluss abschluss) =>
        {
            if (!bruecke.TestanmeldungErlaubt)
            {
                return Results.NotFound();
            }

            var form = await http.Request.ReadFormAsync();
            if (await bruecke.KontoNachKennungAsync(form["benutzername"].ToString()) is not { Aktiv: true } fach)
            {
                return Results.LocalRedirect("~/anmelden?fehler=gesperrt");
            }

            var konto = await db.Q<Konto>().SingleAsync(k => k.Id == fach.Id);
            await abschluss.AnmeldenAsync(await zugaenge.SicherstellenAsync(fach), Zugang.Anmeldeart.Test, mfa: false);
            return Results.LocalRedirect("~" + ZielFuer(konto, Sicher(form["ReturnUrl"])));
        }).DisableAntiforgery();

        // Code aus dem Zugangsbrief einlösen und Passwort setzen (UC-102): Passwortregeln von Identity, dann Einlösen, dann Passwort
        app.MapPost("/registrieren", async (HttpContext http, KontoDienst konten, IAnmeldeBruecke bruecke, Zugaenge zugaenge,
            UserManager<Anmeldekonto> anmeldekonten) =>
        {
            var form = await http.Request.ReadFormAsync();
            var passwort = form["passwort"].ToString();
            foreach (var pruefer in anmeldekonten.PasswordValidators)
            {
                if (await pruefer.ValidateAsync(anmeldekonten, new Anmeldekonto(), passwort) is { Succeeded: false } e)
                {
                    return Results.LocalRedirect($"~/registrieren?fehler={Uri.EscapeDataString(string.Join(" ", e.Errors.Select(x => x.Description)))}");
                }
            }

            try
            {
                var konto = await konten.EinloesenAsync(form["code"].ToString());
                var fach = await bruecke.KontoAsync(konto.Id) ?? throw new FachlicherFehler("CODE_UNGUELTIG", "Bitte wenden Sie sich an das Sekretariat.");
                var anmeldekonto = await zugaenge.SicherstellenAsync(fach);
                if (await anmeldekonten.HasPasswordAsync(anmeldekonto))
                {
                    await anmeldekonten.RemovePasswordAsync(anmeldekonto);
                }

                var ergebnis = await anmeldekonten.AddPasswordAsync(anmeldekonto, passwort);
                return ergebnis.Succeeded
                    ? Results.LocalRedirect($"~/registrieren?benutzer={Uri.EscapeDataString(konto.Benutzername)}")
                    : Results.LocalRedirect($"~/registrieren?fehler={Uri.EscapeDataString(string.Join(" ", ergebnis.Errors.Select(x => x.Description)))}");
            }
            catch (FachlicherFehler fehler)
            {
                return Results.LocalRedirect($"~/registrieren?fehler={Uri.EscapeDataString(fehler.Message)}");
            }
        }).DisableAntiforgery();

        // Übungsumgebung betreten und verlassen (FK-11 R13): Übungsidentität mit derselben Rolle, anderes Farbschema; die Sitzung merkt sich
        // das echte Konto und ob mit zweitem Faktor angemeldet wurde.
        app.MapPost("/uebung/betreten", async (HttpContext http, Datenbank db, Ausfuehrung a, IAnmeldeBruecke bruecke, Zugaenge zugaenge,
            Anmeldeabschluss abschluss) =>
        {
            var echt = Anspruch.Wert(http.User, Anspruch.KontoId);
            var konto = await db.Q<Konto>().SingleOrDefaultAsync(k => k.Id == echt);
            if (konto is null)
            {
                return Results.LocalRedirect("~/anmelden");
            }

            // Die Übungsschule ist ein anderer Mandant: ohne Schulbindung suchen (Row-Level Security der eigenen Schule sähe sie nicht)
            (a.KontoId, a.PersonId, a.SchuleId) = (null, null, null);
            var uebungsKonto = await Uebung.IdentitaetAsync(db, konto, a.Heute);
            if (uebungsKonto is null || await bruecke.KontoAsync(uebungsKonto.Id) is not { } fach)
            {
                return Results.LocalRedirect("~/?uebung=nicht-moeglich");
            }

            await abschluss.AnmeldenAsync(await zugaenge.SicherstellenAsync(fach), ArtDerSitzung(http.User), Anspruch.MitZweitemFaktor(http.User),
                id => id.AddClaim(new Claim(Anspruch.EchteKontoId, konto.Id.ToString())));
            return Results.LocalRedirect("~/");
        }).DisableAntiforgery();

        app.MapPost("/uebung/verlassen", async (HttpContext http, Ausfuehrung a, IAnmeldeBruecke bruecke, Zugaenge zugaenge, Anmeldeabschluss abschluss) =>
        {
            // zurück zum echten Konto: ohne Bindung an die Übungsschule suchen (sonst fände die Row-Level Security die eigene Schule nicht)
            (a.KontoId, a.PersonId, a.SchuleId) = (null, null, null);
            if (Anspruch.Wert(http.User, Anspruch.EchteKontoId) is not { } echt || await bruecke.KontoAsync(echt) is not { Aktiv: true } fach)
            {
                return Results.LocalRedirect("~/");
            }

            await abschluss.AnmeldenAsync(await zugaenge.SicherstellenAsync(fach), ArtDerSitzung(http.User), Anspruch.MitZweitemFaktor(http.User));
            return Results.LocalRedirect("~/");
        }).DisableAntiforgery();
    }

    private static Zugang.Anmeldeart ArtDerSitzung(ClaimsPrincipal p)
        => Enum.TryParse<Zugang.Anmeldeart>(p.FindFirstValue(ClaimTypes.AuthenticationMethod), out var art) ? art : Zugang.Anmeldeart.Passwort;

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
