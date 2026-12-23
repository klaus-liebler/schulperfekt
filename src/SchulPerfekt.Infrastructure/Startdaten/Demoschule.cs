using Bogus;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Foerderung;
using SchulPerfekt.Domain.Ganztag;
using SchulPerfekt.Domain.Leistung;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Mandanten;
using SchulPerfekt.Domain.Organisation;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Infrastructure.Persistenz;
using CorePerfect.Kalender;

namespace SchulPerfekt.Infrastructure.Startdaten;

/// <summary>Beschreibt eine erzeugte Demoschule (für Tests und Touren).</summary>
public sealed record Demoschuldaten(Guid SchuleId, Guid SchuljahrId, Guid PlanstandId, IReadOnlyDictionary<string, Guid> Konten, IReadOnlyDictionary<string, Guid> Klassen,
    IReadOnlyDictionary<string, Guid> Personen);

/// <summary>
/// Erfundene Demodaten (CLAUDE.md: Pilot NRW, fiktive „Grundschule am Lindenhof“ in Lindenbrück). Vierzügige Grundschule mit 16 Klassen,
/// Kollegium, Familien mit den Sonderfällen der Fachkonzepte (Wechselmodell, Abholverbot, Amtsvormundschaft, Patchwork, Geschwister an
/// fremder Schule, Lehrkraft als Mutter), Zeitraster, Unterrichtsverteilung und freigegebenem Stundenplan. Reproduzierbar (fester Startwert).
/// Dieselbe Erzeugung liefert mit einem Zug die „Übungsschule“ (FK-11).
/// </summary>
public sealed partial class Demoschule(PostgresDatenbank db, Landesprofil profil, TimeProvider zeit)
{
    private readonly Faker f = new("de") { Random = new Randomizer(4711) };
    private readonly Dictionary<string, Guid> konten = [];
    private readonly Dictionary<string, Guid> klassen = [];
    private readonly Dictionary<string, Guid> personen = [];
    private readonly Dictionary<string, Guid> faecher = [];
    private readonly Dictionary<string, Guid> merkmalarten = [];
    private Vorgang v = null!;
    private Guid schuleId;
    private DateOnly beginn;

    public static readonly DateOnly SchuljahrBeginn = new(2026, 8, 1);

