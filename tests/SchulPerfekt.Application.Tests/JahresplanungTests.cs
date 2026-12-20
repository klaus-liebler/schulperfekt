using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Aufnahme;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Ki;
using SchulPerfekt.Application.Schuljahreswechsel;
using SchulPerfekt.Application.Vertretung;
using SchulPerfekt.Application.Wuensche;
using SchulPerfekt.Domain.Aufnahme;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Planung;
using SchulPerfekt.Domain.Schuljahreswechsel;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>FK-12 Aufnahme → FK-03 Schuljahreswechsel (W18, W16) und FK-10/FK-05 Wünsche gegen eine eigene Demoschule.</summary>
[Collection("Jahresplanung")]
public sealed class JahresplanungTests(JahresplanungUmgebung umgebung)
{
    [Fact]
    public async Task Aufnahme_Trockenlauf_Los_Freigabe_dann_Schuljahreswechsel_mit_Trockenlauf_Scharfschaltung_und_Ruecknahme()
    {
        // FK-12: Anmeldungen mit Überhang (Kapazität 4 × 28 = 112 minus 4 Wiederholer = 108 Plätze)
        await using (var s = umgebung.Als("sekretariat"))
        {
            var dienst = s.ServiceProvider.GetRequiredService<AufnahmeDienst>();
            var verfahren = await dienst.VerfahrenAsync();
            verfahren.Einschulung.ShouldBeTrue();
            for (var i = 0; i < 115; i++)
            {
                await dienst.AnmeldenAsync(new Anmeldedaten($"Kind{i:000}", "Neumann", new DateOnly(2021, 3, 1).AddDays(i), i % 2 == 0 ? Geschlecht.Weiblich : Geschlecht.Maennlich,
                    $"Weg {i}", "Lindenbrück", [($"Eltern{i:000}", "Neumann", Sorgeart.GemeinsamesSorgerecht)], i % 3 == 0 ? [$"Kind{(i + 1):000} Neumann"] : [], "ER", i % 2 == 0));
            }

            // Geschwisterkind: Mutter von Ben und Lena meldet ein drittes Kind an
            await dienst.AnmeldenAsync(new Anmeldedaten("Clara", "Vogt", new DateOnly(2021, 5, 5), Geschlecht.Weiblich, "Bergweg 9", "Lindenbrück",
                [("Katharina", "Vogt", Sorgeart.GemeinsamesSorgerecht)], [], "KR", false));
            (await dienst.StandAsync()).Anmeldungen.Count.ShouldBe(116);
            await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<AufnahmeDienst>().LaufAsync("Wahrscheinlich", false));
            await dienst.AnmeldungSchliessenAsync();
        }

        Guid lauf;
        await using (var s = umgebung.Als("schulleitung"))
        {
            var dienst = s.ServiceProvider.GetRequiredService<AufnahmeDienst>();
            var (trocken, ergebnis, hinweise) = await dienst.LaufAsync("Wahrscheinlich", false);
            trocken.Plaetze.ShouldBe(108);
            ergebnis.Count(e => e.Aufgenommen).ShouldBe(108);
            ergebnis.Single(e => e.Kind.StartsWith("Vogt", StringComparison.Ordinal)).Begruendung.ShouldContain("Geschwisterkind");
            hinweise.ShouldContain(h => h.Contains("Losverfahren"));
            await Should.ThrowAsync<FachlicherFehler>(() => dienst.LaufAsync("Wahrscheinlich", true));
            await dienst.LosprotokollAsync(271828, "Elternvertreterin, Schulpflegschaft (erfunden)", "Lehrerzimmer");
            var (verbindlich, e2, _) = await dienst.LaufAsync("Wahrscheinlich", true);
            e2.Count(e => e.Aufgenommen).ShouldBe(108);
            lauf = verbindlich.Id;
            await dienst.FreigebenAsync(lauf);
            await Should.ThrowAsync<FachlicherFehler>(() => dienst.FreigebenAsync(lauf));
        }

