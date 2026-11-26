using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Klassenbuch;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Aufgaben;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>NFA-21: Beobachtung vor Ort geht vor Datenstand – mit absichtlich falschen Daten.</summary>
[Collection("Demoschule")]
public sealed class RobustheitTests(Testumgebung umgebung)
{
    [Fact]
    public async Task Krank_gemeldetes_Kind_ist_doch_da_wird_anwesend_erfasst_und_Widerspruch_gemeldet()
    {
        var ben = umgebung.Demo.Personen["ben"];
        var tag = new DateOnly(2026, 11, 24);
        try
        {
            // falscher Datenstand: Krankmeldung, obwohl das Kind kommt
            umgebung.Zeit.AdjustTime(Schulzeit.AlsUtc(tag, new TimeOnly(7, 0)));
            await using (var s = umgebung.Als("mutter-ben", kanal: Kanal.Elternportal))
            {
                await s.ServiceProvider.GetRequiredService<KommunikationDienst>().KrankmeldenAsync([ben], tag, tag, null, null);
            }

            await using (var s = umgebung.Als("schulleitung"))
            {
                var plan = s.ServiceProvider.GetRequiredService<StundenplanDienst>();
                var klassenbuch = s.ServiceProvider.GetRequiredService<KlassenbuchDienst>();
                var klasse = (await s.ServiceProvider.GetRequiredService<Personen.Personenverzeichnis>().KurzAsync(ben, tag)).KlasseId!.Value;
                var stunde = (await plan.TagesplanAsync(umgebung.Demo.SchuleId, tag)).Where(x => x.Lerngruppen.Contains(klasse)).OrderBy(x => x.Stunde).First();
                (await klassenbuch.ListeAsync(stunde.StundeninstanzId, tag)).Zeilen.Single(z => z.PersonId == ben).Vorbelegung.ShouldBe("krank gemeldet");

                // Beobachtung: Ben ist da (keine Abweichung) – das ist erlaubt, nicht blockiert
                umgebung.Zeit.AdjustTime(Schulzeit.AlsUtc(tag, stunde.Beginn).AddMinutes(5));
                await klassenbuch.ErfassenAsync(stunde.StundeninstanzId, tag, []);
            }

            await using (var s = umgebung.Dienste.CreateAsyncScope())
            {
                var db = s.ServiceProvider.GetRequiredService<Datenbank>();
                var schluessel = $"{tag:yyyy-MM-dd}:{ben:N}";
                (await db.Q<Aufgabe>().CountAsync(a => a.Schluessel == $"KrankAnwesend:{schluessel}" || a.Schluessel == $"KrankAnwesendKL:{schluessel}")).ShouldBe(2,
                    "Sekretariat und Klassenleitung erfahren vom Widerspruch");
                (await db.Q<AusgehendesEreignis>().AnyAsync(e => e.Art == Ereignisarten.AnwesenheitWiderspruch && e.GegenstandId == ben)).ShouldBeTrue();
            }

            await umgebung.HintergrundAsync();
            await using (var s = umgebung.Dienste.CreateAsyncScope())
            {
                (await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Nachricht>().AnyAsync(n => n.Titel == "Ben ist heute in der Schule")).ShouldBeTrue("Eltern werden informiert");
            }
        }
        finally
        {
            umgebung.Zeit.AdjustTime(Testumgebung.Startzeit);
        }
    }
}
