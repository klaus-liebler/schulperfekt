using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Statistik;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Domain.Wohlbefinden;

namespace SchulPerfekt.Application.Wohlbefinden;

public sealed record OffenesFeedback(Guid Id, string Lehrkraft, DateOnly Ende, bool Beantwortet);

public sealed record Feedbackmittel(Feedbackaspekt Aspekt, double? Mittelwert);

public sealed record Feedbackergebnis(Guid Id, string Lehrkraft, bool Eigene, string Klasse, DateOnly Beginn, DateOnly Ende, int Antworten, int Mindestgroesse,
    IReadOnlyList<Feedbackmittel> Werte, IReadOnlyList<string> Wuensche, bool FuerSchulleitungFreigegeben)
{
    public bool Auswertbar => Antworten >= Mindestgroesse;
}

/// <summary>
/// Feedback von Kindern an die eigene Lehrkraft (Modul 24, UC-2404, FA-2404): vier feste Aussagen (1 bis 4) und ein freiwilliger kurzer Wunsch.
/// Anonym wie die Stimmungsabfrage (Teilnahme getrennt von der Antwort, zufällige Kennungen), Auswertung erst ab k Antworten. Ergebnisse sieht nur
/// die Lehrkraft; die Schulleitung nur, wenn die Lehrkraft sie ausdrücklich freigibt.
/// </summary>
public sealed class FeedbackDienst(Datenbank db, Ausfuehrung ausfuehrung, Rechtepruefer rechte, Personenverzeichnis verzeichnis, Schulregeln regeln)
{
    private const int WunschLaenge = 300;

    /// <summary>Feedbackrunde in einer Klasse starten, in der die Lehrkraft unterrichtet (ab Jahrgang 3, höchstens 14 Tage).</summary>
    public async Task<Guid> StartenAsync(Guid klasse, int tage = 7, CancellationToken abbruch = default)
    {
        var rollen = await rechte.EigeneRollenAsync(abbruch);
        if (!rollen.Any(r => r.Rolle is Rolle.Klassenleitung or Rolle.Unterrichtend && r.Bereich.Contains(klasse)))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Feedback holen Sie in Klassen ein, in denen Sie unterrichten.", "Unterrichtend");
        }

        var heute = ausfuehrung.Heute;
        var jahrgang = await db.Gueltig<Lerngruppenangaben>(heute).Where(a => a.LerngruppeId == klasse).Select(a => a.Jahrgang).FirstOrDefaultAsync(abbruch);
        if ((jahrgang ?? 0) < WohlbefindenDienst.AbJahrgang)
        {
            throw new FachlicherFehler("JAHRGANG", $"Schriftliches Feedback gibt es ab Jahrgang {WohlbefindenDienst.AbJahrgang}; mit Jüngeren besser im Gespräch.");
        }

        var ich = ausfuehrung.Person;
        if (await db.Q<Feedbackrunde>().AnyAsync(r => r.LehrkraftId == ich && r.LerngruppeId == klasse && r.Ende >= heute, abbruch))
        {
            throw new FachlicherFehler("LAEUFT", "In dieser Klasse läuft schon eine Feedbackrunde von Ihnen.");
        }

