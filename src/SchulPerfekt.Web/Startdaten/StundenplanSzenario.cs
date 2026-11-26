using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Wuensche;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Planung;
using SchulPerfekt.Infrastructure.Startdaten;

namespace SchulPerfekt.Web.Startdaten;

/// <summary>
/// Stundenplankonzept der Demoschule (FA-325, FA-326): Die Schulleitung legt über das Regelformular Raum- und pädagogische Regeln an – Sport nur in
/// einer der drei Sporthallen (zwei städtische nur zu Hallenzeiten), Sport immer als Doppelstunde, Hauptfächer täglich und nicht direkt nacheinander,
/// Sport möglichst nicht in der ersten Stunde.
/// </summary>
public static partial class Ergaenzungen
{
    private static async Task StundenplanregelnAsync(IServiceProvider dienste, Demoschuldaten demo)
    {
        await using var scope = dienste.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var k = await sp.GetRequiredService<Datenbank>().Q<Konto>().SingleAsync(x => x.Id == demo.Konten["schulleitung"]);
        var a = sp.GetRequiredService<Ausfuehrung>();
        (a.KontoId, a.PersonId, a.SchuleId, a.ZweiterFaktor) = (k.Id, k.PersonId, demo.SchuleId, true);
        var w = sp.GetRequiredService<WunschDienst>();
        await w.FormularAsync("RaumMerkmal", new Dictionary<string, string> { ["fach"] = "SP", ["merkmal"] = "Sporthalle" }, Haerte.Hart, Gewichtsstufe.Hoch);
        await w.FormularAsync("Doppelstunde", new Dictionary<string, string> { ["fach"] = "SP", ["anzahl"] = "alle" }, Haerte.Hart, Gewichtsstufe.Hoch);
        await w.FormularAsync("FachTaeglich", new Dictionary<string, string> { ["fach"] = "Hauptfächer" }, Haerte.Weich, Gewichtsstufe.Hoch);
        await w.FormularAsync("NichtHintereinander", new Dictionary<string, string> { ["fach"] = "Hauptfächer" }, Haerte.Weich, Gewichtsstufe.Mittel);
        await w.FormularAsync("NichtInStunden", new Dictionary<string, string> { ["fach"] = "SP", ["stunden"] = "1" }, Haerte.Weich, Gewichtsstufe.Gering);
    }
}
