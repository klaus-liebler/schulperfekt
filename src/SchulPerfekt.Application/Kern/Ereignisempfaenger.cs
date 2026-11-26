using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Identitaet;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Stundenplan;

namespace SchulPerfekt.Application.Kern;

/// <summary>
/// Konten automatisch anlegen (UC-101): Ereignis „Zugehörigkeit begonnen“ → Konto „vorbereitet“, Zugangscode, Aufgabe „Zugangsbrief drucken“.
/// Hat die Person schon ein Konto (Elternteil wird Beschäftigte/r), wird nur die Zugehörigkeit wirksam.
/// </summary>
public sealed class KontenEmpfaenger(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, KontoDienst konten) : IEreignisempfaenger
{
    public string Name => "Konten";

    public bool Interessiert(string art) => art == Ereignisarten.ZugehoerigkeitBegonnen;

    public async Task VerarbeitenAsync(AusgehendesEreignis ereignis, CancellationToken abbruch)
    {
        var tag = ereignis.Datum ?? ausfuehrung.Heute;
        var zugehoerigkeit = await db.Q<Zugehoerigkeit>().Where(z => z.PersonId == ereignis.GegenstandId && z.ErsetztDurchId == null && z.SchuleId == ereignis.SchuleId)
            .OrderByDescending(z => z.GueltigVon).FirstOrDefaultAsync(abbruch);
        if (zugehoerigkeit is null || zugehoerigkeit.Art is Zugehoerigkeitsart.Angemeldet or Zugehoerigkeitsart.Extern or Zugehoerigkeitsart.Kontaktperson)
        {
            return;
        }

        var art = zugehoerigkeit.Art == Zugehoerigkeitsart.Beschaeftigt ? Kontoart.Beschaeftigte : Kontoart.Schueler;
        var klasse = await db.Gueltig<Lerngruppenmitgliedschaft>(tag).Where(m => m.PersonId == ereignis.GegenstandId)
            .Join(db.Q<Lerngruppe>().Where(g => g.Art == Lerngruppenart.Klasse), m => m.LerngruppeId, g => g.Id, (m, g) => (Guid?)g.Id).FirstOrDefaultAsync(abbruch);
        var v = vorgaenge.Neu("Konto automatisch angelegt", Umkehrbarkeit.Umkehrbar, schuleId: ereignis.SchuleId);
        vorgaenge.Bezug(v, "Person", ereignis.GegenstandId);
        await konten.AnlegenAsync(v, ereignis.GegenstandId, art, art == Kontoart.Schueler ? klasse : null, abbruch);
        await db.SaveChangesAsync(abbruch);
    }
}
