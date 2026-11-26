using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Fachregeln;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Modul 31: Sprachagent trägt nach Identifikation ein, Telefonnotizen und Anruferkennung.</summary>
[Collection("Organisation")]
public sealed class TelefonieTests(OrganisationUmgebung umgebung)
{
    [Fact]
    public async Task Sprachagent_traegt_Krankmeldung_im_Namen_der_Mutter_ein()
    {
        await using var s = umgebung.Als("sekretariat");
        var db = s.ServiceProvider.GetRequiredService<Datenbank>();
        var heute = s.ServiceProvider.GetRequiredService<Ausfuehrung>().Heute;
        var mutter = await db.Q<Konto>().Where(k => k.Id == umgebung.Demo.Konten["mutter-mia"]).Select(k => k.PersonId).SingleAsync();
        var nummer = await db.Gueltig<Kontaktweg>(heute).Where(k => k.PersonId == mutter && k.Art == Kontaktart.TelefonMobil).Select(k => k.Wert).FirstAsync();
        var kind = await db.Q<Sorgebeziehung>().Where(x => x.PersonId == mutter).Select(x => x.KindId).FirstAsync();
        var geburt = await db.Gueltig<Personenkern>(heute).Where(k => k.PersonId == kind).Select(k => k.Geburtsdatum).SingleAsync();

        var t = s.ServiceProvider.GetRequiredService<TelefonieDienst>();
        (await t.ErkennenAsync("+49 " + nummer[1..])).ShouldNotBeNull().PersonId.ShouldBe(mutter);
        var (z, _) = await t.AnrufAsync(nummer);
        var a = await t.SchrittAsync(nummer, z, "Mia ist krank");
        a = await t.SchrittAsync(nummer, a.Zustand, geburt.ToString("dd.MM.yyyy"));
        a = await t.SchrittAsync(nummer, a.Zustand, "morgen");
        a = await t.SchrittAsync(nummer, a.Zustand, "ja");
        a.Eintragen.ShouldBeTrue();

        var meldung = await db.Q<Schuelerabwesenheit>().Where(m => m.KindId == kind).OrderByDescending(m => m.Id).FirstAsync();
        var vorgang = await db.Q<Vorgang>().SingleAsync(v => v.Id == meldung.GemeldetDurchId);
        vorgang.Kanal.ShouldBe(Kanal.Sprachagent);
        (await t.NotizenAsync()).ShouldContain(n => n.VomSprachagenten && n.Zusammenfassung.StartsWith("Krankmeldung"));
        s.ServiceProvider.GetRequiredService<Ausfuehrung>().Kanal.ShouldBe(Kanal.Verwaltung, "Ausführung danach wieder wie vorher");

        // Notiz mit Rückruf, erledigen
        var id = await t.NotizAsync(nummer, "Frage zum Ausflug", true);
        await t.ErledigtAsync(id);
        (await t.NotizenAsync()).Single(n => n.Id == id).Erledigt.ShouldBeTrue();
    }

    [Fact]
    public void Rufnummern_werden_vereinheitlicht()
    {
        TelefonieDienst.Normalisieren("+49 171 5511 234").ShouldBe("01715511234");
        TelefonieDienst.Normalisieren("0049-171/5511234").ShouldBe("01715511234");
        TelefonieDienst.Normalisieren("0171 5511234").ShouldBe("01715511234");
    }
}