    public async Task<Demoschuldaten> ErzeugenAsync(string name, string schulnummer, int zuege, Ausfuehrungskontext kontext, CancellationToken abbruch = default)
    {
        beginn = SchuljahrBeginn;
        v = new Vorgang { Art = "Startdaten (erfundene Demodaten)", Zeitpunkt = zeit.GetUtcNow().AddDays(-120), Kanal = Kanal.Import, Regel = "Startdaten", Kontext = kontext,
            Umkehrbarkeit = Umkehrbarkeit.NurKorrigierbar };
        var schule = new Schule { Schulnummer = schulnummer, Landesprofil = profil.Kuerzel, Schulform = "GS", Kontext = kontext };
        schuleId = schule.Id;
        v.SchuleId = schule.Id;
        db.AddRange(schule, v);
        db.Add(Erf(new Schulangaben
        {
            SchuleId = schule.Id, Name = name, Strasse = "Am Lindenhof 12", Postleitzahl = "59999", Ort = "Lindenbrück",
            Telefon = "02999 4711-0", Mail = "sekretariat@lindenhof.example", Schulleitung = "Rektorin Dr. Annette Brenner",
        }));
        var standort = new Standort { SchuleId = schule.Id, Name = "Hauptgebäude" };
        db.Add(standort);
        SchulregelnUndMerkmale();

        var schuljahr = new Schuljahr { SchuleId = schule.Id, Name = "2026/27", Beginn = beginn, Ende = new DateOnly(2027, 7, 31) };
        db.Add(schuljahr);
        db.Add(new Schuljahresabschnitt { SchuljahrId = schuljahr.Id, Name = "1. Halbjahr", Beginn = beginn, Ende = new DateOnly(2027, 1, 31) });
        db.Add(new Schuljahresabschnitt { SchuljahrId = schuljahr.Id, Name = "2. Halbjahr", Beginn = new DateOnly(2027, 2, 1), Ende = schuljahr.Ende });
        Kalender(schuljahr);
        var raster = Zeitraster();
        foreach (var fach in profil.Faecher)
        {
            var fa = new Fach { SchuleId = schule.Id };
            db.Add(fa);
            db.Add(Erf(new Fachangaben { FachId = fa.Id, Kuerzel = fach.Kuerzel, Name = fach.Name, Landesschluessel = fach.Landesschluessel }));
            faecher[fach.Kuerzel] = fa.Id;
        }

        // Kollegium
        var leitung = Beschaeftigte("Annette", "Brenner", "BRE", Beschaeftigungsart.Lehrkraft, 28, new DateOnly(1971, 5, 3), Geschlecht.Weiblich, "schulleitung");
        Rolle(leitung, Domain.Identitaet.Rolle.Schulleitung);
        var kl = new List<Guid>();
        var klNamen = new (string V, string N, string K, Geschlecht G)[]
        {
            ("Tobias", "Kranz", "KRA", Geschlecht.Maennlich), ("Selin", "Yilmaz", "YIL", Geschlecht.Weiblich), ("Miriam", "Hofmann", "HOF", Geschlecht.Weiblich),
            ("Jana", "Weber", "WEB", Geschlecht.Weiblich), ("Daniel", "Busch", "BUS", Geschlecht.Maennlich), ("Katrin", "Lorenz", "LOR", Geschlecht.Weiblich),
            ("Svenja", "Albers", "ALB", Geschlecht.Weiblich), ("Marco", "Stein", "STE", Geschlecht.Maennlich), ("Lea", "Fischer", "FIS", Geschlecht.Weiblich),
            ("Nadine", "Krüger", "KRÜ", Geschlecht.Weiblich), ("Ole", "Petersen", "PET", Geschlecht.Maennlich), ("Hanna", "Becker", "BEC", Geschlecht.Weiblich),
            ("Sabine", "Wolf", "WOL", Geschlecht.Weiblich), ("Ayşe", "Demir", "DEM", Geschlecht.Weiblich), ("Fabian", "Schulte", "SCU", Geschlecht.Maennlich),
            ("Carina", "Vogel", "VOG", Geschlecht.Weiblich),
        };
        for (var i = 0; i < zuege * 4; i++)
        {
            var n = klNamen[i];
            kl.Add(Beschaeftigte(n.V, n.N, n.K, Beschaeftigungsart.Lehrkraft, i % 5 == 4 ? 18 : 25.5m, new DateOnly(1975 + (i % 15), 1 + (i % 12), 1 + (i % 27)), n.G,
                i == 0 ? "konrektor" : $"lehrkraft-{n.K.ToLowerInvariant()}"));
        }

        Rolle(kl[0], Domain.Identitaet.Rolle.Vertretungsplanung);
        Rolle(kl[0], Domain.Identitaet.Rolle.Stundenplanung);
        var sport = new[] { Beschaeftigte("Jonas", "Brandt", "BRA", Beschaeftigungsart.Lehrkraft, 25.5m, new DateOnly(1985, 8, 9), Geschlecht.Maennlich, "lehrkraft-bra"),
            Beschaeftigte("Melanie", "Graf", "GRA", Beschaeftigungsart.Lehrkraft, 25.5m, new DateOnly(1980, 2, 14), Geschlecht.Weiblich, "lehrkraft-gra") };
        var musik = Beschaeftigte("Clara", "Neumann", "NEU", Beschaeftigungsart.Lehrkraft, 25.5m, new DateOnly(1988, 11, 2), Geschlecht.Weiblich, "lehrkraft-neu");
        var englisch = Beschaeftigte("Peter", "Hansen", "HAN", Beschaeftigungsart.Lehrkraft, 21m, new DateOnly(1979, 4, 21), Geschlecht.Maennlich, "lehrkraft-han");
        var religion = new[] { Beschaeftigte("Ruth", "Sommer", "SOM", Beschaeftigungsart.Lehrkraft, 25.5m, new DateOnly(1968, 6, 30), Geschlecht.Weiblich, "lehrkraft-som"),
            Beschaeftigte("Michael", "Engel", "ENG", Beschaeftigungsart.Lehrkraft, 14m, new DateOnly(1990, 1, 17), Geschlecht.Maennlich, "lehrkraft-eng") };
        // Frau Sommer ist Vertrauenslehrkraft: Beratungsteam für den anonymen Kummerkasten (Modul 24)
        Rolle(religion[0], Domain.Identitaet.Rolle.Beratungsteam);
        var sekretariat = Beschaeftigte("Birgit", "Hartmann", "HAR", Beschaeftigungsart.Verwaltung, 30, new DateOnly(1966, 9, 12), Geschlecht.Weiblich, "sekretariat");
        Rolle(sekretariat, Domain.Identitaet.Rolle.Sekretariat);
        var ogs = Beschaeftigte("Tanja", "Roth", "ROT", Beschaeftigungsart.Ganztag, 30, new DateOnly(1983, 3, 3), Geschlecht.Weiblich, "ogs");
        _ = ogs;
        var hausmeister = Beschaeftigte("Ralf", "Kuhn", "KUH", Beschaeftigungsart.Hausmeister, 39, new DateOnly(1964, 12, 1), Geschlecht.Maennlich, "hausmeister");
        _ = hausmeister;
        var it = Beschaeftigte("Leon", "Martens", "MAR", Beschaeftigungsart.Verwaltung, 10, new DateOnly(1992, 7, 7), Geschlecht.Maennlich, "systemverwaltung");
        Rolle(it, Domain.Identitaet.Rolle.Systemverwaltung);
        Rolle(it, Domain.Identitaet.Rolle.Datenschutzbeauftragte);
        // außerhalb der Schule (Modul 18/19): Schulverwaltungsamt der Stadt und Schulamt, nur mit ihren Rollen
        Extern("Doris", "Lehmann", new DateOnly(1971, 5, 19), Geschlecht.Weiblich, "traeger", Domain.Identitaet.Rolle.Schultraeger);
        Extern("Markus", "Feld", new DateOnly(1969, 10, 3), Geschlecht.Maennlich, "aufsicht", Domain.Identitaet.Rolle.Schulaufsicht);
        Extern("Nina", "Albers", new DateOnly(1994, 3, 8), Geschlecht.Weiblich, "schulbegleitung", null);

        foreach (var (lehrkraft, fach) in kl.SelectMany(k => new[] { (k, "D"), (k, "M"), (k, "SU"), (k, "KU") })
                     .Concat(sport.Select(s => (s, "SP"))).Append((musik, "MU")).Append((englisch, "E")).Concat(religion.Select(r => (r, "ER"))))
        {
            db.Add(Erf(new Lehrbefaehigung { PersonId = lehrkraft, FachId = faecher[fach], Art = Lehrbefaehigungsart.Fakultas }));
        }

        // Räume
        var raeume = new List<Guid>();
        for (var i = 1; i <= zuege * 4; i++)
        {
            raeume.Add(Raum($"R{100 + i}", Raumart.Klassenraum, 30, standort.Id));
        }

        var halle = Raum("Turnhalle", Raumart.Turnhalle, 60, standort.Id);
        // Sport findet in einer der drei Sporthallen statt: der schuleigenen Turnhalle und zwei städtischen Hallen, die die Schule laut
        // Hallenbelegungsplan nur zu bestimmten Zeiten nutzen darf (erfunden; FA-325)
        var nord = Raum("Sporthalle Nord", Raumart.Turnhalle, 60, standort.Id);
        var sued = Raum("Sporthalle Süd", Raumart.Turnhalle, 60, standort.Id);
        foreach (var h in new[] { halle, nord, sued })
        {
            db.Add(Erf(new Raummerkmal { RaumId = h, Merkmal = "Sporthalle" }));
        }

        const string hallenplan = "Hallenbelegungsplan der Stadt Lindenbrück 2026/27 (erfunden)";
        foreach (var (h, tag, von) in new[] { (nord, DayOfWeek.Monday, 8), (nord, DayOfWeek.Tuesday, 10), (nord, DayOfWeek.Friday, 8), (sued, DayOfWeek.Wednesday, 8),
                     (sued, DayOfWeek.Thursday, 8) })
        {
            db.Add(Erf(new Raumverfuegbarkeit { RaumId = h, Wochentag = tag, Beginn = new TimeOnly(von, 0), Ende = new TimeOnly(16, 0), Quelle = hallenplan }));
        }

        // Fächergruppe „Hauptfächer“ für Regeln des Stundenplankonzepts (FA-326)
        var hauptfaecher = new Faechergruppe { SchuleId = schule.Id };
        db.Add(hauptfaecher);
        db.Add(Erf(new Faechergruppenangaben { FaechergruppeId = hauptfaecher.Id, Name = "Hauptfächer" }));
        foreach (var f in new[] { "D", "M" })
        {
            db.Add(Erf(new Faechergruppenfach { FaechergruppeId = hauptfaecher.Id, FachId = faecher[f] }));
        }

        var musikraum = Raum("Musikraum", Raumart.Fachraum, 30, standort.Id);
        Raum("OGS-Raum", Raumart.Betreuung, 40, standort.Id);

        // Klassen mit Klassenleitung
        var zugbuchstaben = "abcd"[..zuege];
        var klassenliste = new List<(Guid Id, int Jahrgang, string Name, Guid Leitung, Guid Raum)>();
        var idx = 0;
        for (var jg = 1; jg <= 4; jg++)
        {
            foreach (var z in zugbuchstaben)
            {
                var lg = new Lerngruppe { SchuleId = schule.Id, SchuljahrId = schuljahr.Id, Art = Lerngruppenart.Klasse };
                db.Add(lg);
                var kname = $"{jg}{z}";
                db.Add(Erf(new Lerngruppenangaben { LerngruppeId = lg.Id, Name = kname, Jahrgang = jg, StandortId = standort.Id, KlassenraumId = raeume[idx] }));
                db.Add(Erf(new Klassenleitung { KlasseId = lg.Id, PersonId = kl[idx], Funktion = Klassenleitungsfunktion.Leitung }));
                if (kname == "1a")
                {
                    // Teamklassenleitung: Clara Neumann leitet die 1a gemeinsam mit der Klassenlehrerin
                    db.Add(Erf(new Klassenleitung { KlasseId = lg.Id, PersonId = musik, Funktion = Klassenleitungsfunktion.Leitung }));
                }
                klassen[kname] = lg.Id;
                klassenliste.Add((lg.Id, jg, kname, kl[idx], raeume[idx]));
                idx++;
            }
        }

        db.Add(Erf(new Rasterzuordnung { SchuleId = schule.Id, ZeitrasterId = raster }));

        // Kinder und Familien
        var schuelerJeKlasse = new Dictionary<Guid, List<Guid>>();
        foreach (var k in klassenliste)
        {
            schuelerJeKlasse[k.Id] = [];
            var anzahl = zuege == 1 ? 18 : 22 + f.Random.Int(0, 3);
            for (var i = 0; i < anzahl; i++)
            {
                schuelerJeKlasse[k.Id].Add(Familie(k.Id, k.Jahrgang, kontext));
            }
        }

        Sonderfaelle(klassenliste[0].Id, klassenliste[Math.Min(5, klassenliste.Count - 1)].Id, klassenliste[^1].Id, kl[1], schuelerJeKlasse);

        // Unterrichtsverteilung und Stundenplan (Planstand 1, freigegeben)
        var planstand = new Planstand { SchuleId = schule.Id, SchuljahrId = schuljahr.Id, Nummer = 1, GueltigAb = beginn, Status = Planstatus.Freigegeben,
            Herkunft = Planherkunft.Startdaten, ErstelltDurchId = v.Id, FreigegebenDurchId = v.Id };
        db.Add(planstand);
        var belegtLehrkraft = new HashSet<(Guid, DayOfWeek, int)>();
        var belegtKlasse = new HashSet<(Guid, DayOfWeek, int)>();
        var belegtRaum = new HashSet<(Guid, DayOfWeek, int)>();
        var tage = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };
        var sportIndex = 0;
        var religionIndex = 0;
        foreach (var k in klassenliste)
        {
            var tafel = profil.Stundentafeln.Where(t => t.Schulform == "GS" && t.Jahrgang == k.Jahrgang).ToList();
            var maxStunde = k.Jahrgang <= 2 ? 5 : 6;
            // Fachlehrkräfte zuerst (stärker eingeschränkt), dann Klassenleitung.
            foreach (var zeile in tafel.OrderBy(t => t.Fach is "SP" or "MU" or "E" or "ER" ? 0 : 1).ThenByDescending(t => t.Wochenstunden))
            {
                var lehrkraft = zeile.Fach switch
                {
                    "SP" => sport[sportIndex++ % sport.Length],
                    "MU" => musik,
                    "E" => englisch,
                    "ER" => religion[religionIndex++ % religion.Length],
                    _ => k.Leitung,
                };
                var u = new Unterricht { SchuleId = schule.Id, SchuljahrId = schuljahr.Id, FachId = faecher[zeile.Fach] };
                db.Add(u);
                db.Add(Erf(new Unterrichtsumfang { UnterrichtId = u.Id, Wochenstunden = zeile.Wochenstunden }));
                db.Add(Erf(new UnterrichtLerngruppe { UnterrichtId = u.Id, LerngruppeId = k.Id }));
                db.Add(Erf(new UnterrichtLehrkraft { UnterrichtId = u.Id, PersonId = lehrkraft }));
                var raum = zeile.Fach switch { "SP" => halle, "MU" => musikraum, _ => k.Raum };
                var gesetzt = 0;
                var startTag = f.Random.Int(0, 4);
                for (var versuch = 0; gesetzt < zeile.Wochenstunden && versuch < 5 * maxStunde * 2; versuch++)
                {
                    var tag = tage[(startTag + gesetzt + (versuch / maxStunde)) % 5];
                    // möglichst ein Fach je Tag nur einmal, Deutsch und Mathe vorne
                    var reihenfolge = zeile.Fach is "D" or "M" ? Enumerable.Range(1, maxStunde) : Enumerable.Range(1, maxStunde).Reverse();
                    var stunde = reihenfolge.FirstOrDefault(s => !belegtKlasse.Contains((k.Id, tag, s)) && !belegtLehrkraft.Contains((lehrkraft, tag, s))
                                                                 && (raum == k.Raum || !belegtRaum.Contains((raum, tag, s))));
                    if (stunde == 0)
                    {
                        continue;
                    }

                    belegtKlasse.Add((k.Id, tag, stunde));
                    belegtLehrkraft.Add((lehrkraft, tag, stunde));
                    belegtRaum.Add((raum, tag, stunde));
                    db.Add(new Planeintrag { PlanstandId = planstand.Id, UnterrichtId = u.Id, Wochentag = tag, Stunde = stunde, RaumId = raum, Wochenregel = Wochenregel.JedeWoche });
                    gesetzt++;
                }
            }
        }

