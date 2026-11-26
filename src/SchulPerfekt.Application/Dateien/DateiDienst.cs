using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Dateien;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;

namespace SchulPerfekt.Application.Dateien;

public sealed record Ordnerzeile(Guid Id, Ordnerart Art, string Name, Guid? ElternordnerId, bool Schreiben);

public sealed record Dateizeile(Guid Id, string Name, int Version, long Groesse, string Inhaltstyp, string Von, DateTimeOffset Geaendert, bool Geloescht, int AktiveLinks);

public sealed record Ordnerinhalt(Ordnerzeile Ordner, IReadOnlyList<Ordnerzeile> Unterordner, IReadOnlyList<Dateizeile> Dateien);

public sealed record Dateiabruf(string Name, string Inhaltstyp, byte[] Daten);

public sealed record Speicherstand(long Belegt, long Kontingent);

/// <summary>
/// Dateiablage (FA-1401, UC-1401): persönliche Ordner, Ordner je Lerngruppe und je Gruppe, Versionen, Papierkorb, Freigabelinks mit Ablauf,
/// Kontingent für persönliche Dateien. Wer lesen oder schreiben darf, folgt zur Laufzeit aus Mitgliedschaften und Rollen; Inhalte liegen
/// dedupliziert in der Datenbank und damit in jeder Sicherung. Eine Anbindung von Nextcloud über SSO bleibt möglich (⚑ offen).
/// </summary>
public sealed class DateiDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, StundenplanDienst plan, Personenverzeichnis verzeichnis)
{
    /// <summary>Kontingent persönlicher Dateien ⚑ (Vorgabe des Trägers prüfen): Beschäftigte 2 GB, alle anderen 500 MB.</summary>
    public const long KontingentBeschaeftigte = 2L * 1024 * 1024 * 1024;

    public const long KontingentSonst = 500L * 1024 * 1024;

    public const long HoechstGroesse = 100L * 1024 * 1024;

    public const int PapierkorbTage = 30;

    private sealed record Zugriff(Ordner Ordner, bool Lesen, bool Schreiben);

    private async Task<bool> BeschaeftigtAsync(CancellationToken abbruch) =>
        (await rechte.EigeneRollenAsync(abbruch)).Any(r => r.Rolle is Rolle.Lehrkraft or Rolle.Paedagogik or Rolle.Schulleitung or Rolle.Sekretariat or Rolle.Beschaeftigt);

    private async Task<Zugriff> ZugriffAsync(Ordner o, CancellationToken abbruch)
    {
        var ich = ausfuehrung.Person;
        switch (o.Art)
        {
            case Ordnerart.Persoenlich:
                return new(o, o.PersonId == ich, o.PersonId == ich);
            case Ordnerart.Lerngruppe:
            {
                var rollen = await rechte.EigeneRollenAsync(abbruch);
                var lehrend = rollen.Any(r => r.Rolle == Rolle.Schulleitung
                                              || r.Rolle is Rolle.Klassenleitung or Rolle.Unterrichtend && r.Bereich.Contains(o.LerngruppeId!.Value));
                var mitglied = (await plan.LerngruppenVonAsync(ich, ausfuehrung.Heute, abbruch)).Contains(o.LerngruppeId!.Value);
                return new(o, lehrend || mitglied, lehrend);
            }

            default:
            {
                var mitglied = await db.Gueltig<Gruppenmitgliedschaft>(ausfuehrung.Heute).AnyAsync(m => m.GruppeId == o.GruppeId && m.PersonId == ich, abbruch);
                return new(o, mitglied, mitglied);
            }
        }
    }

