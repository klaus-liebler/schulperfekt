using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Termine;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Termine;
using SchulPerfekt.Infrastructure.Startdaten;

namespace SchulPerfekt.Web.Startdaten;

/// <summary>Demodaten zu Modul 9 (Schultermine, Konferenz mit Tagesordnung), über die echten Dienste. Alles erfunden.</summary>
public static partial class Ergaenzungen
{
    private static async Task TermineAsync(IServiceProvider dienste, Demoschuldaten demo)
    {
        await AlsAsync(dienste, demo, "schulleitung", async sp =>
        {
            var heute = sp.GetRequiredService<Ausfuehrung>().Heute;
            var t = sp.GetRequiredService<SchulterminDienst>();
            await t.AnlegenAsync(new Terminangaben("Elternabend Klassen 1", heute.AddDays(9), null, new TimeOnly(19, 30), new TimeOnly(21, 0), "Aula", Terminzielgruppe.Eltern, null,
                false));
            await t.AnlegenAsync(new Terminangaben("Adventssingen auf dem Schulhof", heute.AddDays(12), null, new TimeOnly(8, 0), new TimeOnly(8, 30), "Schulhof",
                Terminzielgruppe.Alle, null, true));
            await t.AnlegenAsync(new Terminangaben("Pädagogischer Tag (unterrichtsfrei)", heute.AddDays(30), null, null, null, "Lehrerzimmer", Terminzielgruppe.Kollegium, null,
                false));
            await t.AnlegenAsync(new Terminangaben("Lesenacht 3a", heute.AddDays(16), heute.AddDays(17), new TimeOnly(18, 0), new TimeOnly(9, 0), "Bücherei",
                Terminzielgruppe.Lerngruppe, demo.Klassen["3a"], false));

            var s = sp.GetRequiredService<SitzungDienst>();
            var id = await s.AnlegenAsync(Sitzungsart.Lehrerkonferenz, "2. Lehrerkonferenz", Schulzeit.AlsUtc(heute.AddDays(8), new TimeOnly(14, 30)), "Lehrerzimmer",
                ["Begrüßung und Protokoll der letzten Sitzung", "Medienkonzept: Beschluss der Fassung 2026", "Planung Adventszeit", "Verschiedenes"]);
            await s.EinladenAsync(id);
        });
    }
}
