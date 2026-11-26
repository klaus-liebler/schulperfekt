using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Klassenbuch;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Application.Vertretung;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Klassenbuch;
using SchulPerfekt.Domain.Vertretung;
using SchulPerfekt.Fachregeln.Portal;

namespace SchulPerfekt.Web.Api;

/// <summary>REST-API der PWA (Eltern, Lehrkräfte, Schüler/innen). Rechte prüfen die Dienste (FK-01 R1); fachliche Ablehnungen kommen als 422 mit Grund.</summary>
public static partial class Endpunkte
{
    private static async Task<IResult> Fachlich(Func<Task<IResult>> aktion)
    {
        try
        {
            return await aktion();
        }
        catch (FachlicherFehler f)
        {
            return Results.Json(new Fehler(f.Grundcode, f.Message, f.WerDarf, f.Abhilfe?.Text), statusCode: 422);
        }
    }

    private static Folge Folge(NaechsteSchritte s) => new(s.Meldung, s.Hauptschritt?.Text, s.Hauptschritt?.Adresse);

    private static Stunde Abbilden(Planstunde s, bool mitGruenden = false) => new(s.StundeninstanzId, s.Datum, s.Stunde, s.Beginn.ToString("HH:mm"), s.Ende.ToString("HH:mm"), s.Fach,
        s.Lerngruppentext, s.VertretungKuerzel ?? s.LehrkraftKuerzel, s.Raum, s.Hinweis, s.Entfaellt, s.VertretungPersonId is not null, s.MassnahmeId);

