using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Bedienhilfen;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Notfall;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Notfall;
using SchulPerfekt.Domain.Vertretung;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Schnellauswahl (FK-16): eine Krankmeldung für alle Personen, Hilferufe an die Richtigen.</summary>
[Collection("Organisation")]
public sealed class SchnellauswahlTests(OrganisationUmgebung umgebung)
{
    private static T Dienst<T>(AsyncServiceScope s) where T : notnull => ActivatorUtilities.CreateInstance<T>(s.ServiceProvider);

    [Fact]
    public async Task Krankmeldung_erkennt_Kind_und_Lehrkraft_und_ruft_den_passenden_Dienst()
    {
        await using var s = umgebung.Als("sekretariat");
        var m = Dienst<Schnellmeldung>(s);
        var db = s.ServiceProvider.GetRequiredService<Datenbank>();

        var lehrkraft = (await m.SuchenAsync("katrin lornz")).Single(p => p.Nachname == "Lorenz");
        (await m.ArtAsync(lehrkraft.Id)).ShouldBe(Meldeperson.Beschaeftigt);
        await m.KrankAsync(lehrkraft.Id, s.ServiceProvider.GetRequiredService<Ausfuehrung>().Heute, null, "rief um 7:10 an");
        (await db.Q<Abwesenheit>().AnyAsync(a => a.PersonId == lehrkraft.Id)).ShouldBeTrue("Abwesenheit mit Vertretungsvorschlag");

        var akte = s.ServiceProvider.GetRequiredService<Personen.Personenakte>();
        var kind = (await akte.MitgliederAsync((await akte.KlassenAsync()).Single(k => k.Name == "3b").Id)).First();
        (await m.SuchenAsync(kind.Nachname)).ShouldContain(p => p.Id == kind.Id);
        (await m.ArtAsync(kind.Id)).ShouldBe(Meldeperson.Kind);
        await m.KrankAsync(kind.Id, s.ServiceProvider.GetRequiredService<Ausfuehrung>().Heute.AddDays(1), 3, null);
        (await db.Q<Schuelerabwesenheit>().AnyAsync(a => a.KindId == kind.Id)).ShouldBeTrue("Krankmeldung des Kindes");
    }

    [Fact]
    public async Task Medizinischer_Hilferuf_erreicht_Ersthelfer_und_Schulleitung_nicht_andere()
    {
        Guid brandt;
        await using (var s = umgebung.Als("sekretariat"))
        {
            // Herr Brandt wird Ersthelfer
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            brandt = await db.Q<Konto>().Where(k => k.Id == umgebung.Demo.Konten["lehrkraft-bra"]).Select(k => k.PersonId).SingleAsync();
            var v = s.ServiceProvider.GetRequiredService<Vorgaenge>().Neu("Ersthelfer benannt (Test)");
            db.Add(Zeitachse.Erfassen(new Rollenvergabe
            {
                PersonId = brandt, SchuleId = umgebung.Demo.SchuleId, Rolle = Rolle.Ersthelfer, Bereichsart = Bereichsart.Schule, BereichId = umgebung.Demo.SchuleId,
            }, s.ServiceProvider.GetRequiredService<Ausfuehrung>().Heute.AddDays(-1), null, v));
            await db.SaveChangesAsync();
        }

        Guid id;
        await using (var s = umgebung.Als("sekretariat"))
        {
            var h = Dienst<HilferufDienst>(s);
            (await Should.ThrowAsync<FachlicherFehler>(() => h.AusloesenAsync(Hilferufart.MedizinischerNotfall, " ", null))).Grundcode.ShouldBe("ORT_FEHLT");
            id = await h.AusloesenAsync(Hilferufart.MedizinischerNotfall, "Klasse 2b", "Kind gestürzt");
            (await h.OffeneAsync()).ShouldContain(r => r.Id == id && r.VonMir && !r.IchBinEmpfaenger);
            var push = await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Postausgangseintrag>()
                .Where(p => p.Kanal == Ausgangskanal.Push && p.Betreff.StartsWith("NOTFALL")).Select(p => p.EmpfaengerPersonId).ToListAsync();
            push.ShouldContain(brandt);
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var h = Dienst<HilferufDienst>(s);
            (await h.OffeneAsync()).ShouldNotContain(r => r.Id == id, "nicht gerufen, keine Leiste");
            (await Should.ThrowAsync<FachlicherFehler>(() => h.UebernehmenAsync(id))).Grundcode.ShouldBe("KEIN_EMPFAENGER");
        }

        await using (var s = umgebung.Als("lehrkraft-bra"))
        {
            var h = Dienst<HilferufDienst>(s);
            (await h.OffeneAsync()).ShouldContain(r => r.Id == id && r.IchBinEmpfaenger);
            await h.UebernehmenAsync(id);
            await h.ErledigtAsync(id);
            (await h.OffeneAsync()).ShouldNotContain(r => r.Id == id);
        }

        // Unterstützung im Raum geht nicht an Ersthelfer
        await using (var s = umgebung.Als("sekretariat"))
        {
            id = await Dienst<HilferufDienst>(s).AusloesenAsync(Hilferufart.Unterstuetzung, "Raum 104", null);
        }

        await using (var s = umgebung.Als("lehrkraft-bra"))
        {
            (await Dienst<HilferufDienst>(s).OffeneAsync()).ShouldNotContain(r => r.Id == id);
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var h = Dienst<HilferufDienst>(s);
            (await h.OffeneAsync()).ShouldContain(r => r.Id == id && r.IchBinEmpfaenger);
            await h.ErledigtAsync(id);
        }
    }

    [Fact]
    public async Task Ohne_Notfallrecht_kein_Hilferuf()
    {
        await using var s = umgebung.Als("mutter-mia", kanal: Kanal.Elternportal);
        await Should.ThrowAsync<FachlicherFehler>(() => Dienst<HilferufDienst>(s).AusloesenAsync(Hilferufart.Unterstuetzung, "Raum 1", null));
    }
}
