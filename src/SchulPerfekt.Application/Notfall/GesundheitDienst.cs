using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Notfall;
using SchulPerfekt.Domain.Personen;

namespace SchulPerfekt.Application.Notfall;

/// <summary>Eingabe einer Notfallinformation (Sekretariat bzw. Eltern).</summary>
public sealed record Notfalleingabe(Gesundheitsart Art, Schweregrad Schweregrad, string Bezeichnung, string Handlungsplan, string? Medikament,
    string? Aufbewahrungsort, DateOnly? MedikamentVerfall, bool AerztlicherPlanLiegtVor);

/// <summary>Entschlüsselte Notfallinformation für die berechtigte Ansicht.</summary>
public sealed record Notfallhinweis(Guid Id, Guid PersonId, Gesundheitsart Art, Schweregrad Schweregrad, string Bezeichnung, string Handlungsplan,
    string? Medikament, string? Aufbewahrungsort, DateOnly? MedikamentVerfall, bool AerztlicherPlanLiegtVor);

/// <summary>Notfallhinweise eines Kindes in der Stunde, mit den Notfallkontakten (FA-1218: „112 rufen“ zuerst, dann Kontakte).</summary>
public sealed record Stundenhinweis(Guid PersonId, string Name, IReadOnlyList<Notfallhinweis> Hinweise, IReadOnlyList<(string Name, string Telefon)> Kontakte);