    static partial void PortalAbbilden(RouteGroupBuilder api)
    {
        var p = api.MapGroup("/portal");

        p.MapGet("/ich", async (Ausfuehrung a, Rechtepruefer rechte, Datenbank db, HttpContext http) =>
        {
            var rollen = await rechte.EigeneRollenAsync();
            var schule = a.SchuleId is { } s ? await db.Gueltig<Domain.Mandanten.Schulangaben>(a.Heute).Where(x => x.SchuleId == s).Select(x => x.Name).FirstOrDefaultAsync() : null;
            return new Ich(http.User.Identity?.Name ?? "", http.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "",
                rollen.Any(r => r.Rolle is Rolle.Lehrkraft or Rolle.Paedagogik), rollen.Any(r => r.Rolle == Rolle.Sorgeberechtigt), rollen.Any(r => r.Rolle == Rolle.Schueler),
                schule ?? "", a.Kontext.ToString());
        });

        p.MapGet("/kinder", async (KommunikationDienst k) =>
            (await k.MeineKinderAsync()).Select(x => new Kind(x.KindId, x.Name, x.Klasse, x.Schule)).ToList());

        p.MapPost("/krankmeldung", (Krankmeldungsanfrage r, KommunikationDienst k) => Fachlich(async () =>
            Results.Ok(Folge(await k.KrankmeldenAsync(r.Kinder, r.Von, r.Bis, r.AbStunde, r.Bemerkung)))));

        p.MapGet("/meldungen", async (KommunikationDienst k, Ausfuehrung a) =>
            (await k.MeldungenAsync(a.Heute, true)).Select(m => new Meldung(m.Id, m.KindId, m.Kind, m.Zeitraum, m.Art, m.GemeldetUm, m.Kenntnis, m.Zurueckziehbar)).ToList());

        p.MapPost("/meldungen/{id:guid}/zurueckziehen", (Guid id, KommunikationDienst k) => Fachlich(async () => Results.Ok(Folge(await k.MeldungAendernAsync(id, null, true)))));

        // Brief je Kind persönlich dargestellt (Anrede, Name des Kindes, Gestaltung); HTML ist serverseitig bereinigt
        p.MapGet("/nachrichten", async (KommunikationDienst k, Application.Kommunikation.Briefdarstellung brief, Ausfuehrung a) =>
        {
            var liste = new List<Posteingang>();
            foreach (var e in await k.PosteingangAsync())
            {
                liste.Add(new Posteingang(e.Nachricht.Id, e.KindId, e.Kind, e.Nachricht.Titel, await brief.HtmlAsync(e.Nachricht, a.PersonId, [e.KindId]), e.Nachricht.Wichtigkeit.ToString(),
                    e.Nachricht.Bestaetigungsart.ToString(), e.Nachricht.Frist, e.Pflichtig, e.MeineAntwort, e.Optionen.Select(o => new Antwortmoeglichkeit(o.Nummer, o.Text)).ToList(),
                    e.AndereAntworten, e.Nachricht.IstNachfrage, e.Nachricht.Versandzeitpunkt));
            }

            return liste;
        });

        p.MapPost("/bestaetigung", (Bestaetigungsanfrage r, KommunikationDienst k) => Fachlich(async () =>
            Results.Ok(Folge(await k.BestaetigenAsync(r.NachrichtId, r.KindId, r.Antwort)))));

        p.MapPost("/entschuldigung", (Entschuldigungsanfrage r, KlassenbuchDienst kb) => Fachlich(async () =>
            Results.Ok(Folge(await kb.EntschuldigungEinreichenAsync(r.KindId, r.Von, r.Bis, r.Attest, r.Bemerkung)))));

        p.MapPost("/beurlaubung", (Beurlaubungsanfrage r, KommunikationDienst k) => Fachlich(async () =>
            Results.Ok(Folge((await k.BeurlaubungBeantragenAsync(r.KindId, r.Von, r.Bis, r.Anlass, r.Text)).Folgeschritte))));

        // Plan je Kind (Eltern) bzw. eigener Plan (Schüler/in): nur Änderungen, nie Gründe (FK-06 R8)
        p.MapGet("/plan/{kind:guid}", (Guid kind, string? tag, KommunikationDienst k, StundenplanDienst plan, Ausfuehrung a) => Fachlich(async () =>
        {
            var kinder = await k.MeineKinderAsync();
            var eintrag = kinder.FirstOrDefault(x => x.KindId == kind);
            if (eintrag is null && kind != a.PersonId)
            {
                return Results.NotFound();
            }

            var t = DateOnly.TryParse(tag, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : a.Heute;
            a.SchuleId = eintrag?.SchuleId ?? a.SchuleId;
            var gruppen = await plan.LerngruppenVonAsync(kind, t);
            var stunden = (await plan.TagesplanAsync(a.Schule, t)).Where(s => s.Lerngruppen.Any(gruppen.Contains)).Select(s => Abbilden(s)).ToList();
            return Results.Ok(stunden);
        }));

        p.MapGet("/einwilligungen", async (KommunikationDienst k) =>
            (await k.EinwilligungenAsync()).Select(e => new Einwilligungszeile(e.KindId, e.Kind, e.Text.Id, e.Zweck.Name, e.Text.Text, e.MeineAntwort, e.Stand)).ToList());

        p.MapPost("/einwilligung", (Einwilligungsanfrage r, KommunikationDienst k) => Fachlich(async () => Results.Ok(Folge(await k.EinwilligenAsync(r.KindId, r.TextId, r.Erteilt)))));

        // ---------- Lehrkräfte ----------

        p.MapGet("/lehrkraft/tag", (string? tag, StundenplanDienst plan, KlassenbuchDienst kb, Ausfuehrung a, Datenbank db) => Fachlich(async () =>
        {
            var t = DateOnly.TryParse(tag, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : a.Heute;
            var stunden = (await plan.PersoenlichAsync(a.Person, t)).Where(s => s.HaltendePersonen.Contains(a.Person)).ToList();
            var listen = new Dictionary<Guid, IReadOnlyList<Schuelerzeile>>();
            var auftraege = new Dictionary<Guid, string>();
            foreach (var s in stunden)
            {
                var l = await kb.ListeAsync(s.StundeninstanzId, t);
                listen[s.StundeninstanzId] = l.Zeilen.Select(z => new Schuelerzeile(z.PersonId, z.Name, z.Vorbelegung, z.Besonderheit, z.Beobachtung?.ToString())).ToList();
                if (l.Arbeitsauftrag is { } x)
                {
                    auftraege[s.StundeninstanzId] = x;
                }
            }

            return Results.Ok(new Lehrkrafttag(t, stunden.Select(s => Abbilden(s)).ToList(), listen, auftraege, a.Jetzt));
        }));

        // Abgleich der offline gespeicherten Erfassungen (R4): jede Erfassung ein Ereignis mit Gerätezeit; Idempotenz über die Id der Erfassung
        p.MapPost("/lehrkraft/erfassungen", async (IReadOnlyList<Erfassungsanfrage> liste, IServiceScopeFactory bereiche, HttpContext http) =>
        {
            var ergebnisse = new List<Erfassungsergebnis>();
            foreach (var e in liste)
            {
                await using var scope = bereiche.CreateAsyncScope();
                Sicherheit.Anspruch.Uebertragen(http.User, scope.ServiceProvider.GetRequiredService<Ausfuehrung>(), Kanal.LehrkraefteApp);
                var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
                var geraet = $"{e.Geraet}#{e.Id:N}";
                if (await db.Q<Anwesenheitserfassung>().AnyAsync(x => x.Geraet == geraet))
                {
                    ergebnisse.Add(new(e.Id, true, "bereits übertragen"));
                    continue;
                }

                try
                {
                    await scope.ServiceProvider.GetRequiredService<KlassenbuchDienst>().ErfassenAsync(e.StundeninstanzId, e.Tag,
                        e.Abweichungen.Select(a => new Abweichung(a.PersonId, Enum.Parse<Beobachtungsart>(a.Art), a.Minuten)).ToList(), e.Geraetezeit, geraet);
                    ergebnisse.Add(new(e.Id, true, null));
                }
                catch (FachlicherFehler f)
                {
                    ergebnisse.Add(new(e.Id, false, f.Message));
                }
            }

            return ergebnisse;
        });

        p.MapPost("/lehrkraft/abwesenheit", (Abwesenheitsanfrage r, VertretungDienst v, Ausfuehrung a) => Fachlich(async () =>
            Results.Ok(Folge((await v.MeldenAsync(a.Person, Abwesenheitsart.Krank, r.Von, r.Bis, r.AbStunde, null)).Folgeschritte))));

        p.MapGet("/lehrkraft/vertretungen", async (StundenplanDienst plan, Ausfuehrung a, Datenbank db) =>
        {
            var liste = new List<Vertretungszeile>();
            for (var i = 0; i < 3; i++)
            {
                var t = a.Heute.AddDays(i);
                foreach (var s in (await plan.TagesplanAsync(a.Schule, t)).Where(s => s.VertretungPersonId == a.PersonId && s.MassnahmeId is not null))
                {
                    var bestaetigt = await db.Q<Vertretungskenntnisnahme>().AnyAsync(k => k.MassnahmeId == s.MassnahmeId && k.PersonId == a.PersonId);
                    var auftrag = await db.Q<Arbeitsauftrag>().Where(x => x.StundeninstanzId == s.StundeninstanzId).Select(x => x.Text).FirstOrDefaultAsync();
                    liste.Add(new(s.MassnahmeId!.Value, t, s.Stunde, s.Lerngruppentext, s.Fach, s.Raum, bestaetigt, auftrag));
                }
            }

            return liste;
        });

        p.MapPost("/lehrkraft/vertretungen/{id:guid}/kenntnis", (Guid id, VertretungDienst v) => Fachlich(async () =>
        {
            await v.KenntnisnehmenAsync(id);
            return Results.NoContent();
        }));

        // Notfall (Modul 12): laufende Lage für Beschäftigte; Ganztag (FA-510): Heimweg heute und Ausnahmen der Eltern
        p.MapGet("/notfall", async (Application.Notfall.NotfallDienst d, Rechtepruefer rechte, Ausfuehrung a) =>
        {
            if (a.SchuleId is null || !(await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Notfall, Gegenstandsbereich.Schule(a.Schule))).Erlaubt)
            {
                return Results.NoContent();
            }

            return await d.AktiveAsync() is { } l
                ? Results.Ok(new Lagehinweis(l.Art.Anzeigetext(), l.Uebung, l.Beginn, Application.Notfall.NotfallDienst.Anweisung(l.Art)))
                : Results.NoContent();
        });
        p.MapGet("/ganztag", (KommunikationDienst k, Application.Ganztag.GanztagDienst g, Ausfuehrung a) => Fachlich(async () =>
        {
            var liste = new List<Ganztagheute>();
            foreach (var kind in await k.MeineKinderAsync())
            {
                if (await g.KindAsync(kind.KindId, a.Heute) is { } x)
                {
                    var z = new Application.Ganztag.Ganztagszeile(kind.KindId, kind.Name, null, x.Buchung.Ende, x.Buchung.Heimweg, x.Ausnahme,
                        Application.Ganztag.Ganztagsstatus.Erwartet, null, null, null, [], null);
                    liste.Add(new Ganztagheute(kind.KindId, kind.Name, z.Heimwegtext, x.Ausnahme?.Art.Anzeigetext()));
                }
            }

            return Results.Ok(liste);
        }));
        p.MapPost("/ganztag/ausnahme", (Ganztagsausnahmeanfrage r, Application.Ganztag.GanztagDienst g) => Fachlich(async () =>
            Results.Ok(Folge(await g.AusnahmeAsync(r.KindId, r.Tag, Enum.Parse<Domain.Ganztag.Ganztagsausnahmeart>(r.Art), r.Uhrzeit, r.Abholer)))));

        // Elternsprechtag (FA-807): Lehrkräfte je Kind wünschen, nach der Veröffentlichung Uhrzeit und Raum
        p.MapGet("/sprechtag", (KommunikationDienst k, Application.Termine.SprechtagDienst d) => Fachlich(async () =>
        {
            if (await d.NaechsterAsync() is not { } s)
            {
                return Results.NoContent();
            }

            var kinder = await k.MeineKinderAsync();
            var termine = await d.MeineTermineAsync(s.Id, kinder.Select(x => x.KindId).ToList());
            var liste = new List<Sprechkind>();
            foreach (var kind in kinder)
            {
                var gewuenscht = await d.GewuenschtAsync(s.Id, kind.KindId);
                var vorname = kind.Name.Split(' ')[0];
                liste.Add(new Sprechkind(kind.KindId, kind.Name, (await d.LehrkraefteFuerKindAsync(s.Id, kind.KindId)).Select(l => new Sprechwahl(l.PersonId, l.Name, l.Raum,
                    gewuenscht.Contains(l.PersonId), termine.FirstOrDefault(t => t.Lehrkraft == l.Name && t.Kind.StartsWith(vorname, StringComparison.Ordinal)) is { } t
                        ? t.Beginn?.ToString("HH:mm") ?? t.Grund : null)).ToList()));
            }

            return Results.Ok(new Sprechtagansicht(s.Id, s.Datum, $"{s.Beginn:HH':'mm}–{s.Ende:HH':'mm}", s.Wunschfrist, s.VeroeffentlichtePlanungId is not null, liste));
        }));
        p.MapPost("/sprechtag/wunsch", (Sprechwunschanfrage r, Application.Termine.SprechtagDienst d) => Fachlich(async () =>
        {
            await d.WuenschenAsync(r.SprechtagId, r.KindId, r.LehrkraftId, r.Dringend);
            return Results.Ok();
        }));

        // Zeugnisse und Förderpläne der eigenen Kinder (Modul 6/7)
        p.MapGet("/lernen", (KommunikationDienst k, Application.Leistung.ZeugnisDienst z, Application.Foerderung.FoerderDienst f, Ausfuehrung a) => Fachlich(async () =>
        {
            var zeugnisse = new List<Zeugniszeile>();
            var plaene = new List<Foerderplanzeile>();
            foreach (var kind in await k.MeineKinderAsync())
            {
                zeugnisse.AddRange((await z.FuerKindAsync(kind.KindId)).Select(x => new Zeugniszeile(kind.KindId, kind.Name, x.Titel, x.Pruefcode)));
                plaene.AddRange((await f.FuerKindAsync(kind.KindId)).Select(x => new Foerderplanzeile(x.Id, kind.Name, x.Anlass,
                    x.Ziele.Select(g => $"{g.Bereich}: {g.Ziel} ({g.Status.Anzeigetext()})").ToList(), x.Evaluation,
                    x.Beteiligung.Any(b => b.Art == Domain.Foerderung.Beteiligungsart.Kenntnisnahme && b.Zeitpunkt >= a.Jetzt.AddMonths(-6)))));
            }

            return Results.Ok(new Lernuebersicht(zeugnisse, plaene));
        }));
        // Zahlungen der eigenen Kinder in laufenden Einsammlungen (Modul 16)
        p.MapGet("/zahlungen", (Application.Finanzen.FinanzDienst f) => Fachlich(async () =>
            Results.Ok((await f.EigeneAsync()).Select(x => new Zahlungsposten(x.Zweck, x.Frist, x.Posten.Kind, x.Posten.Soll, x.Posten.Bezahlt, x.Posten.Status,
                x.Posten.Begruendung)).ToList())));
        p.MapPost("/foerderplan/{id:guid}/kenntnis", (Guid id, Application.Foerderung.FoerderDienst f) => Fachlich(async () =>
        {
            await f.BeteiligenAsync(id, Domain.Foerderung.Beteiligungsart.Kenntnisnahme, null);
            return Results.Ok();
        }));

        // Benachrichtigungen auf dem Gerät (Web-Push, Fahrplan I6); ohne Konfiguration gibt es keinen Schlüssel und die App bietet nichts an
        p.MapGet("/push", async (Infrastructure.Zustellung.Pushoptionen o, Infrastructure.Zustellung.VapidSchluessel v, Application.Identitaet.PushDienst d) =>
            new Pushstand(o.Aktiv, o.Aktiv ? v.OeffentlichBase64Url : null, await d.AnzahlAsync()));
        p.MapPost("/push", (Pushanfrage r, Application.Identitaet.PushDienst d) => Fachlich(async () =>
        {
            await d.AbonnierenAsync(r.Endpunkt, r.P256dh, r.Auth);
            return Results.Ok();
        }));
        p.MapPost("/push/abmelden", (Pushanfrage r, Application.Identitaet.PushDienst d) => Fachlich(async () =>
        {
            await d.AbmeldenAsync(r.Endpunkt);
            return Results.Ok();
        }));
    }
}
