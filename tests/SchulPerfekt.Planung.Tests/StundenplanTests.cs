using SchulPerfekt.Planung;

namespace SchulPerfekt.Planung.Tests;

/// <summary>Stundenplaner (FA-306, FA-316 bis FA-319): Grundbedingungen, Regeln, Fairnesskennzahlen, Reproduzierbarkeit, Erklärung bei Unlösbarkeit.</summary>
public sealed class StundenplanTests
{
    private static readonly DayOfWeek[] Woche = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];

    private static Regelwerte R(string baustein, Haerte h, params (string, string)[] p) =>
        new(Guid.NewGuid(), baustein, h, Gewicht.Hoch, p.ToDictionary(x => x.Item1, x => x.Item2), "Test");

    /// <summary>Zwei Klassen, drei Lehrkräfte, Grundschul-Stundentafel im Kleinen (je 20 Stunden, 5 × 5 Raster), Sport im einzigen Hallenraum.</summary>
    private static (Stundenplanproblem P, Planperson Lor, Planperson Bra, Planperson Han, Planklasse A, Planklasse B) Schule(IReadOnlyList<Regelwerte>? regeln = null,
        int startwert = 4711)
    {
        var lor = new Planperson(Guid.NewGuid(), "LOR");
        var bra = new Planperson(Guid.NewGuid(), "BRA");
        var han = new Planperson(Guid.NewGuid(), "HAN");
        var a = new Planklasse(Guid.NewGuid(), "2a");
        var b = new Planklasse(Guid.NewGuid(), "2b");
        var halle = Guid.NewGuid();
        Planunterricht U(string fach, int std, Planperson l, Planklasse k, Guid? raum = null) => new(Guid.NewGuid(), $"{k.Name} {fach}", std, [l.Id], [k.Id], fach, 2, raum);
        var unterrichte = new List<Planunterricht>
        {
            U("D", 5, lor, a), U("M", 5, lor, a), U("SU", 3, han, a), U("SP", 3, han, a, halle), U("KU", 2, bra, a), U("MU", 2, bra, a),
            U("D", 5, bra, b), U("M", 5, bra, b), U("SU", 3, han, b), U("SP", 3, han, b, halle), U("KU", 2, lor, b), U("MU", 2, lor, b),
        };
        return (new Stundenplanproblem(unterrichte, [lor, bra, han], [a, b], Woche, 5, regeln ?? [], startwert, 20), lor, bra, han, a, b);
    }

    [Fact]
    public void Plan_erfuellt_Grundbedingungen_ohne_Luecken_und_der_Pruefer_bestaetigt()
    {
        var (p, _, _, _, a, b) = Schule();
        var e = Stundenplanloeser.Loesen(p);
        e.Loesbar.ShouldBeTrue();
        e.Lagen.Count.ShouldBe(40);
        Stundenplanpruefer.Pruefen(p, e.Lagen).ShouldBeEmpty();
        e.Klassen.Single(k => k.KlasseId == a.Id).Luecken.ShouldBe(0, "Grundschule: keine Lücken im Tag");
        e.Klassen.Single(k => k.KlasseId == b.Id).Luecken.ShouldBe(0);
        // höchstens eine Stunde je Fach und Tag ohne Doppelstunden-Regel
        e.Lagen.GroupBy(l => (l.UnterrichtId, l.Tag)).ShouldAllBe(g => g.Count() == 1);
    }

    [Fact]
    public void Harte_und_weiche_Regeln_wirken_und_die_Kennzahlen_zaehlen_Wuensche()
    {
        var (p0, lor, bra, han, _, _) = Schule();
        var regeln = new[]
        {
            R("FreierTag", Haerte.Hart, ("person", han.Id.ToString()), ("tage", "Fr")),
            R("NichtVerfuegbar", Haerte.Weich, ("person", bra.Id.ToString()), ("tage", "Mo"), ("von", "1"), ("bis", "2")),
            R("NichtInRandstunde", Haerte.Hart, ("fach", "M"), ("jahrgaenge", "2")),
            R("Doppelstunde", Haerte.Weich, ("fach", "KU"), ("anzahl", "1")),
            R("HoechstensSpringstunden", Haerte.Hart, ("person", lor.Id.ToString()), ("anzahl", "0")),
        };
        var p = p0 with { Regeln = regeln };
        var e = Stundenplanloeser.Loesen(p);
        e.Loesbar.ShouldBeTrue(string.Join("; ", e.Widerspruch));
        var unterricht = p.Unterrichte.ToDictionary(u => u.Id);
        e.Lagen.Where(l => unterricht[l.UnterrichtId].Lehrkraefte.Contains(han.Id)).ShouldAllBe(l => l.Tag != DayOfWeek.Friday);
        e.Lagen.Where(l => unterricht[l.UnterrichtId].Fach == "M").ShouldAllBe(l => l.Stunde != 1 && l.Stunde != 5);
        foreach (var ku in p.Unterrichte.Where(u => u.Fach == "KU"))
        {
            var stunden = e.Lagen.Where(l => l.UnterrichtId == ku.Id).GroupBy(l => l.Tag).ShouldHaveSingleItem("Kunst als Doppelstunde an einem Tag")
                .Select(l => l.Stunde).Order().ToList();
            (stunden[1] - stunden[0]).ShouldBe(1, "nebeneinander");
        }

        var l = e.Lehrkraefte.Single(k => k.PersonId == lor.Id);
        l.Springstunden.ShouldBe(0);
        var b = e.Lehrkraefte.Single(k => k.PersonId == bra.Id);
        b.Wuensche.ShouldBe(1);
        b.WuenscheErfuellt.ShouldBe(1, "der weiche Wunsch ist hier erfüllbar");
    }

    [Fact]
    public void Gleicher_Startwert_gleicher_Plan()
    {
        var (p, _, _, _, _, _) = Schule();
        var e1 = Stundenplanloeser.Loesen(p);
        var e2 = Stundenplanloeser.Loesen(p);
        e2.Lagen.ShouldBe(e1.Lagen);
    }

    [Fact]
    public void Unloesbar_erklaert_den_Widerspruch_und_schlaegt_Lockerungen_vor()
    {
        var (p0, _, _, han, _, _) = Schule();
        // Herr Han hat 12 Stunden, darf aber nur montags und dienstags (2 × 5 = 10 Zeitfenster)
        var p = p0 with
        {
            Regeln =
            [
                R("FreierTag", Haerte.Hart, ("person", han.Id.ToString()), ("tage", "Mi")),
                R("FreierTag", Haerte.Hart, ("person", han.Id.ToString()), ("tage", "Do")),
                R("FreierTag", Haerte.Hart, ("person", han.Id.ToString()), ("tage", "Fr")),
            ],
        };
        var e = Stundenplanloeser.Loesen(p);
        e.Loesbar.ShouldBeFalse();
        e.Widerspruch.ShouldContain(w => w.Contains("HAN", StringComparison.Ordinal));
        e.Lockerungen.ShouldContain(l => l.Contains("weichen Wunsch", StringComparison.Ordinal));
    }

    /// <summary>Wie <see cref="Schule"/>, aber Sport ohne festen Raum: zwei Sporthallen (eine schuleigen, eine nur zu Hallenzeiten) und ein Raum ohne Merkmal.</summary>
    private static (Stundenplanproblem P, Planraum Eigen, Planraum Stadt) MitHallen(IReadOnlyList<Regelwerte> regeln, IReadOnlySet<(DayOfWeek, int)>? stadtNutzbar = null,
        bool nurStadt = false)
    {
        var (p0, _, _, _, _, _) = Schule();
        var eigen = new Planraum(Guid.NewGuid(), "Turnhalle", ["Sporthalle"]);
        var stadt = new Planraum(Guid.NewGuid(), "Sporthalle Nord", ["Sporthalle"],
            stadtNutzbar ?? Woche.SelectMany(t => Enumerable.Range(1, 5).Select(s => (t, s)))
                .Where(x => x.t is DayOfWeek.Monday or DayOfWeek.Friday || x.t == DayOfWeek.Tuesday && x.s >= 3).ToHashSet(),
            "Mo; Di ab 3. Stunde; Fr");
        var unterrichte = p0.Unterrichte.Select(u => u.Fach == "SP" ? u with { Raum = null } : u).ToList();
        return (p0 with { Unterrichte = unterrichte, Regeln = regeln, Raeume = nurStadt ? [stadt] : [eigen, stadt],
            Faechergruppen = new Dictionary<string, IReadOnlyList<string>> { ["Hauptfächer"] = ["D", "M"] } }, eigen, stadt);
    }

    [Fact]
    public void Sport_nur_in_Sporthallen_zu_deren_Zeiten_und_immer_als_Doppelstunde()
    {
        var regeln = new[]
        {
            R("RaumMerkmal", Haerte.Hart, ("fach", "SP"), ("merkmal", "Sporthalle")),
            R("Doppelstunde", Haerte.Hart, ("fach", "SP"), ("anzahl", "alle")),
            R("NichtInStunden", Haerte.Hart, ("fach", "SP"), ("stunden", "1")),
        };
        var (p, eigen, stadt) = MitHallen(regeln);
        var e = Stundenplanloeser.Loesen(p);
        e.Loesbar.ShouldBeTrue(string.Join("; ", e.Widerspruch));
        Stundenplanpruefer.Pruefen(p, e.Lagen).ShouldBeEmpty();
        var sport = p.Unterrichte.Where(u => u.Fach == "SP").Select(u => u.Id).ToHashSet();
        foreach (var l in e.Lagen.Where(l => sport.Contains(l.UnterrichtId)))
        {
            l.Raum.ShouldNotBeNull();
            (l.Raum == eigen.Id || stadt.IstNutzbar(l.Tag, l.Stunde)).ShouldBeTrue("Hallenzeiten der städtischen Halle");
            l.Stunde.ShouldNotBe(1);
        }

        foreach (var u in sport)
        {
            e.Lagen.Where(l => l.UnterrichtId == u).GroupBy(l => l.Tag).Count(g => g.Count() == 2).ShouldBe(1, "3 Stunden = 1 Doppelstunde + 1 Einzelstunde");
        }

        e.Regeln.ShouldNotBeNull().ShouldAllBe(r => r.Verletzungen == 0);
        e.Raeume.ShouldNotBeNull().Single(r => r.RaumId == stadt.Id).Nutzbar.ShouldBe(13);
    }

    [Fact]
    public void Hallenzeiten_reichen_nicht_der_Planer_nennt_Hallenzeiten_und_Bedarf()
    {
        // nur die städtische Halle, nur montags: 5 Hallenstunden für 6 Stunden Sport
        var montags = Enumerable.Range(1, 5).Select(s => (DayOfWeek.Monday, s)).ToHashSet();
        var (p, _, _) = MitHallen([R("RaumMerkmal", Haerte.Hart, ("fach", "SP"), ("merkmal", "Sporthalle"))], montags, nurStadt: true);
        var e = Stundenplanloeser.Loesen(p);
        e.Loesbar.ShouldBeFalse();
        e.Widerspruch.ShouldContain(w => w.Contains("Sporthalle Nord nur nutzbar", StringComparison.Ordinal));
        e.Widerspruch.ShouldContain(w => w.Contains("6 Wochenstunden", StringComparison.Ordinal) && w.Contains("nur 5", StringComparison.Ordinal));
        e.Lockerungen.ShouldContain(l => l.Contains("Schulträger", StringComparison.Ordinal));
    }

    [Fact]
    public void Hauptfaecher_taeglich_und_nicht_direkt_nacheinander()
    {
        var regeln = new[]
        {
            R("FachTaeglich", Haerte.Hart, ("fach", "Hauptfächer")),
            R("NichtHintereinander", Haerte.Hart, ("fach", "Hauptfächer")),
            R("FachHoechstensJeTag", Haerte.Hart, ("fach", "Hauptfächer"), ("anzahl", "1")),
            R("NichtAnFolgetagen", Haerte.Weich, ("fach", "MU")),
        };
        var (p, _, _) = MitHallen([.. regeln, R("RaumMerkmal", Haerte.Hart, ("fach", "SP"), ("merkmal", "Sporthalle"))]);
        var e = Stundenplanloeser.Loesen(p);
        e.Loesbar.ShouldBeTrue(string.Join("; ", e.Widerspruch));
        Stundenplanpruefer.Pruefen(p, e.Lagen).ShouldBeEmpty();
        var u = p.Unterrichte.ToDictionary(x => x.Id);
        foreach (var k in p.Klassen)
        {
            var eigene = e.Lagen.Where(l => u[l.UnterrichtId].Klassen.Contains(k.Id)).ToList();
            foreach (var fach in new[] { "D", "M" })
            {
                eigene.Where(l => u[l.UnterrichtId].Fach == fach).Select(l => l.Tag).Distinct().Count().ShouldBe(5, $"{k.Name} {fach} jeden Tag");
            }

            bool Haupt(Planlage l) => u[l.UnterrichtId].Fach == "D" || u[l.UnterrichtId].Fach == "M";
            eigene.Count(a => Haupt(a) && eigene.Any(b => b.Tag == a.Tag && b.Stunde == a.Stunde + 1 && Haupt(b) && u[b.UnterrichtId].Fach != u[a.UnterrichtId].Fach))
                .ShouldBe(0, $"{k.Name}: Hauptfächer nicht direkt nacheinander");
        }

        // der Bericht zählt die weiche Regel wie der Prüfer
        var musik = e.Regeln.ShouldNotBeNull().Single(r => r.Text.StartsWith("MU", StringComparison.Ordinal));
        musik.Verletzungen.ShouldBe(Stundenplanregeln.Verletzungen(p, e.Lagen, regeln[3]));
    }

    [Fact]
    public void Neue_Bausteine_werden_geprueft()
    {
        var faecher = new HashSet<string> { "D", "M", "SP" };
        var gruppen = new HashSet<string> { "Hauptfächer" };
        Bausteinkatalog.Pruefen("FachTaeglich", new Dictionary<string, string> { ["fach"] = "Hauptfächer" }, faecher, 6, new HashSet<Guid>(), gruppen).Gueltig.ShouldBeTrue();
        Bausteinkatalog.Pruefen("FachTaeglich", new Dictionary<string, string> { ["fach"] = "D,M" }, faecher, 6, new HashSet<Guid>(), gruppen).Gueltig.ShouldBeTrue();
        Bausteinkatalog.Pruefen("FachTaeglich", new Dictionary<string, string> { ["fach"] = "XY" }, faecher, 6, new HashSet<Guid>(), gruppen).Gueltig.ShouldBeFalse();
        Bausteinkatalog.Pruefen("Doppelstunde", new Dictionary<string, string> { ["fach"] = "SP", ["anzahl"] = "alle" }, faecher, 6, new HashSet<Guid>()).Gueltig.ShouldBeTrue();
        Bausteinkatalog.Pruefen("NichtInStunden", new Dictionary<string, string> { ["fach"] = "SP", ["stunden"] = "1,7" }, faecher, 6, new HashSet<Guid>()).Gueltig.ShouldBeFalse();
        Bausteinkatalog.Pruefen("RaumMerkmal", new Dictionary<string, string> { ["fach"] = "SP", ["merkmal"] = "Sporthalle" }, faecher, 6, new HashSet<Guid>(), null,
            new HashSet<string> { "Sporthalle" }).Gueltig.ShouldBeTrue();
        Bausteinkatalog.Klartext("Doppelstunde", new Dictionary<string, string> { ["fach"] = "SP", ["anzahl"] = "alle" }, Haerte.Hart).ShouldBe("SP: immer als Doppelstunde");
    }
}