        Einwilligungszwecke();
        if (kontext == Ausfuehrungskontext.Echtbetrieb)
        {
            Leistungen(schuljahr.Id, klassenliste, schuelerJeKlasse, faecher);
            Gebaeude(halle, musikraum, klassenliste.Select(k => k.Leitung).Distinct().ToList());
            Geraetebestand(klassenliste.Select(k => (k.Id, k.Jahrgang)).ToList(), schuelerJeKlasse);
        }

        await db.SaveChangesAsync(abbruch);
        return new Demoschuldaten(schule.Id, schuljahr.Id, planstand.Id, konten, klassen, personen);
    }

    /// <summary>
    /// Gerätebestand für die Massenaktionen (FA-1529 ff., erfunden): 120 Schultablets in fünf Koffern (je Jahrgang einer, einer für Vertretung) und
    /// 24 Leihgeräte bei Kindern der vierten Klassen (Abgänger zum Schuljahresende). Einige Geräte hatten länger keinen Kontakt.
    /// </summary>
    private void Geraetebestand(IReadOnlyList<(Guid Id, int Jahrgang)> klassen, Dictionary<Guid, List<Guid>> kinder)
    {
        var zufall = new Random(1527);
        var nummer = 1;
        Domain.Geraete.Geraet Neu(string modell, Domain.Geraete.Eigentumsmodell eigentum)
        {
            var inv = $"INV-{nummer++:D5}";
            var g = new Domain.Geraete.Geraet
            {
                SchuleId = schuleId, Bezeichnung = inv, Inventarnummer = inv, Seriennummer = $"R9{zufall.Next(10_000_000, 99_999_999)}", Modell = modell,
                Eigentumsmodell = eigentum, TokenPruefwert = Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)),
                LetzterKontakt = new DateTimeOffset(beginn.AddDays(90).ToDateTime(new TimeOnly(10, 0)), TimeSpan.Zero).AddDays(-zufall.Next(0, nummer % 9 == 0 ? 45 : 3)),
            };
            db.Add(g);
            return g;
        }

        foreach (var (name, jahrgang) in new[] { ("Koffer 1 – Jahrgang 1", 1), ("Koffer 2 – Jahrgang 2", 2), ("Koffer 3 – Jahrgang 3", 3), ("Koffer 4 – Jahrgang 4", 4),
                     ("Koffer 5 – Vertretung", 0) })
        {
            var koffer = new Domain.Geraete.Geraetepool { SchuleId = schuleId, Name = name };
            db.Add(koffer);
            for (var i = 0; i < 24; i++)
            {
                var g = Neu("Schultablet 10 Zoll (erfunden)", Domain.Geraete.Eigentumsmodell.Schulgeraet);
                db.Add(Erf(new Domain.Geraete.Geraetezuordnung { GeraetId = g.Id, GeraetepoolId = koffer.Id }));
            }
        }

        foreach (var k in klassen.Where(k => k.Jahrgang == 4))
        {
            foreach (var kind in kinder[k.Id].Take(6))
            {
                var g = Neu("Leihtablet 10 Zoll (erfunden)", Domain.Geraete.Eigentumsmodell.Leihgeraet);
                db.Add(Erf(new Domain.Geraete.Geraetezuordnung { GeraetId = g.Id, PersonId = kind }));
            }
        }
    }

    private T Erf<T>(T version, DateOnly? von = null, DateOnly? bis = null) where T : BitemporaleVersion => Zeitachse.Erfassen(version, von ?? beginn, bis, v);

    private void SchulregelnUndMerkmale()
    {
        foreach (var m in profil.Merkmalarten)
        {
            var vorhanden = db.ChangeTracker.Entries<Merkmalart>().Select(e => e.Entity).FirstOrDefault(x => x.Schluessel == m.Schluessel)
                            ?? db.Set<Merkmalart>().FirstOrDefault(x => x.Schluessel == m.Schluessel);
            if (vorhanden is null)
            {
                vorhanden = new Merkmalart
                {
                    Schluessel = m.Schluessel, Name = m.Name, Werttyp = Enum.Parse<Werttyp>(m.Werttyp), Herkunft = profil.Kuerzel, PflichtFuerSchueler = m.PflichtFuerSchueler,
                    Schutzstufe = Enum.Parse<Schutzstufe>(m.Schutzstufe),
                };
                db.Add(vorhanden);
                foreach (var a in m.Auswahl ?? [])
                {
                    db.Add(new Merkmalauswahl { MerkmalartId = vorhanden.Id, Schluessel = a, Text = a });
                }
            }

            merkmalarten[m.Schluessel] = vorhanden.Id;
        }
    }

    private void Kalender(Schuljahr sj)
    {
        var stand = new Kalenderstand { SchuljahrId = sj.Id, Nummer = 1, Status = Planstatus.Freigegeben, ErstelltDurchId = v.Id, FreigegebenDurchId = v.Id };
        db.Add(stand);
        // Derselbe Weg wie beim Import auf der Kalenderseite; die Datei ist nachgestellt und gilt nur für NRW ⚑ prüfen
        var ferien = profil.Bundesland == Bundesland.NordrheinWestfalen ? Schulkalender.Ferieneintraege(sj, Ferienkalender.Lesen(Ferienbeispiel()).Zeiten) : [];
        foreach (var e in ferien.Concat(Schulkalender.Feiertagseintraege(sj, profil.Bundesland)))
        {
            e.KalenderstandId = stand.Id;
            db.Add(e);
        }

        // Ergänzung der Schule: Die Datei beginnt erst mit den Herbstferien 2026 ⚑ prüfen
        db.Add(new Kalendereintrag { KalenderstandId = stand.Id, Von = sj.Beginn, Bis = new DateOnly(2026, 9, 1), Art = Kalendertagart.Ferien, Bezeichnung = "Sommerferien 2026 ⚑ prüfen", Herkunft = Kalenderherkunft.Schule });
        db.Add(new Kalendereintrag { KalenderstandId = stand.Id, Von = new DateOnly(2027, 2, 15), Bis = new DateOnly(2027, 2, 16), Art = Kalendertagart.BeweglicherFerientag, Bezeichnung = "Karneval (beweglicher Ferientag)", Herkunft = Kalenderherkunft.Schule });
        db.Add(new Kalendereintrag { KalenderstandId = stand.Id, Von = new DateOnly(2027, 5, 7), Bis = new DateOnly(2027, 5, 7), Art = Kalendertagart.BeweglicherFerientag, Bezeichnung = "Brückentag nach Christi Himmelfahrt", Herkunft = Kalenderherkunft.Schule });
        db.Add(new Kalendereintrag { KalenderstandId = stand.Id, Von = new DateOnly(2026, 11, 18), Bis = new DateOnly(2026, 11, 18), Art = Kalendertagart.PaedagogischerTag, Bezeichnung = "Pädagogischer Tag", Herkunft = Kalenderherkunft.Schule });
        db.Add(new Kalendereintrag { KalenderstandId = stand.Id, Von = new DateOnly(2027, 1, 29), Bis = new DateOnly(2027, 1, 29), Art = Kalendertagart.Termin, Bezeichnung = "Zeugnisausgabe (Halbjahr)", Herkunft = Kalenderherkunft.Schule });
    }

    /// <summary>Nachgestellte Kalenderdatei mit den Ferien NRW 2026/27 (kein amtliches Dokument).</summary>
    internal static byte[] Ferienbeispiel()
    {
        using var quelle = typeof(Demoschule).Assembly.GetManifestResourceStream("SchulPerfekt.Startdaten.ferien-nrw-2026-2027-nachgestellt.ics")!;
        using var ms = new MemoryStream();
        quelle.CopyTo(ms);
        return ms.ToArray();
    }

    private Guid Zeitraster()
    {
        var r = new Domain.Stundenplan.Zeitraster { SchuleId = schuleId, Name = "Grundschule (Schule von acht bis eins)" };
        db.Add(r);
        var fenster = new (int Nr, string Von, string Bis, Zeitfensterart Art)[]
        {
            (1, "08:00", "08:45", Zeitfensterart.Stunde), (2, "08:50", "09:35", Zeitfensterart.Stunde), (1, "09:35", "09:55", Zeitfensterart.Pause),
            (3, "09:55", "10:40", Zeitfensterart.Stunde), (4, "10:45", "11:30", Zeitfensterart.Stunde), (2, "11:30", "11:45", Zeitfensterart.Pause),
            (5, "11:45", "12:30", Zeitfensterart.Stunde), (6, "12:35", "13:20", Zeitfensterart.Stunde), (1, "13:20", "16:00", Zeitfensterart.Betreuung),
        };
        foreach (var z in fenster)
        {
            db.Add(Erf(new Zeitfenster { ZeitrasterId = r.Id, Nummer = z.Nr, Beginn = TimeOnly.Parse(z.Von, System.Globalization.CultureInfo.InvariantCulture),
                Ende = TimeOnly.Parse(z.Bis, System.Globalization.CultureInfo.InvariantCulture), Art = z.Art }));
        }

        return r.Id;
    }

    private Guid Raum(string name, Raumart art, int plaetze, Guid standort)
    {
        var r = new Domain.Stundenplan.Raum { SchuleId = schuleId };
        db.Add(r);
        db.Add(Erf(new Raumangaben { RaumId = r.Id, Name = name, Art = art, Plaetze = plaetze, StandortId = standort, Barrierefrei = art != Raumart.Fachraum }));
        if (art == Raumart.Fachraum)
        {
            db.Add(Erf(new Raummerkmal { RaumId = r.Id, Merkmal = "Musik" }));
        }

        return r.Id;
    }

    private Guid Person(string vorname, string nachname, DateOnly geburt, Geschlecht g, string? schluessel = null)
    {
        var p = new Domain.Personen.Person();
        db.Add(p);
        db.Add(Erf(new Personenname { PersonId = p.Id, Vorname = vorname, Nachname = nachname }, geburt));
        db.Add(Erf(new Personenkern { PersonId = p.Id, Geburtsdatum = geburt, Geschlecht = g, Geburtsort = "Lindenbrück" }, geburt));
        if (schluessel is not null)
        {
            personen[schluessel] = p.Id;
        }

        return p.Id;
    }

    private Guid Beschaeftigte(string vorname, string nachname, string kuerzel, Beschaeftigungsart art, decimal stunden, DateOnly geburt, Geschlecht g, string kontoSchluessel)
    {
        var p = Person(vorname, nachname, geburt, g, kontoSchluessel);
        db.Add(Erf(new Zugehoerigkeit { PersonId = p, SchuleId = schuleId, Art = Zugehoerigkeitsart.Beschaeftigt }, beginn.AddYears(-3)));
        db.Add(Erf(new Beschaeftigung { PersonId = p, SchuleId = schuleId, Art = art, Kuerzel = kuerzel, Wochenstunden = stunden, Teilzeit = stunden < 25 }, beginn.AddYears(-3)));
        db.Add(Erf(new Kontaktweg { PersonId = p, Art = Kontaktart.Mail, Wert = $"{KontoName(vorname, nachname)}@lindenhof.example", Verwendung = Kontaktverwendung.Zustellung }));
        Konto(p, vorname, nachname, Kontoart.Beschaeftigte, kontoSchluessel);
        return p;
    }

    private void Extern(string vorname, string nachname, DateOnly geburt, Geschlecht g, string schluessel, Domain.Identitaet.Rolle? rolle)
    {
        var p = Person(vorname, nachname, geburt, g, schluessel);
        db.Add(Erf(new Zugehoerigkeit { PersonId = p, SchuleId = schuleId, Art = Zugehoerigkeitsart.Extern }, beginn.AddYears(-3)));
        Konto(p, vorname, nachname, Kontoart.Gast, schluessel);
        if (rolle is { } r)
        {
            Rolle(p, r);
        }
    }

    private static string KontoName(string vorname, string nachname) => Application.Identitaet.KontoDienst.Benutzername(vorname, nachname);

    private void Konto(Guid person, string vorname, string nachname, Kontoart art, string schluessel)
    {
        var basis = KontoName(vorname, nachname);
        var name = basis;
        for (var i = 2; db.ChangeTracker.Entries<Domain.Identitaet.Konto>().Any(e => e.Entity.Benutzername == name) || db.Set<Domain.Identitaet.Konto>().Any(k => k.Benutzername == name); i++)
        {
            name = basis + i;
        }

        var k = new Domain.Identitaet.Konto { PersonId = person, Art = art, Benutzername = name };
        db.Add(k);
        db.Add(Erf(new KontoStatusVersion { KontoId = k.Id, Status = Kontostatus.Aktiv }));
        konten[schluessel] = k.Id;
    }

    /// <summary>
    /// Leistungsdaten des ersten Halbjahres (Modul 6/7, ohne Zufallszahlen, damit die übrigen Demodaten gleich bleiben): je Klasse 3 und 4 in
    /// Deutsch und Mathematik zwei Klassenarbeiten und ein Test mit Noten; in der 2b ein Kompetenzraster für Deutsch, Mathematik und das
    /// Arbeits- und Sozialverhalten; ein Förderplan in der 2b.
    /// </summary>
    private void Leistungen(Guid schuljahr, List<(Guid Id, int Jahrgang, string Name, Guid Leitung, Guid Raum)> klassen, Dictionary<Guid, List<Guid>> schueler,
        Dictionary<string, Guid> faecher)
    {
        static int Wert(Guid kind, int salz) => (kind.ToByteArray()[15 - (salz % 8)] + salz * 7) % 100;
        foreach (var k in klassen.Where(k => k.Jahrgang >= 3))
        {
            foreach (var (fach, termine) in new[] { ("D", new[] { new DateOnly(2026, 9, 16), new DateOnly(2026, 11, 11) }), ("M", new[] { new DateOnly(2026, 9, 23), new DateOnly(2026, 11, 18) }) })
            {
                var nachweise = termine.Select((d, i) => new Leistungsnachweis { SchuleId = schuleId, LerngruppeId = k.Id, FachId = faecher[fach], Datum = d,
                        Art = Leistungsnachweisart.Klassenarbeit, Titel = $"{i + 1}. Klassenarbeit", Gewicht = 2, VorgangId = v.Id })
                    .Append(new Leistungsnachweis { SchuleId = schuleId, LerngruppeId = k.Id, FachId = faecher[fach], Datum = termine[0].AddDays(21),
                        Art = Leistungsnachweisart.Test, Titel = fach == "D" ? "Lernwörter" : "Einmaleins", Gewicht = 1, VorgangId = v.Id }).ToList();
                foreach (var (n, i) in nachweise.Select((n, i) => (n, i)))
                {
                    db.Add(n);
                    foreach (var kind in schueler[k.Id])
                    {
                        var w = Wert(kind, i + (fach == "M" ? 3 : 0));
                        var note = w < 15 ? 1 : w < 45 ? 2 : w < 75 ? 3 : w < 92 ? 4 : 5;
                        db.Add(Erf(new Bewertung { LeistungsnachweisId = n.Id, PersonId = kind, Note = note, Tendenz = w % 3 - 1 }, n.Datum));
                    }
                }
            }
        }

        var klasse2b = klassen.First(k => k.Name == "2b");
        var stufen = Enum.GetValues<Kompetenzstufe>();
        var bereiche = new (string? Fach, string[] Bereiche)[]
        {
            ("D", profil.Kompetenzbereiche.First(b => b.Fach == "D").Bereiche.ToArray()),
            ("M", profil.Kompetenzbereiche.First(b => b.Fach == "M").Bereiche.ToArray()),
            (null, ["Arbeitsverhalten", "Sozialverhalten"]),
        };
        var kinder2b = schueler[klasse2b.Id].Append(personen["mia"]).Distinct().ToList();
        foreach (var kind in kinder2b)
        {
            foreach (var (fach, liste) in bereiche)
            {
                foreach (var (bereich, i) in liste.Select((b, i) => (b, i)))
                {
                    var w = Wert(kind, i + (fach?.Length ?? 5));
                    db.Add(Erf(new Kompetenzeinschaetzung
                    {
                        PersonId = kind, SchuljahrId = schuljahr, Halbjahr = 1, FachId = fach is null ? null : faecher[fach], Bereich = bereich,
                        Stufe = stufen[w < 10 ? 0 : w < 35 ? 1 : w < 75 ? 2 : 3],
                    }, new DateOnly(2026, 11, 2)));
                }
            }
        }

        // Förderplan: Lese-Rechtschreib-Schwierigkeiten (erfunden)
        var foerderkind = schueler[klasse2b.Id][3];
        var plan = new Foerderplan { SchuleId = schuleId, PersonId = foerderkind };
        db.Add(plan);
        db.Add(Erf(new Foerderplanstand
        {
            FoerderplanId = plan.Id, Anlass = "Lese-Rechtschreib-Schwierigkeiten",
            Ausgangslage = "Erzählt sehr lebendig und hat einen großen Wortschatz. Beim Lesen werden Silben oft ausgelassen, lauttreues Schreiben gelingt teilweise.",
            Evaluation = new DateOnly(2027, 1, 29),
        }, new DateOnly(2026, 10, 5)));
        foreach (var (bereich, ziel, massnahme) in new[]
                 {
                     ("Lesen", "liest kurze Texte mit bekannten Wörtern silbenweise und ohne Auslassungen", "täglich 10 Minuten Lesetraining mit Silbenbögen; Lesepatin donnerstags"),
                     ("Schreiben", "schreibt lauttreue Wörter mit bis zu zwei Silben richtig", "Anlauttabelle am Platz, Wörterkiste, wöchentliche Kurzdiktate mit Selbstkontrolle"),
                 })
        {
            var z = new Foerderziel { FoerderplanId = plan.Id };
            db.Add(z);
            db.Add(Erf(new Foerderzielstand { FoerderzielId = z.Id, Bereich = bereich, Ziel = ziel, Massnahmen = massnahme, VerantwortlichId = klasse2b.Leitung, Status = Zielstatus.InArbeit },
                new DateOnly(2026, 10, 5)));
        }
    }

    /// <summary>Gebäude und Ausstattung (Modul 10/11): Anlagen mit Prüffristen, Schlüssel der Klassenleitungen, ein Tablet-Koffer.</summary>
    private void Gebaeude(Guid halle, Guid musikraum, IReadOnlyList<Guid> lehrkraefte)
    {
        var anlagen = new (string Name, Anlagenart Art, Guid? Raum, string Pruefart, int Monate, DateOnly? Zuletzt)[]
        {
            ("Feuerlöscher Flur EG", Anlagenart.Feuerloescher, null, "Feuerlöscherprüfung", 24, new DateOnly(2025, 1, 15)),
            ("Klettergerüst Schulhof", Anlagenart.Spielgeraet, null, "Spielplatzprüfung (DIN EN 1176 ⚑)", 12, new DateOnly(2025, 12, 1)),
            ("Sprossenwand und Barren", Anlagenart.Spielgeraet, halle, "Sportgeräteprüfung", 12, new DateOnly(2025, 9, 20)),
            ("E-Piano Musikraum", Anlagenart.Elektrogeraet, musikraum, "Elektroprüfung (DGUV V3 ⚑)", 24, null),
        };
        foreach (var a in anlagen)
        {
            var anlage = new Anlage { SchuleId = schuleId, Bezeichnung = a.Name, Art = a.Art, RaumId = a.Raum };
            db.Add(anlage);
            db.Add(Erf(new Pruefpflicht { AnlageId = anlage.Id, Pruefart = a.Pruefart, IntervallMonate = a.Monate }));
            if (a.Zuletzt is { } z)
            {
                db.Add(new Pruefung { AnlageId = anlage.Id, Pruefart = a.Pruefart, Datum = z, Bestanden = true, Nachweis = "Prüffirma Lindenbrück (erfunden)", VorgangId = v.Id });
            }
        }

        for (var i = 0; i < lehrkraefte.Count; i++)
        {
            var s = new Schluessel { SchuleId = schuleId, Nummer = $"GS-{i + 1:D2}", Schliessbereich = "Klassentrakt und Lehrerzimmer" };
            db.Add(s);
            db.Add(new Schluesselausgabe { SchluesselId = s.Id, PersonId = lehrkraefte[i], Ausgabe = new DateTimeOffset(2026, 8, 10, 7, 0, 0, TimeSpan.Zero), VorgangId = v.Id });
        }

        db.Add(new Ressource { SchuleId = schuleId, Bezeichnung = "Tablet-Koffer 1 (16 Tablets)" });
        db.Add(new Ressource { SchuleId = schuleId, Bezeichnung = "Dokumentenkamera mobil" });
    }

    /// <summary>Wochenbuchung im Offenen Ganztag (FA-510): montags bis donnerstags bis 16 Uhr, freitags bis 14 Uhr.</summary>
    private void Ganztag(Guid kind, bool alleinNachHause)
    {
        for (var tag = 1; tag <= 5; tag++)
        {
            db.Add(Erf(new Ganztagsbuchung
            {
                PersonId = kind, Wochentag = tag, Ende = tag == 5 ? new TimeOnly(14, 0) : new TimeOnly(16, 0), Heimweg = alleinNachHause ? Heimweg.Allein : Heimweg.Abholung,
            }));
        }
    }

    private void Rolle(Guid person, Domain.Identitaet.Rolle rolle) =>
        db.Add(Erf(new Rollenvergabe { PersonId = person, SchuleId = schuleId, Rolle = rolle, Bereichsart = Bereichsart.Schule, BereichId = schuleId }));

    /// <summary>Kind mit Familie (meist zwei Sorgeberechtigte, gemeinsamer Haushalt), Zugehörigkeit und Klasse.</summary>
    private Guid Familie(Guid klasse, int jahrgang, Ausfuehrungskontext kontext)
    {
        var geschlecht = f.Random.Bool() ? Geschlecht.Weiblich : Geschlecht.Maennlich;
        var nachname = f.Name.LastName();
        var geburt = new DateOnly(2026 - 6 - jahrgang + 1, 1, 1).AddDays(f.Random.Int(-180, 240));
        var kind = Person(f.Name.FirstName(geschlecht == Geschlecht.Weiblich ? Bogus.DataSets.Name.Gender.Female : Bogus.DataSets.Name.Gender.Male), nachname, geburt, geschlecht);
        db.Add(Erf(new Zugehoerigkeit { PersonId = kind, SchuleId = schuleId, Art = Zugehoerigkeitsart.Schueler }, beginn.AddYears(-(jahrgang - 1))));
        db.Add(Erf(new Lerngruppenmitgliedschaft { LerngruppeId = klasse, PersonId = kind, Anlass = jahrgang == 1 ? Mitgliedschaftsanlass.Aufnahme : Mitgliedschaftsanlass.Versetzung }));
        db.Add(Erf(new Merkmal { PersonId = kind, MerkmalartId = merkmalarten["staatsangehoerigkeit"], Wert = f.Random.WeightedRandom(["deutsch", "türkisch", "ukrainisch", "polnisch", "syrisch"], [0.8f, 0.07f, 0.05f, 0.04f, 0.04f]) }));
        if (f.Random.Double() < 0.95)
        {
            db.Add(Erf(new Merkmal { PersonId = kind, MerkmalartId = merkmalarten["masernschutz"], Wert = "ja", Nachweis = "Impfpass vorgelegt" }));
        }

        db.Add(Erf(new Merkmal { PersonId = kind, MerkmalartId = merkmalarten["religionsunterricht"], Wert = f.Random.ArrayElement(["ER", "KR", "PP"]) }));
        if (f.Random.Double() < 0.45)
        {
            db.Add(Erf(new Merkmal { PersonId = kind, MerkmalartId = merkmalarten["ganztag"], Wert = "ja" }));
            Ganztag(kind, alleinNachHause: kind.ToByteArray()[15] % 6 == 0); // ohne Zufallszahl, damit die übrigen Demodaten gleich bleiben
        }

        if (f.Random.Double() < 0.8)
        {
            db.Add(Erf(new Merkmal { PersonId = kind, MerkmalartId = merkmalarten["fotoeinwilligung"], Wert = "ja" }));
        }

        var haushalt = new Haushalt { Bezeichnung = $"Familie {nachname}" };
        db.Add(haushalt);
        db.Add(Erf(new Anschrift { HaushaltId = haushalt.Id, Strasse = $"{f.Address.StreetName()} {f.Random.Int(1, 80)}", Postleitzahl = "59999", Ort = "Lindenbrück" }, geburt));
        db.Add(Erf(new Haushaltsmitgliedschaft { HaushaltId = haushalt.Id, PersonId = kind, Rolle = Haushaltsrolle.Kind }, geburt));
        var anzahlEltern = f.Random.Double() < 0.85 ? 2 : 1;
        for (var e = 0; e < anzahlEltern; e++)
        {
            var g = e == 0 ? Geschlecht.Weiblich : Geschlecht.Maennlich;
            var vorname = f.Name.FirstName(g == Geschlecht.Weiblich ? Bogus.DataSets.Name.Gender.Female : Bogus.DataSets.Name.Gender.Male);
            var elternteil = Person(vorname, nachname, geburt.AddYears(-f.Random.Int(26, 42)), g);
            db.Add(Erf(new Haushaltsmitgliedschaft { HaushaltId = haushalt.Id, PersonId = elternteil, Rolle = Haushaltsrolle.Erwachsen }, geburt));
            var sb = new Sorgebeziehung { KindId = kind, PersonId = elternteil };
            db.Add(sb);
            db.Add(Erf(new Sorgebeziehungsversion { SorgebeziehungId = sb.Id, Art = anzahlEltern == 1 ? Sorgeart.AlleinigesSorgerecht : Sorgeart.GemeinsamesSorgerecht }, geburt));
            db.Add(Erf(new Kontaktweg { PersonId = elternteil, Art = Kontaktart.TelefonMobil, Wert = $"0170 {f.Random.Int(1000000, 9999999)}", Verwendung = Kontaktverwendung.Notfall }));
            if (f.Random.Double() < 0.9)
            {
                db.Add(Erf(new Kontaktweg { PersonId = elternteil, Art = Kontaktart.Mail, Wert = $"{KontoName(vorname, nachname)}.{f.Random.Int(1, 99)}@post.example", Verwendung = Kontaktverwendung.Zustellung }));
            }

            // Etwa drei Viertel der Familien nutzen das Elternportal; die anderen bekommen Papier (FK-08).
            if (f.Random.Double() < 0.75 || kontext == Ausfuehrungskontext.Uebung)
            {
                Konto(elternteil, vorname, nachname, Kontoart.Eltern, $"eltern-{kind:N}-{e}");
            }
        }

        return kind;
    }

    /// <summary>Sonderfälle aus FK-01, FK-02, FK-08 (alle erfunden).</summary>
    private void Sonderfaelle(Guid klasse1a, Guid klasse2b, Guid letzteKlasse, Guid lehrkraftYilmaz, Dictionary<Guid, List<Guid>> schueler)
    {
        // Wechselmodell: Mia lebt je zur Hälfte bei Mutter (Bergweg) und Vater (Lindenstraße), gemeinsames Sorgerecht.
        var mia = Person("Mia", "Berger", new DateOnly(2019, 4, 12), Geschlecht.Weiblich, "mia");
        db.Add(Erf(new Zugehoerigkeit { PersonId = mia, SchuleId = schuleId, Art = Zugehoerigkeitsart.Schueler }));
        db.Add(Erf(new Lerngruppenmitgliedschaft { LerngruppeId = klasse2b, PersonId = mia, Anlass = Mitgliedschaftsanlass.Versetzung }));
        var mutterMia = Person("Julia", "Berger", new DateOnly(1988, 2, 2), Geschlecht.Weiblich, "mutter-mia");
        var vaterMia = Person("Stefan", "Krause", new DateOnly(1985, 9, 30), Geschlecht.Maennlich, "vater-mia");
        Konto(mutterMia, "Julia", "Berger", Kontoart.Eltern, "mutter-mia");
        Konto(vaterMia, "Stefan", "Krause", Kontoart.Eltern, "vater-mia");
        var h1 = new Haushalt { Bezeichnung = "Berger, Bergweg" };
        var h2 = new Haushalt { Bezeichnung = "Krause, Lindenstraße" };
        db.AddRange(h1, h2);
        db.Add(Erf(new Anschrift { HaushaltId = h1.Id, Strasse = "Bergweg 4", Postleitzahl = "59999", Ort = "Lindenbrück" }));
        db.Add(Erf(new Anschrift { HaushaltId = h2.Id, Strasse = "Lindenstraße 17", Postleitzahl = "59999", Ort = "Lindenbrück" }));
        db.Add(Erf(new Haushaltsmitgliedschaft { HaushaltId = h1.Id, PersonId = mia, Rolle = Haushaltsrolle.Kind, Hauptwohnung = true }));
        db.Add(Erf(new Haushaltsmitgliedschaft { HaushaltId = h2.Id, PersonId = mia, Rolle = Haushaltsrolle.Kind, Hauptwohnung = false }));
        db.Add(Erf(new Haushaltsmitgliedschaft { HaushaltId = h1.Id, PersonId = mutterMia, Rolle = Haushaltsrolle.Erwachsen }));
        db.Add(Erf(new Haushaltsmitgliedschaft { HaushaltId = h2.Id, PersonId = vaterMia, Rolle = Haushaltsrolle.Erwachsen }));

        // Rhythmus: wochenweise im Wechsel, Wechsel montags (Woche 1 bei der Mutter); Weihnachten beim Vater (Ausnahme)
        db.Add(Erf(new Wechselrhythmus { KindId = mia, Bezugstag = new DateOnly(2026, 8, 3), Zyklustage = 14 }));
        db.Add(Erf(new Wechselabschnitt { KindId = mia, Zyklustag = 0, HaushaltId = h1.Id }));
        db.Add(Erf(new Wechselabschnitt { KindId = mia, Zyklustag = 7, HaushaltId = h2.Id }));
        db.Add(Zeitachse.Erfassen(new Wechselausnahme { KindId = mia, HaushaltId = h2.Id, Grund = "Weihnachten beim Vater" }, new DateOnly(2026, 12, 24),
            new DateOnly(2026, 12, 28), v));
        foreach (var e in new[] { mutterMia, vaterMia })
        {
            var sb = new Sorgebeziehung { KindId = mia, PersonId = e };
            db.Add(sb);
            db.Add(Erf(new Sorgebeziehungsversion { SorgebeziehungId = sb.Id, Art = Sorgeart.GemeinsamesSorgerecht }));
            db.Add(Erf(new Kontaktweg { PersonId = e, Art = Kontaktart.TelefonMobil, Wert = $"0171 55{(e == mutterMia ? "11" : "22")}{f.Random.Int(1000, 9999)}", Verwendung = Kontaktverwendung.Notfall }));
        }

        var omaMia = Person("Gisela", "Berger", new DateOnly(1958, 3, 3), Geschlecht.Weiblich, "oma-mia");
        db.Add(Erf(new Bezugsperson { KindId = mia, PersonId = omaMia, Funktion = Bezugsfunktion.Notfallkontakt, Reihenfolge = 3 }));
        db.Add(Erf(new Bezugsperson { KindId = mia, PersonId = omaMia, Funktion = Bezugsfunktion.Abholberechtigt, Reihenfolge = 1 }));
        db.Add(Erf(new Merkmal { PersonId = mia, MerkmalartId = merkmalarten["ganztag"], Wert = "ja" }));
        Ganztag(mia, alleinNachHause: false);

        // Abholverbot: Vater von Noah (1a) hat ein Abholverbot (sensibel); Mutter hat alleiniges Sorgerecht.
        var noah = Person("Noah", "Schäfer", new DateOnly(2020, 2, 20), Geschlecht.Maennlich, "noah");
        db.Add(Erf(new Zugehoerigkeit { PersonId = noah, SchuleId = schuleId, Art = Zugehoerigkeitsart.Schueler }));
        db.Add(Erf(new Lerngruppenmitgliedschaft { LerngruppeId = klasse1a, PersonId = noah, Anlass = Mitgliedschaftsanlass.Aufnahme }));
        var mutterNoah = Person("Sandra", "Schäfer", new DateOnly(1990, 7, 1), Geschlecht.Weiblich, "mutter-noah");
        var vaterNoah = Person("Dirk", "Lehmann", new DateOnly(1987, 7, 1), Geschlecht.Maennlich, "vater-noah");
        Konto(mutterNoah, "Sandra", "Schäfer", Kontoart.Eltern, "mutter-noah");
        var sbN = new Sorgebeziehung { KindId = noah, PersonId = mutterNoah };
        db.Add(sbN);
        db.Add(Erf(new Sorgebeziehungsversion { SorgebeziehungId = sbN.Id, Art = Sorgeart.AlleinigesSorgerecht, Nachweis = "Beschluss AG Lindenbrück (erfunden)" }));
        var sbV = new Sorgebeziehung { KindId = noah, PersonId = vaterNoah };
        db.Add(sbV);
        db.Add(Erf(new Sorgebeziehungsversion { SorgebeziehungId = sbV.Id, Art = Sorgeart.ElternteilOhneSorgerecht }));
        db.Add(Erf(new Sperre { KindId = noah, GesperrtePersonId = vaterNoah, Art = Sperrart.Abholverbot, Aktenzeichen = "F 123/26 (erfunden)" }));
        db.Add(Erf(new Merkmal { PersonId = noah, MerkmalartId = merkmalarten["ganztag"], Wert = "ja" }));
        Ganztag(noah, alleinNachHause: false);

        // Amtsvormundschaft: Jugendamt Lindenbrück als Vormund für Luca (letzte Klasse).
        var amt = new Organisation();
        db.Add(amt);
        db.Add(Erf(new Organisationsangaben { OrganisationId = amt.Id, Name = "Jugendamt Lindenbrück", Art = Organisationsart.Jugendamt }));
        db.Add(Erf(new Anschrift { OrganisationId = amt.Id, Strasse = "Rathausplatz 1", Postleitzahl = "59999", Ort = "Lindenbrück" }));
        var luca = Person("Luca", "Hoffmann", new DateOnly(2017, 1, 9), Geschlecht.Maennlich, "luca");
        db.Add(Erf(new Zugehoerigkeit { PersonId = luca, SchuleId = schuleId, Art = Zugehoerigkeitsart.Schueler }));
        db.Add(Erf(new Lerngruppenmitgliedschaft { LerngruppeId = letzteKlasse, PersonId = luca, Anlass = Mitgliedschaftsanlass.Versetzung }));
        var sbA = new Sorgebeziehung { KindId = luca, OrganisationId = amt.Id };
        db.Add(sbA);
        db.Add(Erf(new Sorgebeziehungsversion { SorgebeziehungId = sbA.Id, Art = Sorgeart.Vormundschaft, Nachweis = "Bestellung Amtsvormundschaft (erfunden)" }));
        var sachbearbeiter = Person("Petra", "Wagner", new DateOnly(1979, 10, 10), Geschlecht.Weiblich);
        db.Add(Erf(new Ansprechperson { OrganisationId = amt.Id, PersonId = sachbearbeiter, Funktion = "Amtsvormundin" }));

        // Lehrkraft als Mutter (FK-01 Grenzfall): Frau Yilmaz unterrichtet, ihr Sohn Emre ist in der 1a.
        var emre = Person("Emre", "Yilmaz", new DateOnly(2020, 5, 5), Geschlecht.Maennlich, "emre");
        db.Add(Erf(new Zugehoerigkeit { PersonId = emre, SchuleId = schuleId, Art = Zugehoerigkeitsart.Schueler }));
        db.Add(Erf(new Lerngruppenmitgliedschaft { LerngruppeId = klasse1a, PersonId = emre, Anlass = Mitgliedschaftsanlass.Aufnahme }));
        var sbE = new Sorgebeziehung { KindId = emre, PersonId = lehrkraftYilmaz };
        db.Add(sbE);
        db.Add(Erf(new Sorgebeziehungsversion { SorgebeziehungId = sbE.Id, Art = Sorgeart.GemeinsamesSorgerecht }));

        // Patchwork: Ben und Lena haben dieselbe Mutter, verschiedene Väter; Lena hat einen Bruder an einer fremden Schule.
        var mutterBenLena = Person("Katharina", "Vogt", new DateOnly(1986, 12, 12), Geschlecht.Weiblich, "mutter-ben");
        Konto(mutterBenLena, "Katharina", "Vogt", Kontoart.Eltern, "mutter-ben");
        var ben = Person("Ben", "Vogt", new DateOnly(2020, 8, 1), Geschlecht.Maennlich, "ben");
        var lena = Person("Lena", "Vogt", new DateOnly(2017, 3, 30), Geschlecht.Weiblich, "lena");
        Konto(lena, "Lena", "Vogt", Kontoart.Schueler, "schueler-lena"); // Schüler-App (Stimmungsabfrage, Kummerkasten)
        db.Add(Erf(new Zugehoerigkeit { PersonId = ben, SchuleId = schuleId, Art = Zugehoerigkeitsart.Schueler }));
        db.Add(Erf(new Zugehoerigkeit { PersonId = lena, SchuleId = schuleId, Art = Zugehoerigkeitsart.Schueler }));
        db.Add(Erf(new Lerngruppenmitgliedschaft { LerngruppeId = klasse1a, PersonId = ben, Anlass = Mitgliedschaftsanlass.Aufnahme }));
        db.Add(Erf(new Lerngruppenmitgliedschaft { LerngruppeId = letzteKlasse, PersonId = lena, Anlass = Mitgliedschaftsanlass.Versetzung }));
        foreach (var k in new[] { ben, lena })
        {
            var sb = new Sorgebeziehung { KindId = k, PersonId = mutterBenLena };
            db.Add(sb);
            db.Add(Erf(new Sorgebeziehungsversion { SorgebeziehungId = sb.Id, Art = Sorgeart.GemeinsamesSorgerecht }));
        }

        var vaterBen = Person("Thomas", "Vogt", new DateOnly(1984, 4, 4), Geschlecht.Maennlich, "vater-ben");
        var sbVB = new Sorgebeziehung { KindId = ben, PersonId = vaterBen };
        db.Add(sbVB);
        db.Add(Erf(new Sorgebeziehungsversion { SorgebeziehungId = sbVB.Id, Art = Sorgeart.GemeinsamesSorgerecht }));
        var (a, b) = ben.CompareTo(lena) < 0 ? (ben, lena) : (lena, ben);
        db.Add(Erf(new Geschwisterbeziehung { KindAId = a, KindBId = b, Art = Geschwisterart.Halb, Herkunft = Geschwisterherkunft.Bestaetigt }));
        var tim = Person("Tim", "Vogt", new DateOnly(2014, 6, 6), Geschlecht.Maennlich, "tim");
        db.Add(Erf(new ExterneSchulzugehoerigkeit { PersonId = tim, Schulname = "Gesamtschule Nachbarstadt (erfunden)", Nachweis = "Schulbescheinigung" }, beginn, new DateOnly(2027, 8, 1)));
        var (c, d) = lena.CompareTo(tim) < 0 ? (lena, tim) : (tim, lena);
        db.Add(Erf(new Geschwisterbeziehung { KindAId = c, KindBId = d, Art = Geschwisterart.Halb, Herkunft = Geschwisterherkunft.Extern, Nachweis = "Schulbescheinigung bis 31.07.2027" }, beginn, new DateOnly(2027, 8, 1)));
        schueler[klasse1a].AddRange([noah, emre, ben]);
        schueler[klasse2b].Add(mia);
        schueler[letzteKlasse].AddRange([luca, lena]);
    }

    private void Einwilligungszwecke()
    {
        var foto = new Einwilligungszweck { SchuleId = schuleId, Schluessel = "fotos-klassenliste", Name = "Foto in der Klassenliste und im Klassenbuch", Regel = Bestaetigungsregel.AlleSorgeberechtigten };
        var web = new Einwilligungszweck { SchuleId = schuleId, Schluessel = "fotos-homepage", Name = "Fotos auf der Schulhomepage", Regel = Bestaetigungsregel.AlleSorgeberechtigten };
        db.AddRange(foto, web);
        db.Add(new Einwilligungstext { ZweckId = foto.Id, Version = 1, Text = "Ich willige ein, dass ein Foto meines Kindes in der Klassenliste und im digitalen Klassenbuch angezeigt wird. Die Einwilligung ist freiwillig und jederzeit widerrufbar.", GueltigAb = beginn });
        db.Add(new Einwilligungstext { ZweckId = web.Id, Version = 1, Text = "Ich willige ein, dass Fotos meines Kindes von Schulveranstaltungen auf der Schulhomepage veröffentlicht werden. Die Einwilligung ist freiwillig und jederzeit widerrufbar.", GueltigAb = beginn });
    }
}

