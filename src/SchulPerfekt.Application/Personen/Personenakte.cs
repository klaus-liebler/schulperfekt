using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Application.Personen;

public sealed record Klassenzeile(Guid Id, string Name, int? Jahrgang, int Anzahl, string? Klassenleitung);

public sealed record Sorgezeile(Guid SorgebeziehungId, string Name, Guid? PersonId, string Art, IReadOnlyList<string> Befugnisse, bool Besonderheit, string? SperreDetails,
    bool HatKonto);

/// <summary>Wohnen des Kindes je Haushalt; mehrere Haushalte = Wechselmodell (FK-02). Anschrift nur mit Recht auf Kontaktdaten.</summary>
public sealed record Wohnzeile(string Haushalt, string? Anschrift, bool Hauptwohnung, IReadOnlyList<string> Erwachsene, bool HeuteZustaendig);

/// <summary>
/// Notfallkontakt (NFA-21): immer alle hinterlegten Personen mit Telefonnummern; „laut Wechselmodell heute zuständig“ wird nur hervorgehoben,
/// Sperren werden als Warnung gezeigt, nie ausgeblendet.
/// </summary>
public sealed record Notfallzeile(string Name, string Funktion, IReadOnlyList<string> Telefon, bool HeuteZustaendig, string? Warnung);

public sealed record Merkmalzeile(Guid MerkmalartId, string Name, string? Wert, Werttyp Werttyp, bool Pflicht, IReadOnlyList<string> Auswahl, bool Besonders);

/// <summary>Personenakte zum Stichtag, gefiltert nach Rechten (FK-02 „Rollen und Rechte“; Sperren nur als Hinweis, R2).</summary>
public sealed record Akte(
    Personenkurz Person,
    string? Geschlecht,
    IReadOnlyList<string> Zugehoerigkeiten,
    IReadOnlyList<Merkmalzeile> Merkmale,
    IReadOnlyList<Sorgezeile> Sorge,
    IReadOnlyList<(string Name, string Funktion)> Bezugspersonen,
    IReadOnlyList<(Guid Id, string Name, string Begruendung)> Geschwister,
    IReadOnlyList<(Guid Id, string Name, string Grund)> Geschwistervorschlaege,
    IReadOnlyList<string> Anschriften,
    IReadOnlyList<Wohnzeile> Wohnen,
    string? Wechselrhythmus,
    string? HeuteZustaendig,
    IReadOnlyList<Notfallzeile> Notfall,
    IReadOnlyList<(string Art, string Wert)> Kontakt,
    (string Benutzername, string Status)? Konto,
    Guid? KontoId,
    bool DarfFamilieAendern,
    bool DarfStammdatenAendern,
    bool Besonderheit);

