using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Application.Vertretung;
using SchulPerfekt.Domain.Ganztag;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Klassenbuch;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Mandanten;
using SchulPerfekt.Domain.Mitwirkung;
using SchulPerfekt.Domain.Notfall;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Domain.Termine;
using SchulPerfekt.Domain.Vertretung;
using Bestaetigungsstand = SchulPerfekt.Fachregeln.Bestaetigungsstand;

namespace SchulPerfekt.Application.Bedienhilfen;

/// <summary>Kennzahl der Startseite: Wert, Titel, Erläuterung, Ton („gut“, „warn“, „info“), Sprungziel.</summary>
public sealed record Kennzahl(string Wert, string Titel, string Erlaeuterung, string Ton, string? Sprungziel);

/// <summary>Was heute im Haus geschieht (Uhrzeit oder „ganztägig“).</summary>
public sealed record Hausereignis(string Zeit, string Text, string? Hinweis, string Ton, string? Sprungziel);

/// <summary>Hinweis zu einem Kind (nur für zuständige Personen; die Entscheidung trifft ein Mensch).</summary>
public sealed record Kindhinweis(Guid KindId, string Kind, string? Klasse, string Text, string Vorschlag, string Sprungziel, string Ton = "warn");

/// <summary>Was die Automatik heute erledigt hat: Uhrzeit des ersten Schritts, Regel, Anzahl und ein lesbarer Satz.</summary>
public sealed record Automatikeintrag(string Uhrzeit, string Regel, int Anzahl, string Text);

/// <summary>Lagebild des Tages für die Startseite (FA-1704): alles zur Laufzeit berechnet, nichts gespeichert.</summary>
public sealed record Tageslagebild(
    string Gruss,
    string Unterzeile,
    IReadOnlyList<Kennzahl> Kennzahlen,
    IReadOnlyList<Hausereignis> ImHaus,
    IReadOnlyList<Kindhinweis> Kinder,
    bool KinderZustaendig,
    IReadOnlyList<Automatikeintrag> Automatik,
    bool Leitung,
    Wohlbefinden.Schulstimmung? Stimmung);

