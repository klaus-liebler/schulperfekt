using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Klassenbuch;
using SchulPerfekt.Domain.Kommunikation;

namespace SchulPerfekt.Application.Kommunikation;

public sealed record Neuigkeitszeile(Guid Id, string Titel, string Text, DateTimeOffset Veroeffentlicht, bool Zurueckgezogen);

public sealed record Infozeile(Guid Id, string Titel, DateTimeOffset Beginn, string Ort, int Plaetze, int Angemeldet, IReadOnlyList<(string Name, string Email, int Personen)> Anmeldungen);

/// <summary>Öffentliche Ansicht eines Infoabends (ohne Anmeldedaten).</summary>
public sealed record Infoangebot(Guid Id, string Schule, string Titel, DateTimeOffset Beginn, string Ort, int FreiePlaetze);

/// <summary>
/// Öffentlichkeitsarbeit (Modul 30, erste Version): Neuigkeiten für Website und Feeds, öffentliche Feeds über eine geheime, widerrufbare Adresse
/// (RSS und JSON für Neuigkeiten, iCal für öffentliche Termine; FA-3001), Infoabende für künftige Familien mit öffentlicher Anmeldung und
/// Platzgrenze (FA-3002). Feeds enthalten nie Personendaten.
/// </summary>
public sealed class OeffentlichkeitDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte)
{
    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    public async Task<Guid> NeuigkeitAsync(string titel, string text, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Oeffentlichkeit, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(titel) || string.IsNullOrWhiteSpace(text))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte Titel und Text eintragen.");
        }

        var v = vorgaenge.Neu("Neuigkeit veröffentlicht");
        var n = new Neuigkeit { SchuleId = ausfuehrung.Schule, Titel = titel.Trim(), Text = text.Trim(), Veroeffentlicht = ausfuehrung.Jetzt, ErstelltVonId = ausfuehrung.Person, VorgangId = v.Id };
        db.Add(n);
        await db.SaveChangesAsync(abbruch);
        return n.Id;
    }

    public async Task ZurueckziehenAsync(Guid id, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Oeffentlichkeit, Schulbereich, abbruch);
        var n = await db.Q<Neuigkeit>().SingleOrDefaultAsync(x => x.Id == id && x.SchuleId == ausfuehrung.Schule && x.Zurueckgezogen == null, abbruch)
                ?? throw new FachlicherFehler("NICHT_GEFUNDEN", "Diese Neuigkeit ist schon zurückgezogen.");
        vorgaenge.Neu("Neuigkeit zurückgezogen");
        n.Zurueckgezogen = ausfuehrung.Jetzt;
        await db.SaveChangesAsync(abbruch);
    }

    public async Task<IReadOnlyList<Neuigkeitszeile>> NeuigkeitenAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Oeffentlichkeit, Schulbereich, abbruch);
        return await db.Q<Neuigkeit>().Where(n => n.SchuleId == ausfuehrung.Schule).OrderByDescending(n => n.Veroeffentlicht).Take(50)
            .Select(n => new Neuigkeitszeile(n.Id, n.Titel, n.Text, n.Veroeffentlicht, n.Zurueckgezogen != null)).ToListAsync(abbruch);
    }

    /// <summary>Ob eine Feedadresse aktiv ist (die Adresse selbst ist nur beim Anlegen sichtbar).</summary>
    public async Task<bool> FeedAktivAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Oeffentlichkeit, Schulbereich, abbruch);
        return await db.Q<Feedzugang>().AnyAsync(f => f.SchuleId == ausfuehrung.Schule && f.Widerrufen == null, abbruch);
    }

    /// <summary>Neue Feedadresse; eine bisherige wird widerrufen. Liefert die Adresse einmalig.</summary>
    public async Task<string> FeedNeuAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Oeffentlichkeit, Schulbereich, abbruch);
        var aktiv = await db.Q<Feedzugang>().Where(f => f.SchuleId == ausfuehrung.Schule && f.Widerrufen == null).ToListAsync(abbruch);
        vorgaenge.Neu(aktiv.Count > 0 ? "Feedadresse erneuert" : "Feedadresse angelegt");
        foreach (var a in aktiv)
        {
            a.Widerrufen = ausfuehrung.Jetzt;
        }

        var token = Pruefwerte.Code();
        db.Add(new Feedzugang { SchuleId = ausfuehrung.Schule, Pruefwert = Pruefwerte.Von(Encoding.UTF8.GetBytes(token)), Erstellt = ausfuehrung.Jetzt });
        await db.SaveChangesAsync(abbruch);
        return token;
    }

    /// <summary>Für öffentliche Abrufe: Schule zur Feedadresse setzen (Mandantenbindung) – null, wenn unbekannt oder widerrufen.</summary>
    public async Task<string?> SchuleZumTokenAsync(string token, CancellationToken abbruch = default)
    {
        var pw = Pruefwerte.Von(Encoding.UTF8.GetBytes(token));
        var z = await db.Q<Feedzugang>().SingleOrDefaultAsync(f => f.Pruefwert == pw && f.Widerrufen == null, abbruch);
        if (z is null)
        {
            return null;
        }

        ausfuehrung.AlsAutomatik(z.SchuleId, "Öffentlicher Feed");
        return await db.Gueltig<Domain.Mandanten.Schulangaben>(ausfuehrung.Heute).Where(s => s.SchuleId == z.SchuleId).Select(s => s.Name).FirstOrDefaultAsync(abbruch) ?? "Schule";
    }

    /// <summary>RSS 2.0 der Neuigkeiten (nach <see cref="SchuleZumTokenAsync"/>).</summary>
    public async Task<string> RssAsync(string schulname, string adresse, CancellationToken abbruch = default)
    {
        var liste = await db.Q<Neuigkeit>().Where(n => n.SchuleId == ausfuehrung.Schule && n.Zurueckgezogen == null).OrderByDescending(n => n.Veroeffentlicht).Take(20).ToListAsync(abbruch);
        var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<rss version=\"2.0\"><channel>");
        sb.Append($"<title>{WebUtility.HtmlEncode(schulname)} – Neuigkeiten</title><link>{WebUtility.HtmlEncode(adresse)}</link><description>Neuigkeiten aus SchulPerfekt</description>");
        foreach (var n in liste)
        {
            sb.Append($"<item><title>{WebUtility.HtmlEncode(n.Titel)}</title><description>{WebUtility.HtmlEncode(n.Text)}</description>")
              .Append($"<pubDate>{n.Veroeffentlicht.ToString("r", CultureInfo.InvariantCulture)}</pubDate><guid isPermaLink=\"false\">{n.Id}</guid></item>");
        }

        return sb.Append("</channel></rss>").ToString();
    }

    public async Task<IReadOnlyList<object>> NeuigkeitenOeffentlichAsync(CancellationToken abbruch = default) =>
        (await db.Q<Neuigkeit>().Where(n => n.SchuleId == ausfuehrung.Schule && n.Zurueckgezogen == null).OrderByDescending(n => n.Veroeffentlicht).Take(20)
            .Select(n => new { n.Titel, n.Text, n.Veroeffentlicht }).ToListAsync(abbruch)).Cast<object>().ToList();

    /// <summary>iCal der öffentlichen Termine: Veranstaltungen, die für das Foyer freigegeben sind, und Infoabende – nur Titel, Ort, Datum.</summary>
    public async Task<string> TermineIcalAsync(string schulname, CancellationToken abbruch = default)
    {
        var heute = ausfuehrung.Heute;
        var veranstaltungen = await db.Q<SchulischeVeranstaltung>().Where(v => v.SchuleId == ausfuehrung.Schule && v.Oeffentlich && v.GenehmigtDurchId != null && v.Bis >= heute.AddDays(-30))
            .ToListAsync(abbruch);
        var infos = await db.Q<Infoveranstaltung>().Where(i => i.SchuleId == ausfuehrung.Schule).ToListAsync(abbruch);
        var sb = new StringBuilder($"BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//SchulPerfekt//Oeffentlich//DE\r\nX-WR-CALNAME:{schulname}\r\n");
        foreach (var v in veranstaltungen)
        {
            sb.Append($"BEGIN:VEVENT\r\nUID:{v.Id}@schulperfekt\r\nDTSTART;VALUE=DATE:{v.Von:yyyyMMdd}\r\nDTEND;VALUE=DATE:{v.Bis.AddDays(1):yyyyMMdd}\r\nSUMMARY:{Ical(v.Bezeichnung)}\r\nLOCATION:{Ical(v.Ort)}\r\nEND:VEVENT\r\n");
        }

        foreach (var i in infos)
        {
            sb.Append($"BEGIN:VEVENT\r\nUID:{i.Id}@schulperfekt\r\nDTSTART:{i.Beginn.UtcDateTime:yyyyMMddTHHmmssZ}\r\nDTEND:{i.Beginn.UtcDateTime.AddHours(2):yyyyMMddTHHmmssZ}\r\nSUMMARY:{Ical(i.Titel)}\r\nLOCATION:{Ical(i.Ort)}\r\nEND:VEVENT\r\n");
        }

        return sb.Append("END:VCALENDAR\r\n").ToString();
    }

    private static string Ical(string s) => s.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\n", "\\n");

    // ---------- Infoabende ----------

    public async Task<Guid> InfoveranstaltungAsync(string titel, DateTimeOffset beginn, string ort, int plaetze, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Oeffentlichkeit, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(titel) || plaetze < 1 || beginn <= ausfuehrung.Jetzt)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte Titel, einen Termin in der Zukunft und mindestens einen Platz angeben.");
        }

        var v = vorgaenge.Neu("Infoabend angelegt");
        var i = new Infoveranstaltung { SchuleId = ausfuehrung.Schule, Titel = titel.Trim(), Beginn = beginn, Ort = ort.Trim(), Plaetze = plaetze, VorgangId = v.Id };
        db.Add(i);
        await db.SaveChangesAsync(abbruch);
        return i.Id;
    }

    public async Task<IReadOnlyList<Infozeile>> InfoveranstaltungenAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Oeffentlichkeit, Schulbereich, abbruch);
        var liste = await db.Q<Infoveranstaltung>().Where(i => i.SchuleId == ausfuehrung.Schule).OrderBy(i => i.Beginn).ToListAsync(abbruch);
        var ids = liste.Select(i => i.Id).ToList();
        var anmeldungen = await db.Q<Infoanmeldung>().Where(a => ids.Contains(a.InfoveranstaltungId)).OrderBy(a => a.Zeitpunkt).ToListAsync(abbruch);
        return liste.Select(i =>
        {
            var eigene = anmeldungen.Where(a => a.InfoveranstaltungId == i.Id).ToList();
            return new Infozeile(i.Id, i.Titel, i.Beginn, i.Ort, i.Plaetze, eigene.Sum(a => a.Personen), eigene.Select(a => (a.Name, a.Email, a.Personen)).ToList());
        }).ToList();
    }

    /// <summary>Öffentliches Angebot (nach <see cref="SchuleZumTokenAsync"/>): kommende Infoabende mit freien Plätzen.</summary>
    public async Task<IReadOnlyList<Infoangebot>> InfoangeboteAsync(string schulname, CancellationToken abbruch = default)
    {
        var jetzt = ausfuehrung.Jetzt;
        var liste = await db.Q<Infoveranstaltung>().Where(i => i.SchuleId == ausfuehrung.Schule && i.Beginn > jetzt).OrderBy(i => i.Beginn).ToListAsync(abbruch);
        var ids = liste.Select(i => i.Id).ToList();
        var belegt = await db.Q<Infoanmeldung>().Where(a => ids.Contains(a.InfoveranstaltungId)).GroupBy(a => a.InfoveranstaltungId)
            .Select(g => new { g.Key, Summe = g.Sum(a => a.Personen) }).ToDictionaryAsync(x => x.Key, x => x.Summe, abbruch);
        return liste.Select(i => new Infoangebot(i.Id, schulname, i.Titel, i.Beginn, i.Ort, Math.Max(0, i.Plaetze - belegt.GetValueOrDefault(i.Id)))).ToList();
    }

    /// <summary>Öffentliche Anmeldung (ohne Konto) mit Platzgrenze; doppelte Anmeldung mit derselben E-Mail wird zusammengeführt.</summary>
    public async Task AnmeldenAsync(Guid veranstaltung, string name, string email, int personen, CancellationToken abbruch = default)
    {
        if (string.IsNullOrWhiteSpace(name) || !email.Contains('@') || personen is < 1 or > 6)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte Name, E-Mail-Adresse und 1 bis 6 Personen angeben.");
        }

        var i = await db.Q<Infoveranstaltung>().SingleOrDefaultAsync(x => x.Id == veranstaltung && x.SchuleId == ausfuehrung.Schule && x.Beginn > ausfuehrung.Jetzt, abbruch)
                ?? throw new FachlicherFehler("NICHT_GEFUNDEN", "Diese Veranstaltung gibt es nicht (mehr).");
        var vorhanden = await db.Q<Infoanmeldung>().Where(a => a.InfoveranstaltungId == i.Id).ToListAsync(abbruch);
        var gleiche = vorhanden.FirstOrDefault(a => string.Equals(a.Email, email.Trim(), StringComparison.OrdinalIgnoreCase));
        var belegt = vorhanden.Where(a => a != gleiche).Sum(a => a.Personen);
        if (belegt + personen > i.Plaetze)
        {
            throw new FachlicherFehler("AUSGEBUCHT", $"Leider sind nur noch {Math.Max(0, i.Plaetze - belegt)} Plätze frei.");
        }

        if (gleiche is not null)
        {
            gleiche.Personen = personen;
            gleiche.Name = name.Trim();
        }
        else
        {
            db.Add(new Infoanmeldung { InfoveranstaltungId = i.Id, Name = name.Trim(), Email = email.Trim(), Personen = personen, Zeitpunkt = ausfuehrung.Jetzt });
        }

        await db.SaveChangesAsync(abbruch);
    }
}
