using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Vertretung;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Vertretung;

namespace SchulPerfekt.Application.Bedienhilfen;

/// <summary>Wer krankgemeldet wird: Kind oder Beschäftigte/r (FK-16 R4).</summary>
public enum Meldeperson
{
    Kind,
    Beschaeftigt,
}

/// <summary>
/// Krankmeldung aus der Schnellauswahl (FK-16, FA-3232): eine Eingabe für Kinder, Lehrkräfte und Personal – SchulPerfekt erkennt an der Zugehörigkeit,
/// was gemeint ist, und ruft den passenden Dienst (Krankmeldung des Kindes mit Klassenbuch und Ganztag bzw. Abwesenheit mit Vertretungsvorschlag).
/// Rechte prüfen die aufgerufenen Dienste selbst.
/// </summary>
public sealed class Schnellmeldung(Datenbank db, Ausfuehrung ausfuehrung, Rechtepruefer rechte, Personenverzeichnis verzeichnis, KommunikationDienst kommunikation,
    VertretungDienst vertretung)
{
    private static readonly Zugehoerigkeitsart[] Meldbar = [Zugehoerigkeitsart.Schueler, Zugehoerigkeitsart.Beschaeftigt];

    /// <summary>Kinder und Beschäftigte der Schule, fehlertolerant (FA-3227).</summary>
    public async Task<IReadOnlyList<Personenkurz>> SuchenAsync(string text, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Stammdaten, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        return await verzeichnis.SuchenAsync(ausfuehrung.Schule, text, ausfuehrung.Heute, Meldbar, 12, abbruch);
    }

    public async Task<Meldeperson> ArtAsync(Guid person, CancellationToken abbruch = default)
    {
        var arten = await db.Gueltig<Zugehoerigkeit>(ausfuehrung.Heute).Where(z => z.PersonId == person && z.SchuleId == ausfuehrung.Schule)
            .Select(z => z.Art).ToListAsync(abbruch);
        return arten.Contains(Zugehoerigkeitsart.Schueler) ? Meldeperson.Kind
            : arten.Contains(Zugehoerigkeitsart.Beschaeftigt) ? Meldeperson.Beschaeftigt
            : throw new FachlicherFehler("NICHT_MELDBAR", "Krankmelden lassen sich hier Kinder und Beschäftigte der Schule.");
    }

    /// <summary>Krank ab heute (ab Stunde) bis einschließlich <paramref name="bis"/>.</summary>
    public async Task<NaechsteSchritte> KrankAsync(Guid person, DateOnly bis, int? abStunde, string? bemerkung, CancellationToken abbruch = default)
    {
        var heute = ausfuehrung.Heute;
        if (bis < heute)
        {
            throw new FachlicherFehler("ZEITRAUM_UNGUELTIG", "„bis“ liegt vor heute.");
        }

        return await ArtAsync(person, abbruch) == Meldeperson.Kind
            ? await kommunikation.KrankmeldenAsync([person], heute, bis, abStunde, bemerkung, abbruch: abbruch)
            : (await vertretung.MeldenAsync(person, Abwesenheitsart.Krank, heute, bis, abStunde, bemerkung, abbruch)).Folgeschritte;
    }
}