/// <summary>
/// Gesundheit und Notfallinformationen (UC-1201, UC-1213, UC-1214, FA-1201, FA-1202, FA-1215, FA-1217 bis FA-1219). Angaben verschlüsselt,
/// sichtbar nur nach Notwendigkeit (Klassenleitung, wer die Stunde hält, Ganztag, Sekretariat, Krisenteam, Eltern des Kindes); jeder Lesezugriff
/// wird von der Rechteprüfung protokolliert.
/// </summary>
public sealed class GesundheitDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, ISchluesseldienst schluessel,
    Personenverzeichnis verzeichnis, StundenplanDienst plan, AufgabenDienst aufgaben, Familienmodell familie)
{
    private async Task<Gegenstandsbereich> BereichAsync(Guid kind, CancellationToken abbruch)
    {
        var klasse = (await verzeichnis.KlassenAsync([kind], ausfuehrung.Heute, abbruch)).GetValueOrDefault(kind).Id;
        return new Gegenstandsbereich(ausfuehrung.Schule, klasse == Guid.Empty ? null : [klasse], kind);
    }

    private byte[] Zu(string text) => schluessel.Verschluesseln(Encoding.UTF8.GetBytes(text.Trim()));

    private string Von(byte[] b) => Encoding.UTF8.GetString(schluessel.Entschluesseln(b));

    /// <summary>Notfallinformation anlegen oder (mit <paramref name="bestehend"/>) ab heute ändern.</summary>
    public async Task<Guid> ErfassenAsync(Guid kind, Notfalleingabe e, Guid? bestehend = null, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(bestehend is null ? Taetigkeit.Erfassen : Taetigkeit.Aendern, Datenkategorie.Gesundheit, await BereichAsync(kind, abbruch), abbruch);
        if (string.IsNullOrWhiteSpace(e.Bezeichnung) || string.IsNullOrWhiteSpace(e.Handlungsplan))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bezeichnung und Handlungsplan sind nötig – der Handlungsplan ist das, was im Notfall angezeigt wird (FA-1202).");
        }

        if (e.Medikament is { Length: > 0 } && e.Aufbewahrungsort is not { Length: > 0 })
        {
            throw new FachlicherFehler("ORT_FEHLT", "Beim Notfallmedikament bitte angeben, wo es liegt (Ranzen, Sekretariat …).");
        }

        var v = vorgaenge.Neu(bestehend is null ? "Notfallinformation erfasst" : "Notfallinformation geändert");
        var id = bestehend ?? Ids.Neu();
        if (bestehend is null)
        {
            db.Add(new Notfallinformation { Id = id, PersonId = kind });
        }
        else if (!await db.Q<Notfallinformation>().AnyAsync(n => n.Id == id && n.PersonId == kind, abbruch))
        {
            throw new FachlicherFehler("UNBEKANNT", "Diese Notfallinformation gehört nicht zu diesem Kind.");
        }

        vorgaenge.Bezug(v, "Person", kind);
        var stand = new Notfallinformationsstand
        {
            NotfallinformationId = id, Art = e.Art, Schweregrad = e.Schweregrad, Bezeichnung = Zu(e.Bezeichnung), Handlungsplan = Zu(e.Handlungsplan),
            Medikament = e.Medikament is { Length: > 0 } m ? Zu(m) : null, Aufbewahrungsort = e.Aufbewahrungsort?.Trim(), MedikamentVerfall = e.MedikamentVerfall,
            AerztlicherPlanLiegtVor = e.AerztlicherPlanLiegtVor,
        };
        var alt = await db.Q<Notfallinformationsstand>().Where(s => s.NotfallinformationId == id).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen(alt, stand, ausfuehrung.Heute, null, v, bestehend is null ? Erfassungsart.Ersterfassung : Erfassungsart.AenderungAbDatum));
        await db.SaveChangesAsync(abbruch);
        return id;
    }

    /// <summary>Notfallinformation ab heute beenden (z. B. Allergie ausgewachsen).</summary>
    public async Task BeendenAsync(Guid kind, Guid id, string grund, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Gesundheit, await BereichAsync(kind, abbruch), abbruch);
        var v = vorgaenge.Neu("Notfallinformation beendet", Umkehrbarkeit.Umkehrbar, grund);
        vorgaenge.Bezug(v, "Person", kind);
        var alt = await db.Q<Notfallinformationsstand>().Where(s => s.NotfallinformationId == id).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen<Notfallinformationsstand>(alt, null, ausfuehrung.Heute, null, v, Erfassungsart.AenderungAbDatum));
        await db.SaveChangesAsync(abbruch);
    }

    public async Task<IReadOnlyList<Notfallhinweis>> FuerKindAsync(Guid kind, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Gesundheit, await BereichAsync(kind, abbruch), abbruch);
        return await LesenAsync([kind], abbruch);
    }

    private async Task<IReadOnlyList<Notfallhinweis>> LesenAsync(IReadOnlyCollection<Guid> kinder, CancellationToken abbruch)
    {
        var zeilen = await (from n in db.Q<Notfallinformation>().Where(n => kinder.Contains(n.PersonId))
                            join s in db.Gueltig<Notfallinformationsstand>(ausfuehrung.Heute) on n.Id equals s.NotfallinformationId
                            select new { n.Id, n.PersonId, s }).ToListAsync(abbruch);
        return zeilen.Select(z => new Notfallhinweis(z.Id, z.PersonId, z.s.Art, z.s.Schweregrad, Von(z.s.Bezeichnung), Von(z.s.Handlungsplan),
                z.s.Medikament is { } m ? Von(m) : null, z.s.Aufbewahrungsort, z.s.MedikamentVerfall, z.s.AerztlicherPlanLiegtVor))
            .OrderByDescending(h => h.Schweregrad).ToList();
    }

    /// <summary>
    /// Notfallhinweise der Lerngruppe einer Stunde (UC-1214, FA-1217): nur für wer die Stunde hält bzw. die Klasse leitet. Ohne Hinweise
    /// erscheint ein Kind nicht; mit Hinweisen auch die Notfallkontakte (FA-1218).
    /// </summary>
    public async Task<IReadOnlyList<Stundenhinweis>> FuerStundeAsync(Guid stundeninstanzId, DateOnly tag, CancellationToken abbruch = default)
    {
        var s = (await plan.TagesplanAsync(ausfuehrung.Schule, tag, abbruch)).SingleOrDefault(x => x.StundeninstanzId == stundeninstanzId)
                ?? throw new FachlicherFehler("STUNDE_UNBEKANNT", "Diese Stunde gibt es im gültigen Plan nicht (mehr).");
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Gesundheit, new Gegenstandsbereich(ausfuehrung.Schule, s.Lerngruppen), abbruch);
        var kinder = new List<Guid>();
        foreach (var g in s.Lerngruppen)
        {
            kinder.AddRange(await plan.MitgliederAsync(g, tag, abbruch));
        }

        return await MitKontaktenAsync(kinder.Distinct().ToList(), tag, abbruch);
    }

    /// <summary>Für Lagebild, Ganztag und Ausflug: Hinweise mit Kontakten für die genannten Kinder (Rechte prüft der Aufrufer bzw. hier je Kind).</summary>
    public async Task<IReadOnlyList<Stundenhinweis>> MitKontaktenAsync(IReadOnlyList<Guid> kinder, DateOnly tag, CancellationToken abbruch = default)
    {
        var hinweise = (await LesenAsync(kinder, abbruch)).GroupBy(h => h.PersonId).ToDictionary(g => g.Key, g => g.ToList());
        var namen = await verzeichnis.KurzAsync(hinweise.Keys, tag, abbruch);
        var ergebnis = new List<Stundenhinweis>();
        foreach (var (kind, liste) in hinweise)
        {
            ergebnis.Add(new Stundenhinweis(kind, namen[kind].Anzeigename, liste, await KontakteAsync(kind, tag, abbruch)));
        }

        return ergebnis.OrderByDescending(e => e.Hinweise.Max(h => h.Schweregrad)).ThenBy(e => e.Name, StringComparer.CurrentCulture).ToList();
    }

    /// <summary>Notfallkontakte mit erster Telefonnummer (Notfallnummer zuerst); alle Sorgeberechtigten und Notfallkontakte (NFA-21).</summary>
    public async Task<IReadOnlyList<(string Name, string Telefon)>> KontakteAsync(Guid kind, DateOnly tag, CancellationToken abbruch = default)
    {
        var kontakte = await familie.NotfallkontakteAsync(kind, tag, abbruch);
        var personen = kontakte.Select(k => k.PersonId).Distinct().ToList();
        var namen = await verzeichnis.KurzAsync(personen, tag, abbruch);
        var telefone = (await db.Gueltig<Kontaktweg>(tag).Where(k => personen.Contains(k.PersonId) && k.Art != Kontaktart.Mail).ToListAsync(abbruch))
            .OrderByDescending(k => k.Verwendung == Kontaktverwendung.Notfall).ThenBy(k => k.Reihenfolge).ToLookup(k => k.PersonId, k => k.Wert);
        return personen.Select(p => ($"{namen[p].Anzeigename} ({kontakte.First(k => k.PersonId == p).Funktion})", telefone[p].FirstOrDefault() ?? "keine Nummer")).ToList();
    }

    /// <summary>Jährliche Bestätigung durch Sorgeberechtigte bzw. Sekretariat (FA-1202).</summary>
    public async Task BestaetigenAsync(Guid kind, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Gesundheit, await BereichAsync(kind, abbruch), abbruch);
        var v = vorgaenge.Neu("Notfallinformationen bestätigt");
        vorgaenge.Bezug(v, "Person", kind);
        db.Add(new Gesundheitsbestaetigung { PersonId = kind, Zeitpunkt = ausfuehrung.Jetzt, VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
    }

    public async Task<DateTimeOffset?> LetzteBestaetigungAsync(Guid kind, CancellationToken abbruch = default) =>
        await db.Q<Gesundheitsbestaetigung>().Where(b => b.PersonId == kind).MaxAsync(b => (DateTimeOffset?)b.Zeitpunkt, abbruch);

    /// <summary>
    /// Zeitplaner (FA-1219): Notfallmedikament läuft in 30 Tagen ab, jährliche Bestätigung fehlt, ärztlicher Plan fehlt bei lebensbedrohlichem
    /// Befund → je eine Aufgabe für das Sekretariat (Schlüssel verhindert Doppelanlage). Liest nur unverschlüsselte Felder.
    /// </summary>
    public async Task<int> ErinnernAsync(Guid schule, CancellationToken abbruch = default)
    {
        var heute = ausfuehrung.Heute;
        var kinder = await db.Gueltig<Zugehoerigkeit>(heute).Where(z => z.SchuleId == schule && z.Art == Zugehoerigkeitsart.Schueler).Select(z => z.PersonId).ToListAsync(abbruch);
        var staende = await (from n in db.Q<Notfallinformation>().Where(n => kinder.Contains(n.PersonId))
                             join s in db.Gueltig<Notfallinformationsstand>(heute) on n.Id equals s.NotfallinformationId
                             select new { n.Id, n.PersonId, s.MedikamentVerfall, s.Schweregrad, s.AerztlicherPlanLiegtVor }).ToListAsync(abbruch);
        var bestaetigt = await db.Q<Gesundheitsbestaetigung>().Where(b => kinder.Contains(b.PersonId)).GroupBy(b => b.PersonId)
            .Select(g => new { g.Key, Letzte = g.Max(b => b.Zeitpunkt) }).ToDictionaryAsync(x => x.Key, x => x.Letzte, abbruch);
        var anzahl = 0;
        var namen = await verzeichnis.KurzAsync(staende.Select(s => s.PersonId), heute, abbruch);
        async Task AufgabeAsync(string regel, string schluesselText, Guid kind, string titel)
        {
            var v = vorgaenge.Neu(titel, Umkehrbarkeit.NurKorrigierbar, schuleId: schule);
            if (await aufgaben.AnlegenAsync(v, regel, schluesselText, "Person", kind, Rolle.Sekretariat, null, titel, ausfuehrung.Jetzt.AddDays(7),
                    $"personen/{kind}", abbruch: abbruch) is not null)
            {
                anzahl++;
            }
        }

        foreach (var s in staende)
        {
            var name = namen[s.PersonId].Anzeigename;
            if (s.MedikamentVerfall is { } verfall && verfall <= heute.AddDays(30))
            {
                await AufgabeAsync("NotfallmedikamentVerfall", $"Medikament:{s.Id:N}:{verfall:yyyyMMdd}", s.PersonId,
                    verfall < heute ? $"Notfallmedikament von {name} ist abgelaufen" : $"Notfallmedikament von {name} läuft am {verfall:dd.MM.} ab");
            }

            if (s.Schweregrad == Schweregrad.Lebensbedrohlich && !s.AerztlicherPlanLiegtVor)
            {
                await AufgabeAsync("AerztlicherPlanFehlt", $"Plan:{s.Id:N}", s.PersonId, $"Ärztlicher Notfallplan für {name} fehlt");
            }
        }

        foreach (var kind in staende.Select(s => s.PersonId).Distinct())
        {
            if (!bestaetigt.TryGetValue(kind, out var letzte) || letzte < ausfuehrung.Jetzt.AddYears(-1))
            {
                await AufgabeAsync("GesundheitBestaetigen", $"Bestaetigung:{kind:N}:{heute.Year}", kind, $"Notfallinformationen von {namen[kind].Anzeigename} jährlich bestätigen lassen");
            }
        }

        return anzahl;
    }
}