        await using (var s = umgebung.Als("konrektor"))
        {
            // zweite Person (Konrektor hat Schulleitung nicht) → abgelehnt
            await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<AufnahmeDienst>().FreigebenAsync(lauf));
        }

        await using (var s = umgebung.Als("sekretariat"))
        {
            // zweite Schulleitungsperson anlegen (Stellvertretung mit Rolle Schulleitung)
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            var v = new Vorgang { Art = "Rolle vergeben", Zeitpunkt = umgebung.Zeit.GetUtcNow(), Regel = "Test", SchuleId = umgebung.Demo.SchuleId };
            db.Add(v);
            db.Add(Zeitachse.Erfassen(new Domain.Identitaet.Rollenvergabe { PersonId = umgebung.Demo.Personen["konrektor"], SchuleId = umgebung.Demo.SchuleId,
                Rolle = Domain.Identitaet.Rolle.Schulleitung, Bereichsart = Domain.Identitaet.Bereichsart.Schule, BereichId = umgebung.Demo.SchuleId }, new DateOnly(2026, 11, 1), null, v));
            await db.SaveChangesAsync();
        }

        await using (var s = umgebung.Als("konrektor"))
        {
            (await s.ServiceProvider.GetRequiredService<AufnahmeDienst>().FreigebenAsync(lauf)).Meldung.ShouldContain("verbindlich");
            (await s.ServiceProvider.GetRequiredService<AufnahmeDienst>().StandAsync()).Anmeldungen.Count(a => a.Status == Anmeldestatus.Aufgenommen).ShouldBe(108);
        }

        // FK-03: Vorschläge, Klassenbildung, Trockenlauf (keine Echtdaten verändert), Freigabe durch zwei Personen, Rücknahme vor dem Stichtag
        await using (var s = umgebung.Als("schulleitung"))
        {
            var dienst = s.ServiceProvider.GetRequiredService<WechselDienst>();
            await dienst.VorschlaegeAnlegenAsync();
            var vorher = await dienst.StandAsync();
            // das neue Schuljahr bekommt seine Feiertage berechnet (UC-301)
            var kalender = await s.ServiceProvider.GetRequiredService<Application.Stundenplan.StundenplanDienst>().KalenderAsync(vorher.Vorhaben.NachSchuljahrId);
            kalender.ShouldAllBe(e => e.Herkunft == Domain.Stundenplan.Kalenderherkunft.Feiertagsberechnung);
            kalender.ShouldContain(e => e.Bezeichnung == "Fronleichnam" && e.Von == new DateOnly(2028, 6, 15));
            vorher.Kinder.Count(k => k.Herkunft == "Aufnahmeverfahren").ShouldBe(108);
            // Teamklassenleitung der 1a wandert als Team in die 2a
            vorher.Klassen.Single(k => k.Name == "2a").Klassenleitung.ShouldNotBeNull().ShouldContain(" / ");
            var (folge, bericht) = await dienst.KlassenbildungAsync();
            bericht.ShouldNotBeNull().Zuordnung.Count.ShouldBe(108);
            folge.Hauptschritt!.Text.ShouldBe("Trockenlauf starten");
            var stand = await dienst.StandAsync();
            stand.Befunde.Where(b => b.Stufe == Befundstufe.Blockierend).ShouldBeEmpty();

            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            var mitgliederVorher = await db.Q<Lerngruppenmitgliedschaft>().CountAsync();
            var postVorher = await db.Q<Postausgangseintrag>().CountAsync();
            var (lauf1, b1) = await dienst.TrockenlaufAsync();
            lauf1.Nummer.ShouldBe(1);
            b1.Aenderungen.Count.ShouldBeGreaterThan(300);
            b1.PostausgangAnzahl.ShouldBeGreaterThan(100);
            b1.Dauer.ShouldBeLessThan(TimeSpan.FromMinutes(5), "NFA-18");
            (await db.Q<Lerngruppenmitgliedschaft>().CountAsync()).ShouldBe(mitgliederVorher, "Trockenlauf verändert keine Echtdaten (R1)");
            (await db.Q<Postausgangseintrag>().CountAsync()).ShouldBe(postVorher);
            (await db.Q<Domain.Dokumente.Dokument>().AnyAsync(d => d.Id == lauf1.BerichtId)).ShouldBeTrue();

            await dienst.FreigebenAsync();
            (await dienst.DarfFreigebenAsync()).Grundcode.ShouldBe("SCHON_FREIGEGEBEN");
        }

        await using (var s = umgebung.Als("konrektor"))
        {
            var dienst = s.ServiceProvider.GetRequiredService<WechselDienst>();
            var folge = await dienst.FreigebenAsync();
            folge.Meldung.ShouldContain("Scharf geschaltet");
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            // F3: bis 31.07. gilt alles Alte, ab 01.08. die neue Klasse
            var mia = umgebung.Demo.Personen["mia"];
            var klassen = await (from m in db.Q<Lerngruppenmitgliedschaft>().Where(m => m.PersonId == mia && m.ErsetztDurchId == null)
                                 join a in db.Q<Lerngruppenangaben>().Where(a => a.ErsetztDurchId == null) on m.LerngruppeId equals a.LerngruppeId
                                 select new { a.Name, m.GueltigVon, m.GueltigBis }).ToListAsync();
            klassen.ShouldContain(k => k.Name == "2b" && k.GueltigBis == new DateOnly(2027, 8, 1));
            klassen.ShouldContain(k => k.Name == "3b" && k.GueltigVon == new DateOnly(2027, 8, 1));
            var neue2a = await db.Q<Lerngruppenangaben>().Where(a => a.Name == "2a" && a.GueltigVon == new DateOnly(2027, 8, 1) && a.ErsetztDurchId == null)
                .Select(a => a.LerngruppeId).SingleAsync();
            (await db.Q<Domain.Stundenplan.Klassenleitung>().CountAsync(k => k.KlasseId == neue2a && k.ErsetztDurchId == null)).ShouldBe(2);
            (await db.Q<Postausgangseintrag>().CountAsync(p => p.Status == Ausgangsstatus.Wartend && p.Zeitpunkt > umgebung.Zeit.GetUtcNow())).ShouldBeGreaterThan(100);

        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var folge = await s.ServiceProvider.GetRequiredService<WechselDienst>().ZuruecknehmenAsync("Konferenzbeschluss fehlte (Test)");
            folge.Meldung.ShouldContain("Zurückgenommen");
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            var mia = umgebung.Demo.Personen["mia"];
            (await db.Q<Lerngruppenmitgliedschaft>().Where(m => m.PersonId == mia && m.ErsetztDurchId == null).CountAsync()).ShouldBe(1);
            (await db.Gueltig<Lerngruppenmitgliedschaft>(new DateOnly(2027, 9, 1)).AnyAsync(m => m.PersonId == mia)).ShouldBeTrue("alte Klasse gilt wieder unbefristet");
            (await db.Q<Postausgangseintrag>().AnyAsync(p => p.Status == Ausgangsstatus.Wartend && p.Zeitpunkt > umgebung.Zeit.GetUtcNow())).ShouldBeFalse();
        }
    }

    [Fact]
    public async Task Wunsch_per_KI_uebersetzt_pseudonymisiert_bestaetigt_angenommen_und_vom_Loeser_beachtet()
    {
        Guid regel;
        await using (var s = umgebung.Als("lehrkraft-han"))
        {
            var dienst = s.ServiceProvider.GetRequiredService<WunschDienst>();
            var (ergebnis, _) = await dienst.UebersetzenAsync("Dienstags erst ab der 3. Stunde, weil ich mein Kind zur Kita bringe. Ungern Sport vertreten. Nicht mit Frau Brenner in einer Klasse.");
            ergebnis.KiGenutzt.ShouldBeTrue();
            ergebnis.Regeln.Select(r => r.Baustein).ShouldBe(["NichtVerfuegbar", "UngernFach"], ignoreOrder: true);
            ergebnis.Regeln.Single(r => r.Baustein == "NichtVerfuegbar").Parameter["bis"].ShouldBe("2");
            ergebnis.Hinweise.ShouldContain(h => h.Contains("Kita"));
            ergebnis.NichtAbbildbar.ShouldContain(n => n.Grund.Contains("dritte Person"));
            var regeln = await dienst.RegelnAsync(false);
            regeln.ShouldAllBe(r => r.Status == Regelstatus.Vorgeschlagen && r.KiVorschlag);
            regel = regeln.Single(r => r.Baustein == "NichtVerfuegbar").RegelId;
            await dienst.BestaetigenAsync(regel, true, null);
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            var aufruf = await db.Q<Domain.Querschnitt.KiAufruf>().OrderByDescending(a => a.Zeitpunkt).FirstAsync();
            aufruf.EingabePruefwert.Length.ShouldBe(64, "nur der Prüfwert der Eingabe wird gespeichert (R8)");
        }

        await using (var s = umgebung.Als("konrektor"))
        {
            await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<WunschDienst>().EntscheidenAsync(regel, Regelstatus.Verworfen, null, null));
            await s.ServiceProvider.GetRequiredService<WunschDienst>().EntscheidenAsync(regel, Regelstatus.Angenommen, null, null);
            var (aktiv, _) = await s.ServiceProvider.GetRequiredService<VertretungDienst>().AktiveRegelnAsync(new DateOnly(2026, 11, 24));
            aktiv.ShouldContain(r => r.Baustein == "NichtVerfuegbar" && r.Wert("tage") == "Di");
        }
    }
}
