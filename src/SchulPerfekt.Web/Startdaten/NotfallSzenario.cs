using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Notfall;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Notfall;
using SchulPerfekt.Infrastructure.Startdaten;

namespace SchulPerfekt.Web.Startdaten;

/// <summary>
/// Demodaten, die nur über die Dienste entstehen können, weil sie verschlüsselt gespeichert werden (Modul 12): Notfallinformationen für Mia und
/// drei weitere Kinder, eingetragen vom Sekretariat. Alles erfunden.
/// </summary>
public static partial class Ergaenzungen
{
    static partial void Szenarien(IServiceProvider dienste, Demoschuldaten demo, List<Func<Task>> schritte) =>
        schritte.Add(() => NotfallinformationenAsync(dienste, demo));

    private static async Task NotfallinformationenAsync(IServiceProvider dienste, Demoschuldaten demo)
    {
        await using var scope = dienste.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<Datenbank>();
        var konto = await db.Q<Konto>().SingleAsync(k => k.Id == demo.Konten["sekretariat"]);
        var a = sp.GetRequiredService<Ausfuehrung>();
        a.KontoId = konto.Id;
        a.PersonId = konto.PersonId;
        a.SchuleId = demo.SchuleId;
        a.ZweiterFaktor = true;
        var gesundheit = sp.GetRequiredService<GesundheitDienst>();
        var heute = a.Heute;

        var mia = await db.Q<Konto>().Where(k => k.Id == demo.Konten["mutter-mia"]).Select(k => k.PersonId).SingleAsync();
        var kindMia = await db.Q<Domain.Personen.Sorgebeziehung>().Where(s => s.PersonId == mia).Select(s => s.KindId).FirstAsync();
        await gesundheit.ErfassenAsync(kindMia, new Notfalleingabe(Gesundheitsart.Allergie, Schweregrad.Lebensbedrohlich, "Erdnussallergie (Anaphylaxie)",
            "Bei Schwellung im Gesicht, Atemnot oder Erbrechen: EpiPen in den Oberschenkel, 112 rufen, dann Eltern. Kind nicht allein lassen, hinlegen.",
            "EpiPen 0,15 mg (laut Plan Dr. Sommer, erfunden)", "Ranzen, Seitenfach; Ersatz im Sekretariat", heute.AddDays(20), true));
        await gesundheit.BestaetigenAsync(kindMia);

        // drei weitere Kinder der Demoschule mit typischen Hinweisen
        var andere = await db.Gueltig<Domain.Personen.Zugehoerigkeit>(heute)
            .Where(z => z.SchuleId == demo.SchuleId && z.Art == Domain.Personen.Zugehoerigkeitsart.Schueler && z.PersonId != kindMia)
            .OrderBy(z => z.PersonId).Select(z => z.PersonId).Skip(7).Take(3).ToListAsync();
        if (andere.Count < 3)
        {
            return;
        }

        await gesundheit.ErfassenAsync(andere[0], new Notfalleingabe(Gesundheitsart.Erkrankung, Schweregrad.Mittel, "Asthma bronchiale",
            "Bei Atemnot: Spray (2 Hübe), aufrecht sitzen lassen, ruhig atmen. Wird es nach 10 Minuten nicht besser: 112 und Eltern.",
            "Salbutamol-Spray", "Ranzen", heute.AddMonths(8), true));
        await gesundheit.ErfassenAsync(andere[1], new Notfalleingabe(Gesundheitsart.Erkrankung, Schweregrad.Lebensbedrohlich, "Diabetes Typ 1",
            "Bei Zittern, Schwitzen, Verwirrtheit (Unterzucker): sofort Traubenzucker oder Saft, nicht allein lassen. Bewusstlos: stabile Seitenlage, 112.",
            "Traubenzucker; Notfall-Glukagon", "Sekretariat (Kühlschrank)", heute.AddMonths(3), false));
        await gesundheit.ErfassenAsync(andere[2], new Notfalleingabe(Gesundheitsart.Allergie, Schweregrad.Mittel, "Bienen- und Wespengiftallergie",
            "Nach Stich: Stachel entfernen, kühlen, Antihistaminikum-Tropfen; bei Atemnot oder Kreislaufproblemen 112.", null, null, null, false));
    }
}
