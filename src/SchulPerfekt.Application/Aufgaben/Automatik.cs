using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Identitaet;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Klassenbuch;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Application.Vertretung;
using SchulPerfekt.Domain.Aufgaben;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Klassenbuch;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Mandanten;

namespace SchulPerfekt.Application.Aufgaben;

/// <summary>
/// Nachfrage bei unerklärtem Fehlen (FK-07 R6, R7): Ist ein Kind zur Nachfrageschwelle in mindestens einer Stunde als abwesend beobachtet
/// und liegt keine Erklärung vor, wird einmal je Person und Tag nachgefragt (Nachricht mit Auswahl, Schulsiegel) und eine Aufgabe im Korb des
/// Sekretariats angelegt, die sich mit einer Erklärung selbst schließt und zur zweiten Schwelle zur Schulleitung eskaliert.
/// </summary>
public sealed class Nachfrage(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, StundenplanDienst plan, KlassenbuchDienst klassenbuch, Schulregeln regeln,
    AufgabenDienst aufgaben, KommunikationDienst kommunikation, Personenverzeichnis verzeichnis)
{
    public async Task<int> PruefenAsync(Guid schuleId, CancellationToken abbruch = default)
    {
        ausfuehrung.AlsAutomatik(schuleId, "Nachfrage bei unerklärtem Fehlen", ausfuehrung.Kontext);
        var tag = ausfuehrung.Heute;
        var nachStunde = await regeln.WertAsync(schuleId, Regelschluessel.NachfrageNachStunde, tag, abbruch);
        var eskalation = await regeln.WertAsync(schuleId, Regelschluessel.EskalationUhrzeit, tag, abbruch);
        var zeiten = await plan.ZeitfensterAsync(schuleId, tag, abbruch);
        if (!zeiten.TryGetValue(nachStunde.AlsZahl, out var schwelle) || ausfuehrung.Jetzt < Schulzeit.AlsUtc(tag, schwelle.Ende))
        {
            return 0;
        }

        var stunden = (await plan.TagesplanAsync(schuleId, tag, abbruch)).Where(s => s.Stunde <= nachStunde.AlsZahl).ToList();
        var ids = stunden.Select(s => s.StundeninstanzId).ToList();
        var abwesend = await (from e in db.Q<Anwesenheitserfassung>().Where(e => ids.Contains(e.StundeninstanzId))
                              join b in db.Q<Beobachtung>() on e.Id equals b.ErfassungId
                              select new { b.PersonId, b.Art, e.Geraetezeit, e.StundeninstanzId }).ToListAsync(abbruch);
        var kandidaten = abwesend.GroupBy(a => (a.PersonId, a.StundeninstanzId)).Select(g => g.OrderBy(x => x.Geraetezeit).Last())
            .Where(x => x.Art == Beobachtungsart.Abwesend).Select(x => x.PersonId).Distinct().ToList();
        var anzahl = 0;
        foreach (var kind in kandidaten)
        {
            var erkl = (await klassenbuch.ErklaerungenAsync([kind], tag, 1, abbruch))[kind];
            if (erkl.Count > 0)
            {
                continue;
            }

            var schluessel = $"Nachfrage:{tag:yyyy-MM-dd}:{kind:N}";
            if (await db.Q<Aufgabe>().AnyAsync(a => a.SchuleId == schuleId && a.Schluessel == schluessel, abbruch))
            {
                continue;
            }

            var kurz = await verzeichnis.KurzAsync(kind, tag, abbruch);
            var v = vorgaenge.Neu("Unerklärtes Fehlen erkannt", Umkehrbarkeit.Umkehrbar, schuleId: schuleId);
            var faellig = Schulzeit.AlsUtc(tag, eskalation.AlsUhrzeit);
            await aufgaben.AnlegenAsync(v, Aufgabenregeln.UnerklaertesFehlen, schluessel, "Person", kind, Rolle.Sekretariat, null,
                $"Unerklärtes Fehlen: {kurz.Anzeigename} ({kurz.Klasse})", faellig, $"personen/{kind}", TimeSpan.Zero, abbruch: abbruch);
            await db.SaveChangesAsync(abbruch);
            var nachricht = await kommunikation.EntwurfAsync($"Ist {kurz.Vorname} heute krank?",
                $"{kurz.Vorname} fehlt heute seit der {stunden.Where(s => s.Lerngruppen.Count > 0).Select(s => s.Stunde).DefaultIfEmpty(1).Min()}. Stunde, und uns liegt keine Krankmeldung vor. " +
                "Bitte antworten Sie kurz – oder melden Sie Ihr Kind direkt krank.",
                [new Nachrichtenziel { Art = Zielart.Kind, KindId = kind }], Wichtigkeit.Dringend, Domain.Kommunikation.Bestaetigungsregel.MindestensEinSorgeberechtigter,
                Bestaetigungsart.Auswahl, tag, null, ["krank", "unterwegs", "weiß nicht"], abbruch: abbruch);
            var n = await db.Q<Nachricht>().SingleAsync(x => x.Id == nachricht, abbruch);
            n.IstNachfrage = true;
            await db.SaveChangesAsync(abbruch);
            await kommunikation.VersendenAsync(nachricht, abbruch);
            anzahl++;
        }

        return anzahl;
    }
}