    private async Task<Zugriff> OrdnerAsync(Guid id, bool schreiben, CancellationToken abbruch)
    {
        var o = await db.Q<Ordner>().SingleOrDefaultAsync(x => x.Id == id && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Ordner gibt es nicht.");
        var z = await ZugriffAsync(o, abbruch);
        if (!z.Lesen || schreiben && !z.Schreiben)
        {
            throw new FachlicherFehler("KEIN_RECHT", o.Art switch
            {
                Ordnerart.Persoenlich => "Persönliche Ordner sieht nur ihre Besitzerin bzw. ihr Besitzer.",
                Ordnerart.Lerngruppe => schreiben && z.Lesen ? "In Ordnern einer Lerngruppe legen die Lehrkräfte der Gruppe ab; Mitglieder lesen." : "Nur für Mitglieder und Lehrkräfte der Lerngruppe.",
                _ => "Nur für Mitglieder der Gruppe.",
            });
        }

        return z;
    }

    /// <summary>Sichtbare Wurzelordner: der eigene persönliche (wird beim ersten Aufruf angelegt), Lerngruppen und Gruppen.</summary>
    public async Task<IReadOnlyList<Ordnerzeile>> WurzelnAsync(CancellationToken abbruch = default)
    {
        var ich = ausfuehrung.Person;
        var schule = ausfuehrung.Schule;
        if (!await db.Q<Ordner>().AnyAsync(o => o.SchuleId == schule && o.Art == Ordnerart.Persoenlich && o.PersonId == ich && o.ElternordnerId == null, abbruch))
        {
            var v = vorgaenge.Neu("Persönlicher Ordner angelegt");
            db.Add(new Ordner { SchuleId = schule, Art = Ordnerart.Persoenlich, Name = "Meine Dateien", PersonId = ich, VorgangId = v.Id });
            await db.SaveChangesAsync(abbruch);
        }

        var rollen = await rechte.EigeneRollenAsync(abbruch);
        var gruppen = (await plan.LerngruppenVonAsync(ich, ausfuehrung.Heute, abbruch))
            .Concat(rollen.Where(r => r.Rolle is Rolle.Klassenleitung or Rolle.Unterrichtend).SelectMany(r => r.Bereich)).Distinct().ToList();
        var lehrend = rollen.Where(r => r.Rolle is Rolle.Klassenleitung or Rolle.Unterrichtend).SelectMany(r => r.Bereich).ToHashSet();
        var namen = await db.Gueltig<Domain.Stundenplan.Lerngruppenangaben>(ausfuehrung.Heute).Where(a => gruppen.Contains(a.LerngruppeId))
            .ToDictionaryAsync(a => a.LerngruppeId, a => a.Name, abbruch);
        // Ordner je Lerngruppe entsteht, sobald eine Lehrkraft der Gruppe die Ablage öffnet
        var vorhanden = await db.Q<Ordner>().Where(o => o.SchuleId == schule && o.Art == Ordnerart.Lerngruppe && o.ElternordnerId == null && gruppen.Contains(o.LerngruppeId!.Value))
            .Select(o => o.LerngruppeId!.Value).ToListAsync(abbruch);
        var neu = lehrend.Where(g => namen.ContainsKey(g) && !vorhanden.Contains(g)).ToList();
        if (neu.Count > 0)
        {
            var v = vorgaenge.Neu("Ordner für Lerngruppen angelegt");
            foreach (var g in neu)
            {
                db.Add(new Ordner { SchuleId = schule, Art = Ordnerart.Lerngruppe, Name = namen[g], LerngruppeId = g, VorgangId = v.Id });
            }

            await db.SaveChangesAsync(abbruch);
        }

        var meineGruppen = await db.Gueltig<Gruppenmitgliedschaft>(ausfuehrung.Heute).Where(m => m.PersonId == ich).Select(m => m.GruppeId).ToListAsync(abbruch);
        var wurzeln = await db.Q<Ordner>().Where(o => o.SchuleId == schule && o.ElternordnerId == null
                                                      && (o.Art == Ordnerart.Persoenlich && o.PersonId == ich
                                                          || o.Art == Ordnerart.Lerngruppe && gruppen.Contains(o.LerngruppeId!.Value)
                                                          || o.Art == Ordnerart.Gruppe && meineGruppen.Contains(o.GruppeId!.Value)))
            .OrderBy(o => o.Art).ThenBy(o => o.Name).ToListAsync(abbruch);
        var liste = new List<Ordnerzeile>();
        foreach (var o in wurzeln)
        {
            var z = await ZugriffAsync(o, abbruch);
            liste.Add(new(o.Id, o.Art, o.Name, null, z.Schreiben));
        }

        return liste;
    }

    /// <summary>Gruppenordner anlegen (Mitglieder der Gruppe).</summary>
    public async Task<Guid> GruppenordnerAsync(Guid gruppeId, CancellationToken abbruch = default)
    {
        var g = await db.Q<ManuelleGruppe>().SingleOrDefaultAsync(x => x.Id == gruppeId && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Gruppe gibt es nicht.");
        if (!await db.Gueltig<Gruppenmitgliedschaft>(ausfuehrung.Heute).AnyAsync(m => m.GruppeId == g.Id && m.PersonId == ausfuehrung.Person, abbruch))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Einen Gruppenordner legen Mitglieder der Gruppe an.");
        }

        if (await db.Q<Ordner>().FirstOrDefaultAsync(o => o.Art == Ordnerart.Gruppe && o.GruppeId == g.Id && o.ElternordnerId == null, abbruch) is { } da)
        {
            return da.Id;
        }

        var v = vorgaenge.Neu("Gruppenordner angelegt");
        var o = new Ordner { SchuleId = ausfuehrung.Schule, Art = Ordnerart.Gruppe, Name = g.Name, GruppeId = g.Id, VorgangId = v.Id };
        db.Add(o);
        await db.SaveChangesAsync(abbruch);
        return o.Id;
    }

    public async Task<Guid> UnterordnerAsync(Guid ordnerId, string name, CancellationToken abbruch = default)
    {
        var z = await OrdnerAsync(ordnerId, true, abbruch);
        name = Name(name);
        if (await db.Q<Ordner>().AnyAsync(o => o.ElternordnerId == ordnerId && o.Name == name, abbruch))
        {
            throw new FachlicherFehler("NAME_VERGEBEN", $"Einen Ordner „{name}“ gibt es hier schon.");
        }

        var v = vorgaenge.Neu("Ordner angelegt");
        var o = new Ordner
        {
            SchuleId = ausfuehrung.Schule, Art = z.Ordner.Art, Name = name, ElternordnerId = ordnerId, PersonId = z.Ordner.PersonId, LerngruppeId = z.Ordner.LerngruppeId,
            GruppeId = z.Ordner.GruppeId, VorgangId = v.Id,
        };
        db.Add(o);
        await db.SaveChangesAsync(abbruch);
        return o.Id;
    }

    public async Task<Ordnerinhalt> InhaltAsync(Guid ordnerId, bool papierkorb = false, CancellationToken abbruch = default)
    {
        var z = await OrdnerAsync(ordnerId, false, abbruch);
        var unter = await db.Q<Ordner>().Where(o => o.ElternordnerId == ordnerId).OrderBy(o => o.Name).ToListAsync(abbruch);
        var dateien = await db.Q<Datei>().Where(d => d.OrdnerId == ordnerId && (papierkorb ? d.GeloeschtUm != null : d.GeloeschtUm == null)).OrderBy(d => d.Name).ToListAsync(abbruch);
        var ids = dateien.Select(d => d.Id).ToList();
        var versionen = await (from v in db.Q<Dateiversion>().Where(v => ids.Contains(v.DateiId))
                               join i in db.Q<Dateiinhalt>() on v.DateiinhaltId equals i.Id
                               select new { v.DateiId, v.Nummer, v.PersonId, v.Zeitpunkt, v.Inhaltstyp, i.Groesse }).ToListAsync(abbruch);
        var letzte = versionen.GroupBy(v => v.DateiId).ToDictionary(g => g.Key, g => g.MaxBy(v => v.Nummer)!);
        var jetzt = ausfuehrung.Jetzt;
        var links = await db.Q<Freigabelink>().Where(l => ids.Contains(l.DateiId) && l.WiderrufenUm == null && l.Ablauf > jetzt).GroupBy(l => l.DateiId)
            .ToDictionaryAsync(g => g.Key, g => g.Count(), abbruch);
        var namen = await verzeichnis.KurzAsync(letzte.Values.Select(v => v.PersonId).Distinct(), ausfuehrung.Heute, abbruch);
        return new Ordnerinhalt(new(z.Ordner.Id, z.Ordner.Art, z.Ordner.Name, z.Ordner.ElternordnerId, z.Schreiben),
            unter.Select(o => new Ordnerzeile(o.Id, o.Art, o.Name, o.ElternordnerId, z.Schreiben)).ToList(),
            dateien.Where(d => letzte.ContainsKey(d.Id)).Select(d =>
            {
                var l = letzte[d.Id];
                return new Dateizeile(d.Id, d.Name, l.Nummer, l.Groesse, l.Inhaltstyp, namen.TryGetValue(l.PersonId, out var p) ? p.Anzeigename : "–", l.Zeitpunkt, d.GeloeschtUm is not null,
                    links.GetValueOrDefault(d.Id));
            }).ToList());
    }

    /// <summary>Belegter Speicher in den eigenen persönlichen Ordnern (je Inhalt einmal gezählt) und Kontingent.</summary>
    public async Task<Speicherstand> SpeicherAsync(CancellationToken abbruch = default)
    {
        var ich = ausfuehrung.Person;
        var belegt = await (from o in db.Q<Ordner>().Where(o => o.SchuleId == ausfuehrung.Schule && o.Art == Ordnerart.Persoenlich && o.PersonId == ich)
                            join d in db.Q<Datei>() on o.Id equals d.OrdnerId
                            join v in db.Q<Dateiversion>() on d.Id equals v.DateiId
                            join i in db.Q<Dateiinhalt>() on v.DateiinhaltId equals i.Id
                            select new { i.Id, i.Groesse }).Distinct().SumAsync(x => (long?)x.Groesse, abbruch) ?? 0;
        return new(belegt, await BeschaeftigtAsync(abbruch) ? KontingentBeschaeftigte : KontingentSonst);
    }

    /// <summary>Hochladen: gleicher Name im Ordner = neue Version; persönliche Ordner prüfen das Kontingent.</summary>
    public async Task<Guid> HochladenAsync(Guid ordnerId, string name, byte[] daten, string inhaltstyp, CancellationToken abbruch = default)
    {
        var z = await OrdnerAsync(ordnerId, true, abbruch);
        name = Name(name);
        if (daten.Length == 0)
        {
            throw new FachlicherFehler("LEER", "Die Datei ist leer.");
        }

        if (daten.Length > HoechstGroesse)
        {
            throw new FachlicherFehler("ZU_GROSS", $"Dateien sind höchstens {HoechstGroesse / 1024 / 1024} MB groß.");
        }

        var pruefsumme = Convert.ToHexStringLower(SHA256.HashData(daten));
        var inhalt = await db.Q<Dateiinhalt>().FirstOrDefaultAsync(i => i.SchuleId == ausfuehrung.Schule && i.Pruefsumme == pruefsumme, abbruch);
        if (z.Ordner.Art == Ordnerart.Persoenlich && inhalt is null)
        {
            var stand = await SpeicherAsync(abbruch);
            if (stand.Belegt + daten.Length > stand.Kontingent)
            {
                throw new FachlicherFehler("KONTINGENT", $"Ihr Speicher ist voll ({stand.Belegt / 1024 / 1024} von {stand.Kontingent / 1024 / 1024} MB). Alte Versionen oder Dateien im Papierkorb endgültig löschen.");
            }
        }

        var vorgang = vorgaenge.Neu("Datei hochgeladen");
        if (inhalt is null)
        {
            inhalt = new Dateiinhalt { SchuleId = ausfuehrung.Schule, Pruefsumme = pruefsumme, Groesse = daten.Length, Daten = daten };
            db.Add(inhalt);
        }

        var datei = await db.Q<Datei>().FirstOrDefaultAsync(d => d.OrdnerId == ordnerId && d.Name == name, abbruch);
        var nummer = 1;
        if (datei is null)
        {
            datei = new Datei { OrdnerId = ordnerId, Name = name };
            db.Add(datei);
        }
        else
        {
            datei.GeloeschtUm = null;
            nummer = (await db.Q<Dateiversion>().Where(v => v.DateiId == datei.Id).MaxAsync(v => (int?)v.Nummer, abbruch) ?? 0) + 1;
        }

        db.Add(new Dateiversion
        {
            DateiId = datei.Id, Nummer = nummer, DateiinhaltId = inhalt.Id, Inhaltstyp = string.IsNullOrWhiteSpace(inhaltstyp) ? "application/octet-stream" : inhaltstyp,
            PersonId = ausfuehrung.Person, Zeitpunkt = ausfuehrung.Jetzt, VorgangId = vorgang.Id,
        });
        vorgaenge.Bezug(vorgang, nameof(Datei), datei.Id);
        await db.SaveChangesAsync(abbruch);
        return datei.Id;
    }

    private async Task<(Datei Datei, Zugriff Zugriff)> DateiAsync(Guid id, bool schreiben, CancellationToken abbruch)
    {
        var d = await db.Q<Datei>().SingleOrDefaultAsync(x => x.Id == id, abbruch) ?? throw new FachlicherFehler("UNBEKANNT", "Diese Datei gibt es nicht.");
        return (d, await OrdnerAsync(d.OrdnerId, schreiben, abbruch));
    }

    public async Task<Dateiabruf> HerunterladenAsync(Guid dateiId, int? version = null, CancellationToken abbruch = default)
    {
        var (d, _) = await DateiAsync(dateiId, false, abbruch);
        return await AbrufAsync(d, version, abbruch);
    }

    private async Task<Dateiabruf> AbrufAsync(Datei d, int? version, CancellationToken abbruch)
    {
        var v = await db.Q<Dateiversion>().Where(x => x.DateiId == d.Id && (version == null || x.Nummer == version)).OrderByDescending(x => x.Nummer).FirstOrDefaultAsync(abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Version gibt es nicht.");
        var daten = await db.Q<Dateiinhalt>().Where(i => i.Id == v.DateiinhaltId).Select(i => i.Daten).SingleAsync(abbruch);
        return new(d.Name, v.Inhaltstyp, daten);
    }

    public async Task<IReadOnlyList<(int Nummer, DateTimeOffset Zeitpunkt, string Von, long Groesse)>> VersionenAsync(Guid dateiId, CancellationToken abbruch = default)
    {
        var (d, _) = await DateiAsync(dateiId, false, abbruch);
        var liste = await (from v in db.Q<Dateiversion>().Where(v => v.DateiId == d.Id)
                           join i in db.Q<Dateiinhalt>() on v.DateiinhaltId equals i.Id
                           orderby v.Nummer descending
                           select new { v.Nummer, v.Zeitpunkt, v.PersonId, i.Groesse }).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(liste.Select(v => v.PersonId).Distinct(), ausfuehrung.Heute, abbruch);
        return liste.Select(v => (v.Nummer, v.Zeitpunkt, namen.TryGetValue(v.PersonId, out var p) ? p.Anzeigename : "–", v.Groesse)).ToList();
    }

    /// <summary>In den Papierkorb (wiederherstellbar bis zur Frist); Freigabelinks enden damit.</summary>
    public async Task LoeschenAsync(Guid dateiId, CancellationToken abbruch = default)
    {
        var (d, _) = await DateiAsync(dateiId, true, abbruch);
        var v = vorgaenge.Neu("Datei in den Papierkorb gelegt", Umkehrbarkeit.Umkehrbar);
        vorgaenge.Bezug(v, nameof(Datei), d.Id);
        d.GeloeschtUm = ausfuehrung.Jetzt;
        foreach (var l in await db.Q<Freigabelink>().Where(l => l.DateiId == d.Id && l.WiderrufenUm == null).ToListAsync(abbruch))
        {
            l.WiderrufenUm = ausfuehrung.Jetzt;
        }

        await db.SaveChangesAsync(abbruch);
    }

    public async Task WiederherstellenAsync(Guid dateiId, CancellationToken abbruch = default)
    {
        var (d, _) = await DateiAsync(dateiId, true, abbruch);
        var v = vorgaenge.Neu("Datei wiederhergestellt");
        vorgaenge.Bezug(v, nameof(Datei), d.Id);
        d.GeloeschtUm = null;
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Freigabelink mit Ablauf (höchstens 30 Tage); zurück kommt der Schlüssel – gespeichert wird nur sein Prüfwert.</summary>
    public async Task<string> LinkAsync(Guid dateiId, int tage, CancellationToken abbruch = default)
    {
        var (d, _) = await DateiAsync(dateiId, true, abbruch);
        if (d.GeloeschtUm is not null)
        {
            throw new FachlicherFehler("GELOESCHT", "Die Datei liegt im Papierkorb.");
        }

        var schluessel = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24));
        var v = vorgaenge.Neu("Freigabelink erzeugt", Umkehrbarkeit.NachAussenWirksam);
        vorgaenge.Bezug(v, nameof(Datei), d.Id);
        db.Add(new Freigabelink
        {
            DateiId = d.Id, SchluesselPruefwert = Pruefwert(schluessel), Ablauf = ausfuehrung.Jetzt.AddDays(Math.Clamp(tage, 1, 30)), PersonId = ausfuehrung.Person, VorgangId = v.Id,
        });
        await db.SaveChangesAsync(abbruch);
        return schluessel;
    }

    public async Task LinksWiderrufenAsync(Guid dateiId, CancellationToken abbruch = default)
    {
        var (d, _) = await DateiAsync(dateiId, true, abbruch);
        foreach (var l in await db.Q<Freigabelink>().Where(l => l.DateiId == d.Id && l.WiderrufenUm == null).ToListAsync(abbruch))
        {
            l.WiderrufenUm = ausfuehrung.Jetzt;
        }

        vorgaenge.Bezug(vorgaenge.Neu("Freigabelinks widerrufen"), nameof(Datei), d.Id);
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Abruf über einen Freigabelink (ohne Anmeldung); null, wenn abgelaufen, widerrufen oder unbekannt.</summary>
    public async Task<Dateiabruf?> LinkOeffnenAsync(string schluessel, CancellationToken abbruch = default)
    {
        var pw = Pruefwert(schluessel.Trim());
        var jetzt = ausfuehrung.Jetzt;
        var link = await db.Q<Freigabelink>().FirstOrDefaultAsync(l => l.SchluesselPruefwert == pw && l.WiderrufenUm == null && l.Ablauf > jetzt, abbruch);
        if (link is null)
        {
            return null;
        }

        var d = await db.Q<Datei>().SingleAsync(x => x.Id == link.DateiId, abbruch);
        return d.GeloeschtUm is null ? await AbrufAsync(d, null, abbruch) : null;
    }

    private static string Pruefwert(string schluessel) => Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(schluessel)));

    private static readonly char[] Verboten = "/\\:*?\"<>|".ToCharArray();

    private static string Name(string name)
    {
        name = (name ?? "").Trim();
        // keine Pfade (Path.GetFileName würde „../x“ stillschweigend kürzen) und keine unter Windows verbotenen Zeichen
        if (name.Length == 0 || name.Length > 200 || name.IndexOfAny(Verboten) >= 0 || name is "." or ".."
            || name.Any(char.IsControl))
        {
            throw new FachlicherFehler("NAME_UNGUELTIG", "Bitte einen gültigen Namen angeben (höchstens 200 Zeichen, ohne / \\ : * ? \" < > |).");
        }

        return name;
    }
}
