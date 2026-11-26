using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Wohlbefinden;

namespace SchulPerfekt.Application.Wohlbefinden;

public sealed record Beschwerdezeile(Guid Id, DateOnly Eingang, Beschwerdekanal Kanal, string Absender, string Betreff, string Text, Guid ZustaendigId, string Zustaendig,
    DateOnly Frist, string? Antwort, DateOnly? BeantwortetAm)
{
    public bool Ueberfaellig(DateOnly heute) => BeantwortetAm is null && Frist < heute;
}

public sealed record Antwortvorlage(string Name, string Text);

/// <summary>
/// Beschwerdemanagement (Modul 24, UC-2406, FA-2405): Sekretariat oder Schulleitung nehmen die Beschwerde an und ordnen sie einer zuständigen Person
/// zu; diese bekommt eine Aufgabe mit Frist (Standard 14 Tage ⚑ Schulregel) und antwortet mit einer Vorlage. Überfällige Beschwerden sieht die
/// Schulleitung gesondert (Eskalation, zur Laufzeit abgeleitet). Zuständige sehen nur ihre eigenen Beschwerden.
/// </summary>
public sealed class BeschwerdeDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis,
    AufgabenDienst aufgaben)
{
    public const int StandardfristTage = 14;

    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    public static readonly IReadOnlyList<Antwortvorlage> Vorlagen =
    [
        new("Eingangsbestätigung", "Vielen Dank für Ihre Nachricht. Wir haben Ihr Anliegen erhalten und melden uns bis spätestens {Frist} bei Ihnen."),
        new("Zwischenbescheid", "Wir prüfen Ihr Anliegen noch und sprechen dazu mit den Beteiligten. Sie hören bis {Frist} von uns."),
        new("Gesprächsangebot", "Gern möchten wir Ihr Anliegen persönlich mit Ihnen besprechen. Bitte nennen Sie uns zwei Terminvorschläge."),
        new("Abschluss", "Wir haben Ihr Anliegen geprüft und Folgendes veranlasst: … Vielen Dank, dass Sie uns darauf aufmerksam gemacht haben."),
    ];

    /// <summary>Beschwerde aufnehmen und zuständig zuordnen; legt eine Aufgabe für die zuständige Person an.</summary>
    public async Task<Guid> AufnehmenAsync(Beschwerdekanal kanal, string absender, string betreff, string text, Guid zustaendig, Guid? absenderPerson = null,
        DateOnly? frist = null, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Beschwerden, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(absender) || string.IsNullOrWhiteSpace(betreff) || string.IsNullOrWhiteSpace(text))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte Absender, Betreff und Inhalt angeben.");
        }

        if (zustaendig == Guid.Empty)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte eine zuständige Person auswählen.");
        }

        var f = frist ?? ausfuehrung.Heute.AddDays(StandardfristTage);
        if (f < ausfuehrung.Heute)
        {
            throw new FachlicherFehler("ANGABE_UNGUELTIG", "Die Frist liegt in der Vergangenheit.");
        }

        var v = vorgaenge.Neu($"Beschwerde aufgenommen: {betreff.Trim()}");
        var b = new Beschwerde
        {
            SchuleId = ausfuehrung.Schule, Eingang = ausfuehrung.Heute, Kanal = kanal, Absender = absender.Trim(), AbsenderPersonId = absenderPerson, Betreff = betreff.Trim(),
            Text = text.Trim(), ZustaendigId = zustaendig, Frist = f, VorgangId = v.Id,
        };
        db.Add(b);
        vorgaenge.Bezug(v, "Beschwerde", b.Id);
        await aufgaben.AnlegenAsync(v, "Beschwerde", $"Beschwerde:{b.Id:N}", "Beschwerde", b.Id, Rolle.Beschaeftigt, null, $"Beschwerde beantworten: {b.Betreff}",
            new DateTimeOffset(f.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero), "beschwerden", korbPersonId: zustaendig, abbruch: abbruch);
        await db.SaveChangesAsync(abbruch);
        return b.Id;
    }

    private async Task<bool> VerwaltenAsync(CancellationToken abbruch) =>
        (await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Beschwerden, Schulbereich, abbruch)).Erlaubt;

    /// <summary>Beschwerden: alle für Sekretariat und Schulleitung, sonst nur die eigenen als zuständige Person.</summary>
    public async Task<IReadOnlyList<Beschwerdezeile>> ListeAsync(bool auchErledigte = false, CancellationToken abbruch = default)
    {
        var alle = await VerwaltenAsync(abbruch);
        var ich = ausfuehrung.Person;
        var liste = await db.Q<Beschwerde>().Where(b => b.SchuleId == ausfuehrung.Schule && (alle || b.ZustaendigId == ich) && (auchErledigte || b.BeantwortetAm == null))
            .OrderBy(b => b.BeantwortetAm != null).ThenBy(b => b.Frist).Take(200).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(liste.Select(b => b.ZustaendigId).Distinct(), ausfuehrung.Heute, abbruch);
        return liste.Select(b => new Beschwerdezeile(b.Id, b.Eingang, b.Kanal, b.Absender, b.Betreff, b.Text, b.ZustaendigId,
            namen.TryGetValue(b.ZustaendigId, out var p) ? p.Anzeigename : "?", b.Frist, b.Antwort, b.BeantwortetAm)).ToList();
    }

    /// <summary>Überfällige Beschwerden für die Startseite der Schulleitung (Eskalation).</summary>
    public async Task<int> UeberfaelligAsync(CancellationToken abbruch = default)
    {
        if (!await VerwaltenAsync(abbruch))
        {
            return 0;
        }

        var heute = ausfuehrung.Heute;
        return await db.Q<Beschwerde>().CountAsync(b => b.SchuleId == ausfuehrung.Schule && b.BeantwortetAm == null && b.Frist < heute, abbruch);
    }

    /// <summary>Antwort festhalten (zuständige Person, Sekretariat oder Schulleitung); schließt die Aufgabe.</summary>
    public async Task BeantwortenAsync(Guid beschwerde, string antwort, CancellationToken abbruch = default)
    {
        var b = await LadenAsync(beschwerde, abbruch);
        if (string.IsNullOrWhiteSpace(antwort))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte die Antwort eintragen.");
        }

        if (b.BeantwortetAm is not null)
        {
            throw new FachlicherFehler("ERLEDIGT", "Diese Beschwerde ist schon beantwortet.");
        }

        b.Antwort = antwort.Trim();
        b.BeantwortetAm = ausfuehrung.Heute;
        var v = vorgaenge.Neu($"Beschwerde beantwortet: {b.Betreff}");
        vorgaenge.Bezug(v, "Beschwerde", b.Id);
        await aufgaben.AutomatischSchliessenAsync(v, "Beschwerde", b.Id, abbruch);
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Zuständigkeit ändern (Sekretariat, Schulleitung), etwa wenn die Beschwerde die zuständige Person selbst betrifft.</summary>
    public async Task UmverteilenAsync(Guid beschwerde, Guid zustaendig, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Beschwerden, Schulbereich, abbruch);
        var b = await LadenAsync(beschwerde, abbruch);
        if (zustaendig == Guid.Empty || zustaendig == b.ZustaendigId)
        {
            return;
        }

        b.ZustaendigId = zustaendig;
        var v = vorgaenge.Neu($"Beschwerde umverteilt: {b.Betreff}");
        vorgaenge.Bezug(v, "Beschwerde", b.Id);
        await aufgaben.AutomatischSchliessenAsync(v, "Beschwerde", b.Id, abbruch);
        await aufgaben.AnlegenAsync(v, "Beschwerde", $"Beschwerde:{b.Id:N}:{zustaendig:N}", "Beschwerde", b.Id, Rolle.Beschaeftigt, null, $"Beschwerde beantworten: {b.Betreff}",
            new DateTimeOffset(b.Frist.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero), "beschwerden", korbPersonId: zustaendig, abbruch: abbruch);
        await db.SaveChangesAsync(abbruch);
    }

    private async Task<Beschwerde> LadenAsync(Guid id, CancellationToken abbruch)
    {
        var b = await db.Q<Beschwerde>().SingleOrDefaultAsync(x => x.Id == id && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Beschwerde gibt es nicht.");
        if (b.ZustaendigId != ausfuehrung.Person && !(await rechte.PruefenAsync(Taetigkeit.Aendern, Datenkategorie.Beschwerden, Schulbereich, abbruch)).Erlaubt)
        {
            throw new FachlicherFehler("KEIN_RECHT", "Beantworten darf die zuständige Person, das Sekretariat oder die Schulleitung.");
        }

        return b;
    }

    /// <summary>Vorlage mit eingesetzter Frist.</summary>
    public static string Vorlage(Antwortvorlage v, DateOnly frist) => v.Text.Replace("{Frist}", frist.ToString("dd.MM.yyyy"), StringComparison.Ordinal);

    /// <summary>Zuständige oder Absender suchen (fehlertolerant).</summary>
    public async Task<IReadOnlyList<Personenkurz>> PersonenSuchenAsync(string text, bool beschaeftigte, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Beschwerden, Schulbereich, abbruch);
        return beschaeftigte
            ? await verzeichnis.BeschaeftigteSuchenAsync(ausfuehrung.Schule, text, ausfuehrung.Heute, 20, abbruch)
            : await verzeichnis.SuchenAsync(ausfuehrung.Schule, text, ausfuehrung.Heute, [Domain.Personen.Zugehoerigkeitsart.Sorgeberechtigt], 20, abbruch);
    }
}