/// <summary>
/// Widerspruch „krank gemeldet, aber im Unterricht“ (NFA-21): die Eltern erfahren es sofort – zur Sicherheit, falls die Meldung nicht von
/// ihnen stammt oder das Kind doch gekommen ist. Keine Bestätigungspflicht; die Krankmeldung bleibt gespeichert.
/// </summary>
public sealed class WiderspruchEmpfaenger(KommunikationDienst kommunikation, Personenverzeichnis verzeichnis) : IEreignisempfaenger
{
    public string Name => "Eltern bei Widerspruch informieren";

    public bool Interessiert(string art) => art == Ereignisarten.AnwesenheitWiderspruch;

    public async Task VerarbeitenAsync(AusgehendesEreignis ereignis, CancellationToken abbruch)
    {
        var tag = ereignis.Datum ?? DateOnly.FromDateTime(ereignis.Zeitpunkt.UtcDateTime);
        var kind = await verzeichnis.KurzAsync(ereignis.GegenstandId, tag, abbruch);
        var nachricht = await kommunikation.EntwurfAsync($"{kind.Vorname} ist heute in der Schule",
            $"Für {kind.Vorname} liegt für heute eine Krank- bzw. Abwesenheitsmeldung vor, {kind.Vorname} ist aber im Unterricht. " +
            "Falls das so in Ordnung ist, müssen Sie nichts tun. Falls nicht, melden Sie sich bitte im Sekretariat. Die Klassenleitung ist informiert.",
            [new Nachrichtenziel { Art = Zielart.Kind, KindId = ereignis.GegenstandId }], Wichtigkeit.Wichtig, Domain.Kommunikation.Bestaetigungsregel.Keine,
            Bestaetigungsart.Gelesen, tag, null, abbruch: abbruch);
        await kommunikation.VersendenAsync(nachricht, abbruch);
    }
}

/// <summary>Familienbeziehung geändert → offene Bestätigungspflichten neu berechnen (FK-08 R8).</summary>
public sealed class FamilienEmpfaenger(KommunikationDienst kommunikation, Datenbank db) : IEreignisempfaenger
{
    public string Name => "Bestätigungspflichten";

    public bool Interessiert(string art) => art == Ereignisarten.FamilienbeziehungGeaendert;

    public async Task VerarbeitenAsync(AusgehendesEreignis ereignis, CancellationToken abbruch)
    {
        await kommunikation.PflichtenNeuBerechnenAsync(ereignis.GegenstandId, abbruch);
        await db.SaveChangesAsync(abbruch);
    }
}

/// <summary>Planstand freigegeben → künftige Vertretungen auf Konflikte prüfen (FK-06 R6) und Anzeigen aktualisieren.</summary>
public sealed class PlanEmpfaenger(IEnumerable<IPlanmelder> melder, Ausfuehrung ausfuehrung) : IEreignisempfaenger
{
    public string Name => "Anzeigen";

    public bool Interessiert(string art) => art is Ereignisarten.PlanstandFreigegeben or Ereignisarten.SchuelerabwesenheitGemeldet or Ereignisarten.BeschaeftigtenabwesenheitGemeldet;

    public async Task VerarbeitenAsync(AusgehendesEreignis ereignis, CancellationToken abbruch)
    {
        if (ereignis.SchuleId is { } s)
        {
            foreach (var m in melder)
            {
                await m.MeldenAsync(s, ereignis.Datum ?? ausfuehrung.Heute);
            }
        }
    }
}

/// <summary>Läufe des Zeitplaners (FA-2003) mit Laufprotokoll; ein gescheiterter Lauf erzeugt eine Aufgabe für die Systemverwaltung.</summary>
public sealed class Zeitplanerlaeufe(Datenbank db, Ausfuehrung ausfuehrung)
{
    public async Task<Zeitplanerlauf> AusfuehrenAsync(string art, Func<Guid, Task<int>> jeSchule, CancellationToken abbruch = default)
    {
        var lauf = new Zeitplanerlauf { Art = art, Start = ausfuehrung.Jetzt };
        var schulen = await db.Q<Schule>().Select(s => new { s.Id, s.Kontext }).ToListAsync(abbruch);
        try
        {
            foreach (var s in schulen)
            {
                lauf.Anzahl += await jeSchule(s.Id);
            }

            lauf.Erfolgreich = true;
        }
        catch (Exception fehler) when (fehler is not OperationCanceledException)
        {
            lauf.Fehler = fehler.Message;
        }

        lauf.Ende = ausfuehrung.Jetzt;
        db.Add(lauf);
        await db.SaveChangesAsync(abbruch);
        return lauf;
    }
}