/// <summary>Lädt die Startdaten beim ersten Start in eine leere Datenbank (Demoschule im Echtbetrieb-Kontext, Übungsschule im Kontext Übung).</summary>
public static class Startdatenlader
{
    public const string DemoSchulnummer = "199001";
    public const string UebungSchulnummer = "UEBUNG";

    public static async Task<Demoschuldaten?> LadenAsync(PostgresDatenbank db, Landesprofil profil, TimeProvider zeit, CancellationToken abbruch = default)
    {
        if (await db.Set<Schule>().AnyAsync(abbruch))
        {
            return null;
        }

        var demo = await new Demoschule(db, profil, zeit).ErzeugenAsync("Grundschule am Lindenhof", DemoSchulnummer, 4, Ausfuehrungskontext.Echtbetrieb, abbruch);
        db.ChangeTracker.Clear();
        await new Demoschule(db, profil, zeit).ErzeugenAsync("Übungsschule am Lindenhof", UebungSchulnummer, 1, Ausfuehrungskontext.Uebung, abbruch);
        db.ChangeTracker.Clear();
        return demo;
    }

    public const string GymnasiumSchulnummer = "199002";

    /// <summary>Zweite Demoschule mit gymnasialer Oberstufe (nur für die Vorführung, nicht in den Tests der Grundschule).</summary>
    public static async Task<Demoschuldaten> GymnasiumAsync(PostgresDatenbank db, Landesprofil profil, TimeProvider zeit, CancellationToken abbruch = default)
    {
        var gy = await new Demoschule(db, profil, zeit).ErzeugenGymnasiumAsync("Städtisches Gymnasium Lindenbrück", GymnasiumSchulnummer, abbruch);
        db.ChangeTracker.Clear();
        return gy;
    }
}
