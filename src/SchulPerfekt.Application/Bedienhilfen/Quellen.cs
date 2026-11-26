using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Klassenbuch;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Schuljahreswechsel;
using SchulPerfekt.Application.Vertretung;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;

namespace SchulPerfekt.Application.Bedienhilfen;

/// <summary>Stunden ohne Anwesenheit (FK-07): ab Folgetag hoch.</summary>
public sealed class KlassenbuchQuelle(KlassenbuchDienst klassenbuch, Rechtepruefer rechte, Ausfuehrung a) : IAnstehendQuelle
{
    public async Task<IReadOnlyList<AnstehenderSchritt>> AnstehendAsync(CancellationToken abbruch)
    {
        if (!await rechte.HatRolleAsync(Rolle.Lehrkraft))
        {
            return [];
        }

        var liste = await klassenbuch.OhneAnwesenheitAsync(4, abbruch);
        var schritte = liste.Select(s => new AnstehenderSchritt("Klassenbuch", $"Anwesenheit {s.Lerngruppentext} {s.Fach}, {s.Datum:dd.MM.} {s.Stunde}. Std.",
            s.Datum < a.Heute ? "Stunde ist vorbei, ab Folgetag nur noch mit Grund" : "Stunde ist vorbei", $"klassenbuch/stunde/{s.StundeninstanzId}?tag={s.Datum:yyyy-MM-dd}",
            Schulzeit.AlsUtc(s.Datum.AddDays(2), TimeOnly.MinValue), 30)).ToList();
        var offen = await klassenbuch.OffeneEntschuldigungenAsync(abbruch);
        if (offen.Count > 0)
        {
            schritte.Add(new("Entschuldigungen", $"{offen.Count} Entschuldigung(en) prüfen", "Klassenleitung entscheidet", "klassenbuch/entschuldigungen", a.Jetzt.AddDays(2), 40));
        }

        return schritte;
    }
}

/// <summary>Vertretung (FK-06): offene Fälle heute für die Planung, eigene Vertretungen für Lehrkräfte.</summary>
public sealed class VertretungQuelle(VertretungDienst vertretung, Rechtepruefer rechte, Ausfuehrung a) : IAnstehendQuelle
{
    public async Task<IReadOnlyList<AnstehenderSchritt>> AnstehendAsync(CancellationToken abbruch)
    {
        if (!await rechte.HatRolleAsync(Rolle.Vertretungsplanung, Rolle.Schulleitung))
        {
            return [];
        }

        var faelle = await vertretung.OffeneFaelleAsync(a.Heute, abbruch);
        return faelle.Count == 0 ? [] :
        [
            new("Vertretung", $"{faelle.Count} offene Fälle heute", $"erste Stunde beginnt {faelle.Min(f => f.Stunde.Beginn):HH\\:mm}", $"vertretung?tag={a.Heute:yyyy-MM-dd}",
                Schulzeit.AlsUtc(a.Heute, faelle.Min(f => f.Stunde.Beginn)), 10),
        ];
    }
}

/// <summary>Offene Bestätigungen für Eltern (FK-08) – Frist.</summary>
public sealed class BestaetigungQuelle(KommunikationDienst kommunikation, Ausfuehrung a) : IAnstehendQuelle
{
    public async Task<IReadOnlyList<AnstehenderSchritt>> AnstehendAsync(CancellationToken abbruch)
    {
        if (a.PersonId is null)
        {
            return [];
        }

        var eingang = await kommunikation.PosteingangAsync(abbruch);
        return eingang.Where(e => e.Pflichtig && e.MeineAntwort is null).Select(e => new AnstehenderSchritt("Bestätigung", $"„{e.Nachricht.Titel}“ für {e.Kind} bestätigen",
            e.Nachricht.Frist is { } f ? $"Frist {f:dd.MM.}" : "ohne Frist", "app/nachrichten", e.Nachricht.Frist is { } fr ? Schulzeit.AlsUtc(fr, new TimeOnly(23, 0)) : a.Jetzt.AddDays(14), 20)).ToList();
    }
}

/// <summary>Unterbrochener Assistent Schuljahreswechsel (FA-3208) – gering, außer der Stichtag naht.</summary>
public sealed class WechselQuelle(WechselDienst wechsel, Rechtepruefer rechte, Ausfuehrung a) : IAnstehendQuelle
{
    public async Task<IReadOnlyList<AnstehenderSchritt>> AnstehendAsync(CancellationToken abbruch)
    {
        if (!await rechte.HatRolleAsync(Rolle.Schulleitung, Rolle.Sekretariat))
        {
            return [];
        }

        var v = await wechsel.VorhabenAsync(abbruch);
        var tage = v.Stichtag.DayNumber - a.Heute.DayNumber;
        return tage > 120 ? [] : [new("Assistent", "Schuljahreswechsel vorbereiten", $"Stichtag in {tage} Tagen", "schuljahreswechsel", Schulzeit.AlsUtc(v.Stichtag.AddDays(-30), TimeOnly.MinValue), 80)];
    }
}
