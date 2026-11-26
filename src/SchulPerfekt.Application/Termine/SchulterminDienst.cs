using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Klassenbuch;
using SchulPerfekt.Domain.Leistung;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Termine;

namespace SchulPerfekt.Application.Termine;

public sealed record Terminangaben(string Titel, DateOnly Tag, DateOnly? BisTag, TimeOnly? Beginn, TimeOnly? Ende, string? Ort, Terminzielgruppe Zielgruppe, Guid? LerngruppeId,
    bool Oeffentlich);

/// <summary>Eintrag im Kalender: Schultermin, genehmigte Veranstaltung oder Sitzung, zu der man eingeladen ist.</summary>
public sealed record Kalendereintrag(string Art, Guid Id, string Titel, DateOnly Tag, DateOnly BisTag, TimeOnly? Beginn, TimeOnly? Ende, string? Ort, string Fuer, bool Aenderbar);

/// <summary>
/// Schulterminkalender (UC-901, FA-901): Termine mit Zielgruppe, Konfliktprüfung beim Anlegen (unterrichtsfreie Tage, Klassenarbeiten,
/// Veranstaltungen, andere Termine derselben Zielgruppe – genannt, nicht verboten), Kalender je Person aus Terminen, genehmigten Veranstaltungen
/// und Sitzungen, iCal für das persönliche Abo (FA-307).
/// </summary>
public sealed class SchulterminDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, StundenplanDienst plan,
    Personenverzeichnis verzeichnis, Familienmodell familie)
{
    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    public async Task<(Guid Id, IReadOnlyList<string> Konflikte)> AnlegenAsync(Terminangaben t, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Termine, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(t.Titel))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte einen Titel angeben.");
        }

        if (t.BisTag < t.Tag || (t.BisTag ?? t.Tag) == t.Tag && t.Ende < t.Beginn || t.Zielgruppe == Terminzielgruppe.Lerngruppe && t.LerngruppeId is null)
        {
            throw new FachlicherFehler("ANGABE_UNGUELTIG", "Bitte Zeitraum und Zielgruppe prüfen (bei „eine Klasse“ die Klasse wählen).");
        }

        var konflikte = await KonflikteAsync(t, abbruch);
        var termin = new Schultermin
        {
            SchuleId = ausfuehrung.Schule, Titel = t.Titel.Trim(), Tag = t.Tag, BisTag = t.BisTag == t.Tag ? null : t.BisTag, Beginn = t.Beginn, Ende = t.Ende,
            Ort = string.IsNullOrWhiteSpace(t.Ort) ? null : t.Ort.Trim(), Zielgruppe = t.Zielgruppe,
            LerngruppeId = t.Zielgruppe == Terminzielgruppe.Lerngruppe ? t.LerngruppeId : null, Oeffentlich = t.Oeffentlich, ErstelltVonId = ausfuehrung.Person,
        };
        db.Add(termin);
        vorgaenge.Neu($"Termin angelegt: {termin.Titel}");
        await db.SaveChangesAsync(abbruch);
        return (termin.Id, konflikte);
    }

    public async Task LoeschenAsync(Guid id, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Termine, Schulbereich, abbruch);
        var t = await db.Q<Schultermin>().SingleOrDefaultAsync(x => x.Id == id && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Termin gibt es nicht.");
        db.Remove(t);
        vorgaenge.Neu($"Termin gelöscht: {t.Titel}");
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Konflikte eines geplanten Termins (FA-901), als Hinweise.</summary>
    public async Task<IReadOnlyList<string>> KonflikteAsync(Terminangaben t, CancellationToken abbruch = default)
    {
        var hinweise = new List<string>();
        var bis = t.BisTag ?? t.Tag;
        for (var tag = t.Tag; tag <= bis; tag = tag.AddDays(1))
        {
            var k = await plan.KalendertagAsync(ausfuehrung.Schule, tag, t.LerngruppeId, abbruch);
            if (!k.Unterricht && tag.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            {
                hinweise.Add($"{tag:dd.MM.}: {k.Bezeichnung}");
            }
        }

        var gruppen = t.LerngruppeId is { } g ? [g] : (List<Guid>)[];
        var arbeiten = await db.Q<Leistungsnachweis>().Where(l => l.SchuleId == ausfuehrung.Schule && l.Datum >= t.Tag && l.Datum <= bis
                                                                  && (gruppen.Count == 0 || gruppen.Contains(l.LerngruppeId))).CountAsync(abbruch);
        if (arbeiten > 0 && t.Zielgruppe is Terminzielgruppe.Lerngruppe or Terminzielgruppe.Schueler or Terminzielgruppe.Alle)
        {
            hinweise.Add($"{arbeiten} Klassenarbeit(en) bzw. Leistungsnachweis(e) im Zeitraum");
        }

        var veranstaltungen = await db.Q<SchulischeVeranstaltung>().Where(v => v.SchuleId == ausfuehrung.Schule && v.Von <= bis && v.Bis >= t.Tag
                                                                               && (gruppen.Count == 0 || v.LerngruppeId == null || gruppen.Contains(v.LerngruppeId.Value)))
            .Select(v => v.Bezeichnung).ToListAsync(abbruch);
        hinweise.AddRange(veranstaltungen.Select(v => $"Veranstaltung: {v}"));
        var andere = await db.Q<Schultermin>().Where(x => x.SchuleId == ausfuehrung.Schule && x.Tag <= bis && (x.BisTag ?? x.Tag) >= t.Tag
                                                          && (x.Zielgruppe == t.Zielgruppe || x.Zielgruppe == Terminzielgruppe.Alle || t.Zielgruppe == Terminzielgruppe.Alle))
            .Select(x => x.Titel).ToListAsync(abbruch);
        hinweise.AddRange(andere.Select(a => $"anderer Termin: {a}"));
        return hinweise;
    }

    /// <summary>Was die angemeldete Person sieht: Termine ihrer Zielgruppen, genehmigte Veranstaltungen ihrer Klassen bzw. Kinder, ihre Sitzungen.</summary>
    public async Task<IReadOnlyList<Kalendereintrag>> KalenderAsync(DateOnly von, DateOnly bis, CancellationToken abbruch = default) =>
        await KalenderFuerAsync(ausfuehrung.Person, von, bis, abbruch);

    private async Task<IReadOnlyList<Kalendereintrag>> KalenderFuerAsync(Guid person, DateOnly von, DateOnly bis, CancellationToken abbruch)
    {
        var heute = ausfuehrung.Heute;
        var rollen = await rechte.RollenAsync(person, ausfuehrung.Schule, heute, abbruch);
        var beschaeftigt = rollen.Any(r => r.Rolle is Rolle.Lehrkraft or Rolle.Paedagogik or Rolle.Beschaeftigt or Rolle.Schulleitung or Rolle.Sekretariat);
        var eltern = rollen.Any(r => r.Rolle == Rolle.Sorgeberechtigt);
        var schueler = rollen.Any(r => r.Rolle == Rolle.Schueler);
        var aendern = rollen.Any(r => Berechtigungen.Erlaubt(r.Rolle, Datenkategorie.Termine, Taetigkeit.Aendern));
        var kinder = eltern ? await familie.KinderVonAsync(person, Befugnis.Auskunft, heute, abbruch) : [];
        var personen = kinder.Append(person).ToList();
        var klassen = (await verzeichnis.KlassenAsync(personen, heute, abbruch)).Values.Select(k => k.Id).Where(k => k != Guid.Empty).ToHashSet();
        foreach (var r in rollen.Where(r => r.Rolle is Rolle.Klassenleitung or Rolle.Unterrichtend))
        {
            klassen.UnionWith(r.Bereich);
        }

        var termine = await db.Q<Schultermin>().Where(t => t.SchuleId == ausfuehrung.Schule && t.Tag <= bis && (t.BisTag ?? t.Tag) >= von).ToListAsync(abbruch);
        var sichtbar = termine.Where(t => aendern || t.Zielgruppe switch
        {
            Terminzielgruppe.Alle => true,
            Terminzielgruppe.Kollegium => beschaeftigt,
            Terminzielgruppe.Eltern => eltern || beschaeftigt,
            Terminzielgruppe.Schueler => schueler || eltern || beschaeftigt,
            Terminzielgruppe.Lerngruppe => t.LerngruppeId is { } g && klassen.Contains(g),
            _ => false,
        });
        var namen = await db.Gueltig<Domain.Stundenplan.Lerngruppenangaben>(heute).ToDictionaryAsync(a => a.LerngruppeId, a => a.Name, abbruch);
        var liste = sichtbar.Select(t => new Kalendereintrag("Termin", t.Id, t.Titel, t.Tag, t.BisTag ?? t.Tag, t.Beginn, t.Ende, t.Ort,
            t.Zielgruppe == Terminzielgruppe.Lerngruppe ? namen.GetValueOrDefault(t.LerngruppeId!.Value, "Klasse") : t.Zielgruppe.Anzeigetext(), aendern)).ToList();

        var veranstaltungen = await db.Q<SchulischeVeranstaltung>().Where(v => v.SchuleId == ausfuehrung.Schule && v.GenehmigtDurchId != null && v.Von <= bis && v.Bis >= von)
            .ToListAsync(abbruch);
        liste.AddRange(veranstaltungen.Where(v => beschaeftigt || v.LerngruppeId is null || klassen.Contains(v.LerngruppeId.Value))
            .Select(v => new Kalendereintrag("Veranstaltung", v.Id, v.Bezeichnung, v.Von, v.Bis, null, null, v.Ort,
                v.LerngruppeId is { } g ? namen.GetValueOrDefault(g, "Klasse") : "Schule", false)));

        var vonZeit = Schulzeit.AlsUtc(von, TimeOnly.MinValue);
        var bisZeit = Schulzeit.AlsUtc(bis.AddDays(1), TimeOnly.MinValue);
        var sitzungen = await (from s in db.Q<Sitzung>()
                               join t in db.Q<Sitzungsteilnahme>() on s.Id equals t.SitzungId
                               where s.SchuleId == ausfuehrung.Schule && t.PersonId == person && s.EingeladenAm != null && s.Beginn >= vonZeit && s.Beginn < bisZeit
                               select s).Distinct().ToListAsync(abbruch);
        liste.AddRange(sitzungen.Select(s =>
        {
            var lokal = Schulzeit.Lokal(s.Beginn);
            return new Kalendereintrag("Sitzung", s.Id, s.Titel, DateOnly.FromDateTime(lokal), DateOnly.FromDateTime(lokal), TimeOnly.FromDateTime(lokal), null, s.Ort,
                s.Art.Anzeigetext(), false);
        }));
        return liste.OrderBy(e => e.Tag).ThenBy(e => e.Beginn).ToList();
    }

    /// <summary>VEVENTs der nächsten 120 Tage für das persönliche Kalenderabo (ohne Begründungen, nur Titel, Ort und Zeit).</summary>
    public async Task<string> ICalEintraegeAsync(Guid person, CancellationToken abbruch = default)
    {
        var sb = new StringBuilder();
        foreach (var e in await KalenderFuerAsync(person, ausfuehrung.Heute, ausfuehrung.Heute.AddDays(120), abbruch))
        {
            sb.Append(CultureInfo.InvariantCulture, $"BEGIN:VEVENT\r\nUID:{e.Id}@schulperfekt\r\nDTSTAMP:{ausfuehrung.Jetzt:yyyyMMddTHHmmssZ}\r\n");
            if (e.Beginn is { } b)
            {
                var ende = e.Ende ?? b.AddHours(2);
                sb.Append(CultureInfo.InvariantCulture, $"DTSTART:{Schulzeit.AlsUtc(e.Tag, b):yyyyMMddTHHmmssZ}\r\nDTEND:{Schulzeit.AlsUtc(e.BisTag, ende):yyyyMMddTHHmmssZ}\r\n");
            }
            else
            {
                sb.Append(CultureInfo.InvariantCulture, $"DTSTART;VALUE=DATE:{e.Tag:yyyyMMdd}\r\nDTEND;VALUE=DATE:{e.BisTag.AddDays(1):yyyyMMdd}\r\n");
            }

            sb.Append($"SUMMARY:{e.Titel.Replace(",", "\\,", StringComparison.Ordinal)}\r\n");
            if (e.Ort is { Length: > 0 } o)
            {
                sb.Append($"LOCATION:{o.Replace(",", "\\,", StringComparison.Ordinal)}\r\n");
            }

            sb.Append("END:VEVENT\r\n");
        }

        return sb.ToString();
    }
}