        var runde = new Feedbackrunde { SchuleId = ausfuehrung.Schule, LehrkraftId = ich, LerngruppeId = klasse, Beginn = heute, Ende = heute.AddDays(Math.Clamp(tage, 1, 14)) };
        db.Add(runde);
        await db.SaveChangesAsync(abbruch);
        return runde.Id;
    }

    /// <summary>Offene Feedbackrunden der eigenen Klasse (App des Kindes).</summary>
    public async Task<IReadOnlyList<OffenesFeedback>> OffenAsync(CancellationToken abbruch = default)
    {
        var heute = ausfuehrung.Heute;
        var person = ausfuehrung.Person;
        var klasse = (await verzeichnis.KlassenAsync([person], heute, abbruch)).GetValueOrDefault(person);
        if (klasse.Id == Guid.Empty)
        {
            return [];
        }

        var offen = await db.Q<Feedbackrunde>().Where(r => r.LerngruppeId == klasse.Id && r.Beginn <= heute && heute <= r.Ende).ToListAsync(abbruch);
        var ids = offen.Select(r => r.Id).ToList();
        var schon = await db.Q<Feedbackteilnahme>().Where(t => ids.Contains(t.FeedbackrundeId) && t.PersonId == person).Select(t => t.FeedbackrundeId).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(offen.Select(r => r.LehrkraftId).Distinct(), heute, abbruch);
        return offen.Select(r => new OffenesFeedback(r.Id, namen.TryGetValue(r.LehrkraftId, out var p) ? p.Anzeigename : "?", r.Ende, schon.Contains(r.Id))).ToList();
    }

    /// <summary>Anonym antworten: je Aussage ein Wert von 1 bis 4, optional ein Wunsch; nur Kinder der Klasse, nur einmal.</summary>
    public async Task AntwortenAsync(Guid rundeId, IReadOnlyDictionary<Feedbackaspekt, int> werte, string? wunsch, CancellationToken abbruch = default)
    {
        var heute = ausfuehrung.Heute;
        var person = ausfuehrung.Person;
        var r = await db.Q<Feedbackrunde>().SingleOrDefaultAsync(x => x.Id == rundeId, abbruch) ?? throw new FachlicherFehler("UNBEKANNT", "Diese Feedbackrunde gibt es nicht.");
        var klasse = (await verzeichnis.KlassenAsync([person], heute, abbruch)).GetValueOrDefault(person);
        if (klasse.Id != r.LerngruppeId || !await rechte.HatRolleAsync(Rolle.Schueler))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Diese Feedbackrunde ist für eine andere Klasse.");
        }

        if (heute < r.Beginn || heute > r.Ende)
        {
            throw new FachlicherFehler("GESCHLOSSEN", "Diese Feedbackrunde ist nicht mehr offen.");
        }

        if (werte.Count != Enum.GetValues<Feedbackaspekt>().Length || werte.Values.Any(w => w is < 1 or > 4))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte zu jeder Aussage einen Wert von 1 bis 4 wählen.");
        }

        if (await db.Q<Feedbackteilnahme>().AnyAsync(t => t.FeedbackrundeId == rundeId && t.PersonId == person, abbruch))
        {
            throw new FachlicherFehler("SCHON_GEANTWORTET", "Du hast schon geantwortet. Danke!");
        }

        var w = string.IsNullOrWhiteSpace(wunsch) ? null : wunsch.Trim()[..Math.Min(wunsch.Trim().Length, WunschLaenge)];
        var a = new Feedbackantwort { FeedbackrundeId = rundeId, Tag = heute, Wunsch = w };
        db.Add(new Feedbackteilnahme { FeedbackrundeId = rundeId, PersonId = person });
        db.Add(a);
        foreach (var (aspekt, wert) in werte)
        {
            db.Add(new Feedbackwert { FeedbackantwortId = a.Id, Aspekt = aspekt, Wert = wert });
        }

        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Ergebnisse: eigene Runden; die Schulleitung zusätzlich freigegebene Runden anderer Lehrkräfte. Werte und Wünsche erst ab k Antworten.</summary>
    public async Task<IReadOnlyList<Feedbackergebnis>> ErgebnisseAsync(CancellationToken abbruch = default)
    {
        var ich = ausfuehrung.Person;
        var leitung = await rechte.HatRolleAsync(Rolle.Schulleitung);
        var k = (await regeln.WertAsync(ausfuehrung.Schule, SmartStatistikDienst.Mindestzellgroesse, ausfuehrung.Heute, abbruch)).AlsZahl;
        var runden = await db.Q<Feedbackrunde>().Where(r => r.SchuleId == ausfuehrung.Schule && (r.LehrkraftId == ich || leitung && r.FuerSchulleitungFreigegeben))
            .OrderByDescending(r => r.Beginn).Take(50).ToListAsync(abbruch);
        var ids = runden.Select(r => r.Id).ToList();
        var antworten = await db.Q<Feedbackantwort>().Where(a => ids.Contains(a.FeedbackrundeId)).ToListAsync(abbruch);
        var aids = antworten.Select(a => a.Id).ToList();
        var werte = (await db.Q<Feedbackwert>().Where(w => aids.Contains(w.FeedbackantwortId)).ToListAsync(abbruch)).ToLookup(w => w.FeedbackantwortId);
        var namen = await verzeichnis.KurzAsync(runden.Select(r => r.LehrkraftId).Distinct(), ausfuehrung.Heute, abbruch);
        var klassen = await db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute).Where(x => runden.Select(r => r.LerngruppeId).Contains(x.LerngruppeId))
            .ToDictionaryAsync(x => x.LerngruppeId, x => x.Name, abbruch);
        return runden.Select(r =>
        {
            var eigene = antworten.Where(a => a.FeedbackrundeId == r.Id).ToList();
            var ok = eigene.Count >= k;
            var mittel = Enum.GetValues<Feedbackaspekt>().Select(asp =>
            {
                var liste = eigene.SelectMany(a => werte[a.Id]).Where(w => w.Aspekt == asp).Select(w => w.Wert).ToList();
                return new Feedbackmittel(asp, ok && liste.Count > 0 ? Math.Round(liste.Average(), 1) : null);
            }).ToList();
            var wuensche = ok ? eigene.Where(a => a.Wunsch is not null).Select(a => a.Wunsch!).Order(StringComparer.Ordinal).ToList() : [];
            return new Feedbackergebnis(r.Id, namen.TryGetValue(r.LehrkraftId, out var p) ? p.Anzeigename : "?", r.LehrkraftId == ich, klassen.GetValueOrDefault(r.LerngruppeId, "?"),
                r.Beginn, r.Ende, eigene.Count, k, mittel, wuensche, r.FuerSchulleitungFreigegeben);
        }).ToList();
    }

    /// <summary>Freigabe für die Schulleitung erteilen oder zurücknehmen – nur die Lehrkraft selbst.</summary>
    public async Task FreigebenAsync(Guid rundeId, bool freigeben, CancellationToken abbruch = default)
    {
        var r = await db.Q<Feedbackrunde>().SingleOrDefaultAsync(x => x.Id == rundeId && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Feedbackrunde gibt es nicht.");
        if (r.LehrkraftId != ausfuehrung.Person)
        {
            throw new FachlicherFehler("KEIN_RECHT", "Nur die Lehrkraft selbst entscheidet, ob die Schulleitung ihr Feedback sieht.");
        }

        r.FuerSchulleitungFreigegeben = freigeben;
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Klassen ab Jahrgang 3, in denen die angemeldete Person unterrichtet.</summary>
    public async Task<IReadOnlyList<(Guid Id, string Name)>> EigeneKlassenAsync(CancellationToken abbruch = default)
    {
        var rollen = await rechte.EigeneRollenAsync(abbruch);
        var ids = rollen.Where(r => r.Rolle is Rolle.Klassenleitung or Rolle.Unterrichtend).SelectMany(r => r.Bereich).Distinct().ToList();
        var liste = await db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute).Where(a => ids.Contains(a.LerngruppeId) && a.Jahrgang >= WohlbefindenDienst.AbJahrgang)
            .OrderBy(a => a.Name).Select(a => new { a.LerngruppeId, a.Name }).ToListAsync(abbruch);
        return liste.Select(a => (a.LerngruppeId, a.Name)).ToList();
    }
}
