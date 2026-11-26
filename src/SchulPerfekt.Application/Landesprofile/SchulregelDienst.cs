using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Mandanten;

namespace SchulPerfekt.Application.Landesprofile;

public sealed record Schulregelzeile(Regelrahmen Rahmen, Regelwert Wert);

/// <summary>Schulregeln pflegen (FK-00 R16): nur innerhalb des Landesrahmens, bitemporal ab Datum, durch die Schulleitung.</summary>
public sealed class SchulregelDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Schulregeln regeln, Rechtepruefer rechte)
{
    public async Task<IReadOnlyList<Schulregelzeile>> ListeAsync(CancellationToken abbruch = default)
    {
        var profil = await regeln.ProfilAsync(ausfuehrung.Schule, abbruch);
        var liste = new List<Schulregelzeile>();
        foreach (var r in profil.Regeln)
        {
            liste.Add(new(r, await regeln.WertAsync(ausfuehrung.Schule, r.Schluessel, ausfuehrung.Heute, abbruch)));
        }

        return liste;
    }

    public async Task<NaechsteSchritte> SetzenAsync(string schluessel, string wert, DateOnly ab, CancellationToken abbruch = default)
    {
        if (!await rechte.HatRolleAsync(Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Schulregeln pflegt die Schulleitung.", "Schulleitung");
        }

        var profil = await regeln.ProfilAsync(ausfuehrung.Schule, abbruch);
        var rahmen = schluessel.StartsWith("Ki.", StringComparison.Ordinal) ? new Regelrahmen(schluessel, schluessel, "janein", "ja", null, null, "Schule", false, null) : profil.Regel(schluessel);
        Schulregeln.ImRahmen(rahmen, wert).Sicherstellen();
        var v = vorgaenge.Neu($"Schulregel „{rahmen.Name}“ geändert", Umkehrbarkeit.Umkehrbar, $"{wert} ab {ab:dd.MM.yyyy}");
        var alle = await db.Q<Schulregel>().Where(r => r.SchuleId == ausfuehrung.Schule && r.Schluessel == schluessel).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen(alle, new Schulregel { SchuleId = ausfuehrung.Schule, Schluessel = schluessel, Wert = wert }, ab, null, v, Erfassungsart.AenderungAbDatum));
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"„{rahmen.Name}“ = {wert} gilt ab {ab:dd.MM.yyyy}. Begründungen nennen diese Schulregel als Quelle (R17).",
            new Folgeschritt("Weitere Regeln", "einstellungen", true));
    }
}
