using System.IO.Compression;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Monitore;
using SchulPerfekt.Application.Termine;
using SchulPerfekt.Application.Vertretung;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Monitore;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Monitore (FA-412 ff.): Datensparsamkeit im Foyer, Token-Widerruf, Präsentationen nur als Bild, Schwarzes Brett mit Ablauf.</summary>
[Collection("Organisation")]
public sealed class MonitorTests(OrganisationUmgebung umgebung)
{
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    [Fact]
    public async Task Foyer_ohne_Kuerzel_Lehrerzimmer_mit_Kuerzel_Token_widerrufbar_Aushang_laeuft_ab()
    {
        var heute = Schulzeit.Heute(umgebung.Zeit);
        // Herr Hansen ist krank, die Vertretung ist freigegeben
        await using (var s = umgebung.Als("lehrkraft-han"))
        {
            var a = s.ServiceProvider.GetRequiredService<Kern.Ausfuehrung>();
            await s.ServiceProvider.GetRequiredService<VertretungDienst>().MeldenAsync(a.Person, Domain.Vertretung.Abwesenheitsart.Krank, heute, heute, null, "Grippe");
        }

        await using (var s = umgebung.Als("konrektor"))
        {
            var v = s.ServiceProvider.GetRequiredService<VertretungDienst>();
            await v.FreigebenAsync((await v.VorschlagErzeugenAsync(heute)).Wert);
        }

        string foyer, lehrerzimmer;
        Guid foyerId;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<MonitorDienst>().AnlegenAsync("Foyer", Monitorprofil.Oeffentlich)))
                .Grundcode.ShouldBe("KEIN_RECHT");
        }

        await using (var s = umgebung.Als("sekretariat"))
        {
            var d = s.ServiceProvider.GetRequiredService<MonitorDienst>();
            (foyerId, foyer) = await d.AnlegenAsync("Foyer Eingang", Monitorprofil.Oeffentlich);
            (_, lehrerzimmer) = await d.AnlegenAsync("Lehrerzimmer", Monitorprofil.Lehrerzimmer);
            await d.AushangAsync("Bücherflohmarkt", "Freitag in der Pausenhalle", heute, heute.AddDays(3), true);
            await d.AushangAsync("Kollegiumsausflug", "Bitte bis Mittwoch eintragen", heute, heute.AddDays(3), false);
            await d.AushangAsync("Altes Plakat", "", heute.AddDays(-10), heute.AddDays(-1), true);
            await d.EinstellenAsync(foyerId, false, new TimeOnly(0, 0), 20, 8, 2, default);
        }

        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            var d = s.ServiceProvider.GetRequiredService<MonitorDienst>();
            var a = (await d.AnzeigeAsync(foyer)).ShouldNotBeNull();
            var zeilen = a.Tage[0].Zeilen;
            zeilen.ShouldNotBeEmpty("Vertretung für Herrn Hansen");
            zeilen.ShouldAllBe(z => z.Statt == null && z.Durch == null, "öffentlich ohne Kürzel");
            System.Text.Json.JsonSerializer.Serialize(a).ShouldNotContain("HAN", Case.Sensitive);
            System.Text.Json.JsonSerializer.Serialize(a).ShouldNotContain("Grippe");
            a.Tage.Count.ShouldBe(2, "„Morgen“ ab 0:00 Uhr");
            a.Demnaechst.ShouldContain(x => x.Titel.StartsWith("Bücherflohmarkt"));
            a.Demnaechst.ShouldNotContain(x => x.Titel.StartsWith("Kollegiumsausflug"), "nicht öffentlich");
            a.Demnaechst.ShouldNotContain(x => x.Titel.StartsWith("Altes Plakat"), "abgelaufen");

            var l = (await d.AnzeigeAsync(lehrerzimmer)).ShouldNotBeNull();
            l.Tage[0].Zeilen.ShouldContain(z => z.Statt == "HAN");
            l.Demnaechst.ShouldContain(x => x.Titel.StartsWith("Kollegiumsausflug"));
            (await d.AnzeigeAsync("falsches-token")).ShouldBeNull();
        }

        // Präsentation: nur Bilder, auch aus einem ZIP (PowerPoint-Export), in natürlicher Reihenfolge; anderes wird abgelehnt
        await using (var s = umgebung.Als("sekretariat"))
        {
            var d = s.ServiceProvider.GetRequiredService<MonitorDienst>();
            using var ms = new MemoryStream();
            using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
            {
                foreach (var n in new[] { "Folie10.PNG", "Folie2.PNG", "Folie1.PNG" })
                {
                    await using var e = zip.CreateEntry(n).Open();
                    await e.WriteAsync(Png.Concat(new byte[] { (byte)n.Length }).ToArray());
                }
            }

            await d.PraesentationAsync(foyerId, "Adventsbasar", heute, heute.AddDays(5), [("export.zip", ms.ToArray()), ("Plakat.png", Png)]);
            (await Should.ThrowAsync<FachlicherFehler>(() => d.PraesentationAsync(foyerId, "Böse", heute, null, [("seite.html", "<script>alert(1)</script>"u8.ToArray())])))
                .Grundcode.ShouldBe("DATEITYP");
            (await d.MonitoreAsync()).Single(m => m.Id == foyerId).Praesentationen.ShouldHaveSingleItem().Folien.ShouldBe(4);
        }

        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            var d = s.ServiceProvider.GetRequiredService<MonitorDienst>();
            var a = (await d.AnzeigeAsync(foyer)).ShouldNotBeNull();
            a.Folien.Count.ShouldBe(4);
            a.Ablauf.Count(x => x.Art == "folie").ShouldBe(4);
            a.Ablauf.First(x => x.Art == "folie").Sekunden.ShouldBe(8);
            (await d.FolieAsync(foyer, a.Folien[0])).ShouldNotBeNull().Typ.ShouldBe("image/png");
            (await d.FolieAsync(lehrerzimmer, a.Folien[0])).ShouldBeNull("Folien eines anderen Monitors nicht");
            (await d.AnzeigeAsync(foyer, kompakt: true))!.Folien.ShouldBeEmpty("kompakt ohne Folienwechsel");
        }

        // Sperren: die alte Adresse zeigt nichts mehr, eine neue funktioniert
        string neu;
        await using (var s = umgebung.Als("sekretariat"))
        {
            var d = s.ServiceProvider.GetRequiredService<MonitorDienst>();
            await d.WiderrufenAsync(foyerId);
            neu = await d.TokenErneuernAsync(foyerId);
        }

        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            var d = s.ServiceProvider.GetRequiredService<MonitorDienst>();
            (await d.AnzeigeAsync(foyer)).ShouldBeNull();
            (await d.AnzeigeAsync(neu)).ShouldNotBeNull();
        }

        // Demnächst: Termine mit Datum, Uhrzeit und Ort; Kollegiumstermine nur im Lehrerzimmer; Aushänge getrennt (Schwarzes Brett)
        await using (var s = umgebung.Als("schulleitung"))
        {
            var t = s.ServiceProvider.GetRequiredService<SchulPerfekt.Application.Termine.SchulterminDienst>();
            var tag = Schulzeit.Heute(umgebung.Zeit).AddDays(3);
            await t.AnlegenAsync(new SchulPerfekt.Application.Termine.Terminangaben("Monitortest Sommerfest", tag, null, new TimeOnly(15, 0), null, "Schulhof",
                SchulPerfekt.Domain.Termine.Terminzielgruppe.Alle, null, true));
            await t.AnlegenAsync(new SchulPerfekt.Application.Termine.Terminangaben("Monitortest Kollegium", tag, null, null, null, "Aula",
                SchulPerfekt.Domain.Termine.Terminzielgruppe.Kollegium, null, false));
        }

        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            var d = s.ServiceProvider.GetRequiredService<MonitorDienst>();
            var f = (await d.AnzeigeAsync(neu)).ShouldNotBeNull().Demnaechst;
            var fest = f.Single(z => z.Titel == "Monitortest Sommerfest");
            (fest.Zeit, fest.Ort, fest.IstAushang).ShouldBe((new TimeOnly(15, 0), "Schulhof", false));
            f.ShouldNotContain(z => z.Titel == "Monitortest Kollegium", "nicht öffentlich");
            (await d.AnzeigeAsync(lehrerzimmer)).ShouldNotBeNull().Demnaechst.ShouldContain(z => z.Titel == "Monitortest Kollegium");
        }

        // Vorschau: eigenes kurzlebiges Token zeigt dieselbe Ansicht, ohne die geheime Adresse zu kennen; nur für die Verwaltung
        string vorschau;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<MonitorDienst>().VorschauAsync(foyerId))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        await using (var s = umgebung.Als("sekretariat"))
        {
            vorschau = await s.ServiceProvider.GetRequiredService<MonitorDienst>().VorschauAsync(foyerId);
            vorschau.ShouldNotBe(neu);
        }

        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            (await s.ServiceProvider.GetRequiredService<MonitorDienst>().AnzeigeAsync(vorschau)).ShouldNotBeNull().Bezeichnung.ShouldBe("Foyer Eingang");
        }
    }
}