public sealed class Personenakte(Datenbank db, Ausfuehrung ausfuehrung, Rechtepruefer rechte, Familienmodell familie, Personenverzeichnis verzeichnis)
{
    public async Task<IReadOnlyList<Klassenzeile>> KlassenAsync(CancellationToken abbruch = default)
    {
        var tag = ausfuehrung.Heute;
        var klassen = await (from g in db.Q<Lerngruppe>()
                             join a in db.Gueltig<Lerngruppenangaben>(tag) on g.Id equals a.LerngruppeId
                             where g.SchuleId == ausfuehrung.Schule && g.Art == Lerngruppenart.Klasse
                             orderby a.Jahrgang, a.Name
                             select new { g.Id, a.Name, a.Jahrgang }).ToListAsync(abbruch);
        var ids = klassen.Select(k => k.Id).ToList();
        var anzahl = await db.Gueltig<Lerngruppenmitgliedschaft>(tag).Where(m => ids.Contains(m.LerngruppeId)).GroupBy(m => m.LerngruppeId)
            .Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, abbruch);
        var leitungen = await db.Gueltig<Klassenleitung>(tag).Where(k => ids.Contains(k.KlasseId) && k.Funktion == Klassenleitungsfunktion.Leitung).ToListAsync(abbruch);
        var kuerzel = await verzeichnis.KuerzelAsync(ausfuehrung.Schule, tag, abbruch);
        return klassen.Select(k => new Klassenzeile(k.Id, k.Name, k.Jahrgang, anzahl.GetValueOrDefault(k.Id),
            leitungen.Any(l => l.KlasseId == k.Id)
                ? string.Join(" / ", leitungen.Where(l => l.KlasseId == k.Id).Select(l => kuerzel.GetValueOrDefault(l.PersonId) ?? "?").Order(StringComparer.Ordinal))
                : null)).ToList();
    }

    public async Task<IReadOnlyList<Personenkurz>> MitgliederAsync(Guid lerngruppeId, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Stammdaten, new Gegenstandsbereich(ausfuehrung.Schule, [lerngruppeId]), abbruch);
        var ids = await db.Gueltig<Lerngruppenmitgliedschaft>(ausfuehrung.Heute).Where(m => m.LerngruppeId == lerngruppeId).Select(m => m.PersonId).ToListAsync(abbruch);
        var kurz = await verzeichnis.KurzAsync(ids, ausfuehrung.Heute, abbruch);
        return kurz.Values.OrderBy(k => k.Nachname, StringComparer.Create(new System.Globalization.CultureInfo("de-DE"), true)).ThenBy(k => k.Vorname).ToList();
    }

    public async Task<IReadOnlyList<Personenkurz>> SuchenAsync(string text, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Stammdaten, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        return await verzeichnis.SuchenAsync(ausfuehrung.Schule, text, ausfuehrung.Heute, 40, abbruch);
    }

    /// <summary>Nur Schülerinnen und Schüler (fehlertolerant), z. B. für Bescheinigungen und Krankmeldungen am Telefon.</summary>
    public async Task<IReadOnlyList<Personenkurz>> SchuelerSuchenAsync(string text, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Stammdaten, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        return await verzeichnis.SuchenAsync(ausfuehrung.Schule, text, ausfuehrung.Heute, [Domain.Personen.Zugehoerigkeitsart.Schueler], 20, abbruch);
    }

    public async Task<Akte> AkteAsync(Guid personId, CancellationToken abbruch = default)
    {
        var tag = ausfuehrung.Heute;
        var kurz = await verzeichnis.KurzAsync(personId, tag, abbruch);
        var bereich = new Gegenstandsbereich(ausfuehrung.Schule, kurz.KlasseId is { } k ? [k] : null, personId);
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Stammdaten, bereich, abbruch);
        var darfFamilie = (await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Familie, bereich, abbruch)).Erlaubt;
        var darfSperren = (await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Sperren, bereich, abbruch)).Erlaubt;
        var darfKontakt = (await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Kontakt, bereich, abbruch)).Erlaubt;
        var darfAendern = (await rechte.PruefenAsync(Taetigkeit.Aendern, Datenkategorie.Stammdaten, bereich, abbruch)).Erlaubt;
        var darfFamilieAendern = (await rechte.PruefenAsync(Taetigkeit.Aendern, Datenkategorie.Familie, bereich, abbruch)).Erlaubt;
        var darfBesonders = (await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Gesundheit, bereich, abbruch)).Erlaubt;

        var kern = await db.Gueltig<Personenkern>(tag).SingleOrDefaultAsync(x => x.PersonId == personId, abbruch);
        var zug = await db.Gueltig<Zugehoerigkeit>(tag).Where(z => z.PersonId == personId && z.SchuleId == ausfuehrung.Schule).ToListAsync(abbruch);
        var arten = await db.Q<Merkmalart>().OrderBy(m => m.Name).ToListAsync(abbruch);
        var auswahl = await db.Q<Merkmalauswahl>().ToListAsync(abbruch);
        var werte = await db.Gueltig<Merkmal>(tag).Where(m => m.PersonId == personId).ToListAsync(abbruch);
        var merkmale = arten.Where(a => a.Schutzstufe != Schutzstufe.Besonders || darfBesonders)
            .Select(a => new Merkmalzeile(a.Id, a.Name, werte.FirstOrDefault(w => w.MerkmalartId == a.Id)?.Wert, a.Werttyp, a.PflichtFuerSchueler,
                auswahl.Where(x => x.MerkmalartId == a.Id).Select(x => x.Text).ToList(), a.Schutzstufe == Schutzstufe.Besonders)).ToList();

        var sorge = new List<Sorgezeile>();
        var besonderheit = await db.Gueltig<Sperre>(tag).AnyAsync(s => s.KindId == personId, abbruch);
        if (darfFamilie || darfKontakt)
        {
            var staende = await familie.SorgeAsync(personId, tag, abbruch);
            var namen = await verzeichnis.KurzAsync(staende.Where(s => s.PersonId is not null).Select(s => s.PersonId!.Value), tag, abbruch);
            var orgs = await db.Gueltig<Organisationsangaben>(tag).ToDictionaryAsync(o => o.OrganisationId, o => o.Name, abbruch);
            var sperren = darfSperren ? await db.Gueltig<Sperre>(tag).Where(s => s.KindId == personId).ToListAsync(abbruch) : [];
            var konten = await db.Q<Konto>().Select(k => k.PersonId).ToListAsync(abbruch);
            foreach (var s in staende)
            {
                var name = s.PersonId is { } p ? namen[p].Anzeigename : s.OrganisationId is { } o ? orgs.GetValueOrDefault(o, "Organisation") : "?";
                var details = sperren.Where(x => x.GesperrtePersonId == s.PersonId).Select(x => $"{x.Art.Anzeigetext()} ({x.Aktenzeichen}, seit {x.GueltigVon:dd.MM.yyyy})").ToList();
                sorge.Add(new Sorgezeile(s.SorgebeziehungId, name, s.PersonId, Befugnisregel.Text((SorgeartRegel)s.Art),
                    s.Befugnisse.Select(b => b.ToString()).ToList(), s.Sperren.Count > 0, details.Count > 0 ? string.Join("; ", details) : null,
                    s.PersonId is { } pid && konten.Contains(pid)));
            }
        }

        var bezug = darfFamilie ? await db.Gueltig<Bezugsperson>(tag).Where(b => b.KindId == personId).OrderBy(b => b.Reihenfolge).ToListAsync(abbruch) : [];
        var bezugNamen = await verzeichnis.KurzAsync(bezug.Select(b => b.PersonId), tag, abbruch);
        var geschwister = darfFamilie ? await familie.GeschwisterAsync(personId, tag, null, abbruch) : [];
        var vorschlaege = darfFamilieAendern ? await familie.GeschwistervorschlaegeAsync(personId, tag, abbruch) : [];
        var gNamen = await verzeichnis.KurzAsync(geschwister.Select(g => g.GeschwisterId).Concat(vorschlaege.Select(v => v.KindB)), tag, abbruch);
        var mitgliedschaften = await db.Gueltig<Haushaltsmitgliedschaft>(tag).Where(h => h.PersonId == personId).ToListAsync(abbruch);
        var haushalte = mitgliedschaften.Select(h => h.HaushaltId).ToList();
        var adressen = darfKontakt ? await db.Gueltig<Anschrift>(tag).Where(a => a.HaushaltId != null && haushalte.Contains(a.HaushaltId.Value)).ToListAsync(abbruch) : [];
        var anschriften = adressen.Select(a => a.Einzeilig).ToList();
        var wohnen = new List<Wohnzeile>();
        string? rhythmusText = null, heuteZustaendig = null;
        var notfall = new List<Notfallzeile>();
        if (darfFamilie || darfKontakt)
        {
            var bezeichnungen = await db.Q<Haushalt>().Where(h => haushalte.Contains(h.Id)).ToDictionaryAsync(h => h.Id, h => h.Bezeichnung, abbruch);
            var erwachsene = await db.Gueltig<Haushaltsmitgliedschaft>(tag).Where(h => haushalte.Contains(h.HaushaltId) && h.Rolle == Haushaltsrolle.Erwachsen).ToListAsync(abbruch);
            var erwNamen = await verzeichnis.KurzAsync(erwachsene.Select(e => e.PersonId), tag, abbruch);
            var zustaendig = await familie.ZustaendigAsync(personId, tag, abbruch);
            rhythmusText = await familie.RhythmusTextAsync(personId, tag, bezeichnungen, abbruch);
            wohnen.AddRange(mitgliedschaften.OrderByDescending(m => m.Hauptwohnung).Select(m => new Wohnzeile(bezeichnungen.GetValueOrDefault(m.HaushaltId, "Haushalt"),
                adressen.FirstOrDefault(a => a.HaushaltId == m.HaushaltId)?.Einzeilig, m.Hauptwohnung,
                erwachsene.Where(e => e.HaushaltId == m.HaushaltId).Select(e => erwNamen[e.PersonId].Anzeigename).ToList(), zustaendig?.HaushaltId == m.HaushaltId)));

            // Notfallkontakte (NFA-21): alle Sorgeberechtigten und alle Bezugspersonen, nie gefiltert
            var alleSorge = await db.Q<Sorgebeziehung>().Where(s => s.KindId == personId && s.PersonId != null).Select(s => s.PersonId!.Value).ToListAsync(abbruch);
            var alleBezug = await db.Gueltig<Bezugsperson>(tag).Where(b => b.KindId == personId).OrderBy(b => b.Reihenfolge).ToListAsync(abbruch);
            var personen = alleSorge.Concat(alleBezug.Select(b => b.PersonId)).Distinct().ToList();
            var pNamen = await verzeichnis.KurzAsync(personen, tag, abbruch);
            var telefone = darfKontakt ? (await db.Gueltig<Kontaktweg>(tag).Where(k => personen.Contains(k.PersonId) && k.Art != Kontaktart.Mail).ToListAsync(abbruch))
                .OrderByDescending(k => k.Verwendung == Kontaktverwendung.Notfall).ThenBy(k => k.Art).ToLookup(k => k.PersonId, k => k.Wert) : null;
            var alleSperren = await db.Gueltig<Sperre>(tag).Where(s => s.KindId == personId).ToListAsync(abbruch);
            if (zustaendig is not null)
            {
                heuteZustaendig = $"{string.Join(" und ", zustaendig.Erwachsene.Where(pNamen.ContainsKey).Select(e => pNamen[e].Anzeigename))} ({zustaendig.Grundlage})";
            }

            foreach (var p in personen)
            {
                var funktion = alleSorge.Contains(p) ? "sorgeberechtigt" : alleBezug.First(b => b.PersonId == p).Funktion.Anzeigetext();
                var sperre = alleSorge.Contains(p) ? alleSperren.FirstOrDefault(s => s.GesperrtePersonId == p) : null;
                var warnung = sperre is null ? null : darfSperren ? $"{sperre.Art.Anzeigetext()} – beachten" : "Besonderheit – vor Kontakt Sekretariat oder Schulleitung fragen";
                notfall.Add(new Notfallzeile(pNamen[p].Anzeigename, funktion, telefone is null ? [] : telefone[p].ToList(), zustaendig?.Erwachsene.Contains(p) == true, warnung));
            }
        }

        var kontakt = darfKontakt ? (await db.Gueltig<Kontaktweg>(tag).Where(k => k.PersonId == personId).OrderBy(k => k.Art).ToListAsync(abbruch)).Select(k => (k.Art.Anzeigetext(), k.Wert)).ToList() : [];
        var konto = await db.Q<Konto>().SingleOrDefaultAsync(k => k.PersonId == personId, abbruch);
        var status = konto is null ? null : await db.Gueltig<KontoStatusVersion>(tag).Where(s => s.KontoId == konto.Id).Select(s => (Kontostatus?)s.Status).FirstOrDefaultAsync(abbruch);

        return new Akte(kurz, kern?.Geschlecht.Anzeigetext(),
            zug.Select(z => $"{z.Art.Anzeigetext()} seit {z.GueltigVon:dd.MM.yyyy}{(z.GueltigBis is { } b ? $" bis {b.AddDays(-1):dd.MM.yyyy}" : "")}").ToList(),
            merkmale, sorge, bezug.Select(b => (bezugNamen[b.PersonId].Anzeigename, $"{b.Funktion.Anzeigetext()} ({b.Reihenfolge})")).ToList(),
            geschwister.Select(g => (g.GeschwisterId, gNamen[g.GeschwisterId].Anzeigename + (gNamen[g.GeschwisterId].Klasse is { } kl ? $" ({kl})" : ""), g.Begruendung)).ToList(),
            vorschlaege.Select(v => (v.KindB, gNamen[v.KindB].Anzeigename, v.Grund)).ToList(),
            anschriften, wohnen, rhythmusText, heuteZustaendig, notfall, kontakt, konto is null ? null : (konto.Benutzername, status?.Anzeigetext() ?? "–"), konto?.Id, darfFamilieAendern, darfAendern, besonderheit);
    }
}
