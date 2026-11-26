using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Dokumente;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Stundenplan;

namespace SchulPerfekt.Application.Dokumente;

public sealed record Dokumentzeile(Guid Id, Dokumentart Art, string Titel, DateOnly Stichtag, string Pruefcode, bool Signiert, Ausfuehrungskontext Kontext, Guid? NeuausstellungVonId);

/// <summary>Dokumente der Schule (FK-09 „Dokumente“): Liste, Schulbescheinigung mit Daten zum Stichtag (R7), Nachdruck liefert das Original (R5).</summary>
public sealed class Bescheinigungen(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis, Dokumentdienst dokumente)
{
    public async Task<IReadOnlyList<Dokumentzeile>> ListeAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Dokumente, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        var signiert = db.Q<Signatur>().Select(s => s.GegenstandId);
        return await db.Q<Dokument>().Where(d => d.SchuleId == ausfuehrung.Schule).OrderByDescending(d => d.Id).Take(200)
            .Select(d => new Dokumentzeile(d.Id, d.Art, d.Titel, d.Stichtag, d.Pruefcode, signiert.Contains(d.Id), d.Kontext, d.NeuausstellungVonId)).ToListAsync(abbruch);
    }

    /// <summary>Schulbescheinigung zum Ausstellungsdatum (Klasse, Schuljahr) vorbereiten; signiert wird persönlich im Browser.</summary>
    public async Task<(Guid DokumentId, string Pruefwert)> SchulbescheinigungAsync(Guid personId, Guid? neuausstellungVon = null, string? grund = null, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Dokumente, new Gegenstandsbereich(ausfuehrung.Schule, PersonId: personId), abbruch);
        if (neuausstellungVon is not null && string.IsNullOrWhiteSpace(grund))
        {
            throw new FachlicherFehler("GRUND_FEHLT", "Eine Neuausstellung braucht einen Grund (FK-09 R5).");
        }

        var tag = ausfuehrung.Heute;
        var p = await verzeichnis.KurzAsync(personId, tag, abbruch);
        var sj = await db.Q<Schuljahr>().Where(s => s.SchuleId == ausfuehrung.Schule && s.Beginn <= tag && s.Ende >= tag).Select(s => s.Name).FirstOrDefaultAsync(abbruch);
        var v = vorgaenge.Neu(neuausstellungVon is null ? "Schulbescheinigung erstellt" : "Schulbescheinigung neu ausgestellt", Umkehrbarkeit.NurKorrigierbar, grund);
        var text = $"Hiermit wird bescheinigt, dass {p.Vorname} {p.Nachname}, geboren am {p.Geburtsdatum:dd.MM.yyyy}, im Schuljahr {sj} die Klasse {p.Klasse} unserer Schule besucht.";
        var d = await dokumente.ErzeugenAsync(v, Dokumentart.Schulbescheinigung, "Person", personId, tag, "Schulbescheinigung", text,
            "Persönlich signiert. Keine qualifizierte elektronische Signatur, kein Ersatz der Schriftform (FA-2113).", neuausstellungVon, abbruch);
        await db.SaveChangesAsync(abbruch);
        return (d.Id, d.Pruefsumme);
    }

    public async Task<Dokument?> DokumentAsync(Guid id, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Dokumente, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        return await db.Q<Dokument>().SingleOrDefaultAsync(d => d.Id == id && d.SchuleId == ausfuehrung.Schule, abbruch);
    }
}