/// <summary>
/// Startseite „Guten Morgen“ (FA-1704, FA-3205): Kennzahlen des Tages (Kinder erwartet, fehlende Lehrkräfte, Ausfall, Rücklauf des jüngsten
/// Elternbriefs), „Heute im Haus“ und „Aufmerksamkeit für einzelne Kinder“. Datensparsam: Kennzahlen nur für Schulleitung und Sekretariat, Hinweise
/// zu Kindern nur für Schulleitung und die eigene Klassenleitung, keine Gründe, keine Gesundheitsdaten. Kacheln ohne Datenquelle entfallen.
/// </summary>
public sealed class Tageslage(
    Datenbank db,
    Ausfuehrung ausfuehrung,
    Rechtepruefer rechte,
    Personenverzeichnis verzeichnis,
    StundenplanDienst plan,
    VertretungDienst vertretung,
    KommunikationDienst kommunikation,
    Schulregeln regeln,
    Wohlbefinden.WohlbefindenDienst wohlbefinden)
{
    /// <summary>Ab so vielen gemeldeten Fehltagen in sechs Wochen erscheint ein Hinweis „Gespräch anbieten“ ⚑ Schulregel.</summary>
    public const int FehltageHinweisAb = 5;

    public async Task<Tageslagebild> BerechnenAsync(CancellationToken abbruch = default)
    {
        var tag = ausfuehrung.Heute;
        var schule = ausfuehrung.Schule;
        var jetzt = Schulzeit.Lokal(ausfuehrung.Jetzt);
        var rollen = await rechte.EigeneRollenAsync(abbruch);
        var leitung = rollen.Any(r => r.Rolle is Rolle.Schulleitung or Rolle.Sekretariat);
        var schulleitung = rollen.Any(r => r.Rolle == Rolle.Schulleitung);
        var eigeneKlassen = rollen.Where(r => r.Rolle == Rolle.Klassenleitung).SelectMany(r => r.Bereich).ToHashSet();

        var ich = ausfuehrung.PersonId is { } p ? await verzeichnis.KurzAsync(p, tag, abbruch) : null;
        var geschlecht = ausfuehrung.PersonId is { } q
            ? await db.Gueltig<Personenkern>(tag).Where(k => k.PersonId == q).Select(k => (Geschlecht?)k.Geschlecht).FirstOrDefaultAsync(abbruch)
            : null;
        var anrede = ich is null ? "" : geschlecht switch
        {
            Geschlecht.Weiblich => $", Frau {ich.Nachname}",
            Geschlecht.Maennlich => $", Herr {ich.Nachname}",
            _ => $", {ich.Vorname} {ich.Nachname}",
        };
        var gruss = (jetzt.Hour < 11 ? "Guten Morgen" : jetzt.Hour < 17 ? "Guten Tag" : "Guten Abend") + anrede;

        var schueler = await db.Gueltig<Zugehoerigkeit>(tag).Where(z => z.SchuleId == schule && z.Art == Zugehoerigkeitsart.Schueler).Select(z => z.PersonId).Distinct()
            .ToListAsync(abbruch);
        var klassen = await (from l in db.Q<Lerngruppe>().Where(l => l.SchuleId == schule && l.Art == Lerngruppenart.Klasse)
                             join a in db.Gueltig<Lerngruppenangaben>(tag) on l.Id equals a.LerngruppeId
                             join s in db.Q<Schuljahr>() on l.SchuljahrId equals s.Id
                             where s.Beginn <= tag && tag <= s.Ende
                             select l.Id).CountAsync(abbruch);
        var lehrkraefte = (await verzeichnis.KuerzelAsync(schule, tag, abbruch)).Count;
        var wochentag = Ganztag.GanztagDienst.Wochentag(tag);
        var ganztag = await db.Gueltig<Ganztagsbuchung>(tag).Where(b => b.Wochentag == wochentag && schueler.Contains(b.PersonId)).Select(b => b.PersonId).Distinct()
            .CountAsync(abbruch);
        var teile = new List<string> { $"{schueler.Count} Kinder" };
        if (klassen > 0)
        {
            teile.Add($"{klassen} Klassen");
        }

        if (lehrkraefte > 0)
        {
            teile.Add($"{lehrkraefte} Lehrkräfte");
        }

        if (ganztag > 0)
        {
            teile.Add($"Ganztag heute mit {ganztag} Kindern");
        }

        var unterzeile = $"{tag.ToString("dddd, d. MMMM yyyy", Kultur)} · {jetzt:H:mm} Uhr · {string.Join(", ", teile)}";

        var kennzahlen = leitung ? await KennzahlenAsync(tag, schueler, abbruch) : [];
        var imHaus = await ImHausAsync(tag, ganztag, leitung, abbruch);
        var kinder = schulleitung || eigeneKlassen.Count > 0 ? await KinderAsync(tag, schueler, schulleitung ? null : eigeneKlassen, abbruch) : [];
        var automatik = leitung ? await AutomatikAsync(tag, abbruch) : [];
        var stimmung = await wohlbefinden.SchuleAsync(abbruch);
        return new(gruss, unterzeile, kennzahlen, imHaus, kinder, schulleitung || eigeneKlassen.Count > 0, automatik, leitung, stimmung);
    }

    private static readonly CultureInfo Kultur = CultureInfo.GetCultureInfo("de-DE");

    private async Task<IReadOnlyList<Kennzahl>> KennzahlenAsync(DateOnly tag, List<Guid> schueler, CancellationToken abbruch)
    {
        var liste = new List<Kennzahl>();
        var schule = ausfuehrung.Schule;

        // Kinder heute erwartet: gemeldete Abwesenheiten für den ganzen Tag (ohne Gründe)
        var abwesend = await (from m in db.Q<Schuelerabwesenheit>().Where(m => m.SchuleId == schule)
                              join z in db.Gueltig<Schuelerabwesenheitszeitraum>(tag) on m.Id equals z.SchuelerabwesenheitId
                              select new { m.KindId, z.Art, z.AbStunde }).ToListAsync(abbruch);
        var ganzTag = abwesend.Where(a => schueler.Contains(a.KindId) && (a.AbStunde ?? 1) <= 1).ToList();
        var krank = ganzTag.Where(a => a.Art == Schuelerabwesenheitsart.Krank).Select(a => a.KindId).Distinct().Count();
        var fehlen = ganzTag.Select(a => a.KindId).Distinct().Count();
        var spaeter = abwesend.Count(a => schueler.Contains(a.KindId) && a.AbStunde > 1);
        var erlaeuterung = fehlen == 0 ? "keine Abwesenheit gemeldet" : $"{krank} krank gemeldet{(fehlen > krank ? $", {fehlen - krank} beurlaubt oder abwesend" : "")}";
        if (spaeter > 0)
        {
            erlaeuterung += $", {spaeter} gehen früher";
        }

        liste.Add(new($"{schueler.Count - fehlen} / {schueler.Count}", "Kinder heute erwartet", erlaeuterung, "gut", "krankmeldungen"));

        // Lehrkräfte fehlen, offene Vertretungsfälle
        var abwesenheiten = (await vertretung.AbwesenheitenAsync(tag, abbruch)).Where(a => a.PersonId is not null).ToList();
        var offen = (await vertretung.OffeneFaelleAsync(tag, abbruch)).Count;
        var personen = abwesenheiten.Select(a => a.PersonId).Distinct().Count();
        var vorgeschlagen = offen > 0 && await db.Q<Domain.Planung.Planungslauf>().AnyAsync(l => l.SchuleId == schule && l.Aufgabe == Domain.Planung.Planungsaufgabe.Vertretung
                                                                                                && l.Datum == tag && l.Status == Domain.Planung.Laufstatus.Gelaufen, abbruch);
        liste.Add(new(personen.ToString(Kultur), personen == 1 ? "Lehrkraft fehlt" : "Lehrkräfte fehlen",
            offen > 0 ? vorgeschlagen ? $"Vertretung für {offen} Stunde{(offen == 1 ? "" : "n")} vorgeschlagen" : $"{offen} Stunde{(offen == 1 ? "" : "n")} noch ohne Vertretung"
            : personen > 0 ? "alle Stunden geregelt" : "Kollegium vollständig",
            offen > 0 ? "warn" : "gut", "vertretung"));

        // Ausfall laut Tagesplan, mit Regel „kein Entfall bis Jahrgang n“
        var stunden = await plan.TagesplanAsync(schule, tag, abbruch);
        var entfall = stunden.Count(s => s.Entfaellt);
        string regel;
        try
        {
            var bis = (await regeln.WertAsync(schule, Regelschluessel.NieEntfallBisJahrgang, tag, abbruch)).AlsZahl;
            var verletzt = stunden.Count(s => s.Entfaellt && s.Jahrgang is { } j && j <= bis);
            regel = verletzt == 0 ? $"Regel „bis Jahrgang {bis} kein Ausfall“ erfüllt" : $"{verletzt} Ausfall trotz Regel „bis Jahrgang {bis} kein Ausfall“";
        }
        catch (InvalidOperationException)
        {
            regel = $"{stunden.Count} Stunden im Plan";
        }

        liste.Add(new(entfall.ToString(Kultur), entfall == 1 ? "Stunde fällt aus" : "Stunden fallen aus", stunden.Count == 0 ? "heute kein Unterricht" : regel,
            entfall == 0 ? "gut" : "warn", "tagesplan"));

        // Rücklauf des jüngsten Elternbriefs mit Rückmeldepflicht (letzte 21 Tage)
        var seit = ausfuehrung.Jetzt.AddDays(-21);
        var brief = await db.Q<Nachricht>().Where(n => n.SchuleId == schule && n.Versandzeitpunkt != null && n.Versandzeitpunkt >= seit
                                                      && n.Bestaetigungsregel != Bestaetigungsregel.Keine && !n.IstNachfrage)
            .OrderByDescending(n => n.Versandzeitpunkt).FirstOrDefaultAsync(abbruch);
        if (brief is not null)
        {
            var stand = await kommunikation.StandAsync(brief.Id, abbruch);
            var erfuellt = stand.Count(s => s.Stand is Bestaetigungsstand.Erfuellt or Bestaetigungsstand.NichtErforderlich);
            var fehlt = stand.Count - erfuellt;
            if (stand.Count > 0)
            {
                liste.Add(new($"{100 * erfuellt / stand.Count} %", $"Rücklauf „{brief.Titel}“",
                    fehlt == 0 ? "alle Rückmeldungen da" : $"{fehlt} Rückmeldung{(fehlt == 1 ? "" : "en")} fehlen noch", fehlt == 0 ? "gut" : "info", $"nachrichten/{brief.Id}"));
            }
        }

        return liste;
    }

    private async Task<IReadOnlyList<Hausereignis>> ImHausAsync(DateOnly tag, int ganztag, bool leitung, CancellationToken abbruch)
    {
        var schule = ausfuehrung.Schule;
        var liste = new List<(TimeOnly Sortierung, Hausereignis E)>();
        var lage = await db.Q<Notfalllage>().Where(l => l.SchuleId == schule && l.BeendetUm == null).FirstOrDefaultAsync(abbruch);
        if (lage is not null)
        {
            liste.Add((TimeOnly.MinValue, new(Schulzeit.Lokal(lage.Beginn).ToString("H:mm", Kultur), $"{(lage.Uebung ? "Übung" : "Lage")}: {lage.Art.Anzeigetext()}",
                lage.Uebung ? "Übung läuft" : "läuft", "warn", "notfall")));
        }

        var veranstaltungen = await db.Q<SchulischeVeranstaltung>().Where(v => v.SchuleId == schule && v.Von <= tag && tag <= v.Bis && v.GenehmigtDurchId != null)
            .ToListAsync(abbruch);
        var gruppen = veranstaltungen.Where(v => v.LerngruppeId != null).Select(v => v.LerngruppeId!.Value).ToList();
        var namen = await db.Gueltig<Lerngruppenangaben>(tag).Where(a => gruppen.Contains(a.LerngruppeId)).ToDictionaryAsync(a => a.LerngruppeId, a => a.Name, abbruch);
        foreach (var v in veranstaltungen)
        {
            var wer = v.LerngruppeId is { } g && namen.TryGetValue(g, out var n) ? $" ({n})" : "";
            liste.Add((new TimeOnly(0, 1), new("ganztägig", $"{v.Bezeichnung}{wer}", string.IsNullOrWhiteSpace(v.Ort) ? null : v.Ort, "info", "veranstaltungen")));
        }

        foreach (var s in await db.Q<Sprechtag>().Where(s => s.SchuleId == schule && s.Datum == tag).ToListAsync(abbruch))
        {
            liste.Add((s.Beginn, new(s.Beginn.ToString("H:mm", Kultur), "Elternsprechtag", $"bis {s.Ende:H:mm}", "info", "sprechtag")));
        }

        foreach (var w in await (from w in db.Q<Wahl>().Where(w => w.Datum == tag)
                                 join g in db.Q<Gremium>().Where(g => g.SchuleId == schule) on w.GremiumId equals g.Id
                                 select new { w, g.Art }).ToListAsync(abbruch))
        {
            liste.Add((new TimeOnly(0, 2), new("ganztägig", $"Wahl: {w.Art.Anzeigetext()}", null, "info", "gremien")));
        }

        // Raumbuchungen des Tages (Zweck, Raum, Beginn laut Zeitraster)
        var fenster = await plan.ZeitfensterAsync(schule, tag, abbruch);
        var buchungen = await (from b in db.Q<Domain.Organisation.Buchung>().Where(b => b.SchuleId == schule && b.Tag == tag && b.StorniertUm == null && b.RaumId != null)
                               join r in db.Gueltig<Raumangaben>(tag) on b.RaumId equals r.RaumId
                               select new { b.VonStunde, b.BisStunde, b.Zweck, r.Name }).ToListAsync(abbruch);
        foreach (var b in buchungen)
        {
            var beginn = fenster.TryGetValue(b.VonStunde, out var f) ? f.Beginn : new TimeOnly(7, 0).AddHours(b.VonStunde);
            liste.Add((beginn, new(beginn.ToString("H:mm", Kultur), b.Zweck, b.Name, "info", leitung ? "raeume" : null)));
        }

        if (ganztag > 0)
        {
            var aenderungen = await db.Q<Ganztagsausnahme>().CountAsync(a => a.Tag == tag && db.Gueltig<Zugehoerigkeit>(tag)
                .Any(z => z.PersonId == a.PersonId && z.SchuleId == schule && z.Art == Zugehoerigkeitsart.Schueler), abbruch);
            var ende = fenster.Count > 0 ? fenster.Values.Max(f => f.Ende) : new TimeOnly(11, 30);
            liste.Add((ende, new(ende.ToString("H:mm", Kultur), $"Ganztag · {ganztag} Kinder", aenderungen > 0 ? $"{aenderungen} Abholänderung{(aenderungen == 1 ? "" : "en")}" : null,
                aenderungen > 0 ? "warn" : "info", leitung ? "ganztag" : null)));
        }

        return liste.OrderBy(e => e.Sortierung).Select(e => e.E).ToList();
    }

    /// <summary>Kinder mit vielen gemeldeten Fehltagen in den letzten sechs Wochen (Schultage), ohne Gründe.</summary>
    private async Task<IReadOnlyList<Kindhinweis>> KinderAsync(DateOnly tag, List<Guid> schueler, IReadOnlySet<Guid>? nurKlassen, CancellationToken abbruch)
    {
        var liste = new List<Kindhinweis>();
        liste.AddRange(await FehltageAsync(tag, schueler, nurKlassen, abbruch));
        liste.AddRange(await FoerderungAsync(tag, schueler, nurKlassen, abbruch));
        return liste.Take(6).ToList();
    }

    /// <summary>
    /// Förderung (Modul 7): Überprüfung eines Förderplans in den nächsten 7 Tagen fällig, Förderziel in den letzten 14 Tagen erreicht – ohne Inhalte,
    /// nur Bereich und Datum.
    /// </summary>
    private async Task<IReadOnlyList<Kindhinweis>> FoerderungAsync(DateOnly tag, List<Guid> schueler, IReadOnlySet<Guid>? nurKlassen, CancellationToken abbruch)
    {
        var bis = tag.AddDays(7);
        var faellig = await (from p in db.Q<Domain.Foerderung.Foerderplan>().Where(p => p.SchuleId == ausfuehrung.Schule)
                             join s in db.Gueltig<Domain.Foerderung.Foerderplanstand>(tag) on p.Id equals s.FoerderplanId
                             where s.Evaluation >= tag && s.Evaluation <= bis
                             select new { p.PersonId, s.Evaluation }).ToListAsync(abbruch);
        var seit = tag.AddDays(-14);
        var erreicht = await (from p in db.Q<Domain.Foerderung.Foerderplan>().Where(p => p.SchuleId == ausfuehrung.Schule)
                              join z in db.Q<Domain.Foerderung.Foerderziel>() on p.Id equals z.FoerderplanId
                              join s in db.Gueltig<Domain.Foerderung.Foerderzielstand>(tag) on z.Id equals s.FoerderzielId
                              where s.Status == Domain.Foerderung.Zielstatus.Erreicht && s.GueltigVon >= seit
                              select new { p.PersonId, s.Bereich }).ToListAsync(abbruch);
        var kinder = faellig.Select(f => f.PersonId).Concat(erreicht.Select(e => e.PersonId)).Where(schueler.Contains).Distinct().ToList();
        if (kinder.Count == 0)
        {
            return [];
        }

        var klassen = await verzeichnis.KlassenAsync(kinder, tag, abbruch);
        var kurz = await verzeichnis.KurzAsync(kinder, tag, abbruch);
        bool Sichtbar(Guid k) => kinder.Contains(k) && (nurKlassen is null || (klassen.TryGetValue(k, out var kl) && nurKlassen.Contains(kl.Id)));
        string Name(Guid k) => $"{kurz[k].Vorname} {kurz[k].Nachname[..1]}.";
        return erreicht.Where(e => Sichtbar(e.PersonId)).DistinctBy(e => e.PersonId)
            .Select(e => new Kindhinweis(e.PersonId, Name(e.PersonId), klassen.GetValueOrDefault(e.PersonId).Name, $"{e.Bereich}: Förderziel erreicht", "Ziel erreicht",
                $"personen/{e.PersonId}", "gut"))
            .Concat(faellig.Where(f => Sichtbar(f.PersonId)).DistinctBy(f => f.PersonId)
                .Select(f => new Kindhinweis(f.PersonId, Name(f.PersonId), klassen.GetValueOrDefault(f.PersonId).Name,
                    f.Evaluation == tag ? "Förderplan heute zur Überprüfung" : $"Förderplan zur Überprüfung am {f.Evaluation:dd.MM.}", "Überprüfung planen",
                    $"personen/{f.PersonId}", "info")))
            .ToList();
    }

    private async Task<IReadOnlyList<Kindhinweis>> FehltageAsync(DateOnly tag, List<Guid> schueler, IReadOnlySet<Guid>? nurKlassen, CancellationToken abbruch)
    {
        var von = tag.AddDays(-42);
        var zeitraeume = await (from m in db.Q<Schuelerabwesenheit>().Where(m => m.SchuleId == ausfuehrung.Schule)
                                join z in db.Ueberschneidend<Schuelerabwesenheitszeitraum>(von, tag.AddDays(1)) on m.Id equals z.SchuelerabwesenheitId
                                select new { m.KindId, z.GueltigVon, z.GueltigBis }).ToListAsync(abbruch);
        var tage = zeitraeume.Where(z => schueler.Contains(z.KindId)).GroupBy(z => z.KindId).Select(g => (Kind: g.Key, Tage: g.SelectMany(z =>
        {
            var ende = z.GueltigBis is { } b && b <= tag ? b : tag.AddDays(1);
            var beginn = z.GueltigVon < von ? von : z.GueltigVon;
            return Enumerable.Range(0, Math.Max(0, ende.DayNumber - beginn.DayNumber)).Select(beginn.AddDays);
        }).Where(t => t.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)).Distinct().Count())).Where(x => x.Tage >= FehltageHinweisAb).ToList();
        if (tage.Count == 0)
        {
            return [];
        }

        var klassen = await verzeichnis.KlassenAsync(tage.Select(t => t.Kind).ToList(), tag, abbruch);
        var kurz = await verzeichnis.KurzAsync(tage.Select(t => t.Kind), tag, abbruch);
        return tage.Where(t => nurKlassen is null || (klassen.TryGetValue(t.Kind, out var k) && nurKlassen.Contains(k.Id)))
            .OrderByDescending(t => t.Tage)
            .Take(4)
            .Select(t => new Kindhinweis(t.Kind, $"{kurz[t.Kind].Vorname} {kurz[t.Kind].Nachname[..1]}.", klassen.GetValueOrDefault(t.Kind).Name,
                $"{t.Tage} Fehltage in 6 Wochen", "Gespräch anbieten", $"personen/{t.Kind}"))
            .ToList();
    }

    private async Task<IReadOnlyList<Automatikeintrag>> AutomatikAsync(DateOnly tag, CancellationToken abbruch)
    {
        var beginn = Schulzeit.AlsUtc(tag, TimeOnly.MinValue);
        var liste = await db.Q<Vorgang>().Where(v => v.SchuleId == ausfuehrung.Schule && v.KontoId == null && v.Regel != null && v.Regel != "System"
                                                   && v.Zeitpunkt >= beginn && v.MachtRueckgaengigId == null)
            .Select(v => new { v.Regel, v.Zeitpunkt, v.Art }).Take(1000).ToListAsync(abbruch);
        return liste.GroupBy(v => v.Regel!).Select(g => (Erster: g.Min(v => v.Zeitpunkt), g.Key, Anzahl: g.Count(), Arten: g.Select(v => v.Art).Distinct().ToList()))
            .OrderBy(g => g.Erster).Take(6)
            .Select(g => new Automatikeintrag(Schulzeit.Lokal(g.Erster).ToString("H:mm", Kultur), g.Key, g.Anzahl, Satz(g.Key, g.Anzahl, g.Arten))).ToList();
    }

    /// <summary>Lesbarer Satz zu einer Automatik-Regel: ein Vorgang → seine Art; mehrere gleiche → „3 × Art“; sonst Regel mit Anzahl.</summary>
    public static string Satz(string regel, int anzahl, IReadOnlyList<string> arten)
    {
        var art = arten.Count == 1 ? arten[0] : null;
        if (regel.StartsWith("Live-Trigger: ", StringComparison.Ordinal))
        {
            return $"Live-Trigger „{regel["Live-Trigger: ".Length..]}“: {anzahl}-mal neu gerechnet";
        }

        var kern = anzahl == 1 && art is not null ? art : art is not null ? $"{anzahl} × {art}" : $"{anzahl} Hinweise und Aufgaben angelegt";
        return regel.StartsWith("Ereignis ", StringComparison.Ordinal) || string.Equals(regel, art, StringComparison.OrdinalIgnoreCase)
            ? kern
            : $"{regel}: {kern}";
    }
}
