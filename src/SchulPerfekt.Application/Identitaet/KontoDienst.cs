using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Application.Identitaet;

/// <summary>Einmalcodes (Zugangsbrief, Elterneinladung); gespeichert wird nur der Prüfwert. Passwörter und zweiter Faktor: ASP.NET Core Identity.</summary>
public static class Geheimnisse
{
    /// <summary>Lesbarer Einmalcode (ohne verwechselbare Zeichen), z. B. „K7PM-4XQR“.</summary>
    public static string Einmalcode()
    {
        const string zeichen = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var b = RandomNumberGenerator.GetBytes(8);
        var s = new string(b.Select(x => zeichen[x % zeichen.Length]).ToArray());
        return $"{s[..4]}-{s[4..]}";
    }

    public static string CodePruefwert(string code) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(code.Trim().ToUpperInvariant().Replace(" ", "", StringComparison.Ordinal))));
}

/// <summary>Konten, Zugangscodes, Elterneinladungen (FK-01, UC-101 bis UC-107). Anmeldung: Baustein Zugang (ASP.NET Core Identity).</summary>
public sealed class KontoDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, AufgabenDienst aufgaben, Schulregeln regeln,
    Rechtepruefer rechte, Familienmodell familie)
{
    /// <summary>Konto für eine Person anlegen, falls keines existiert (UC-101 Schritte 1–3). Liefert Konto und ggf. Zugangscode im Klartext (einmalig).</summary>
    public async Task<(Konto Konto, string? Zugangscode)> AnlegenAsync(Vorgang v, Guid personId, Kontoart art, Guid? klasseFuerBrief, CancellationToken abbruch = default)
    {
        var vorhanden = await db.Q<Konto>().SingleOrDefaultAsync(k => k.PersonId == personId, abbruch)
                        ?? db.ChangeTracker.Entries<Konto>().Select(e => e.Entity).FirstOrDefault(k => k.PersonId == personId);
        if (vorhanden is not null)
        {
            return (vorhanden, null);
        }

        var name = await db.Gueltig<Personenname>(ausfuehrung.Heute).Where(n => n.PersonId == personId).SingleOrDefaultAsync(abbruch)
                   ?? db.ChangeTracker.Entries<Personenname>().Select(e => e.Entity).First(n => n.PersonId == personId);
        var basis = Benutzername(name.Rufname ?? name.Vorname, name.Nachname);
        var benutzername = basis;
        for (var i = 2; await db.Q<Konto>().AnyAsync(k => k.Benutzername == benutzername, abbruch)
                        || db.ChangeTracker.Entries<Konto>().Any(e => e.Entity.Benutzername == benutzername); i++)
        {
            benutzername = basis + i.ToString(CultureInfo.InvariantCulture);
        }

        var konto = new Konto { PersonId = personId, Art = art, Benutzername = benutzername };
        db.Add(konto);
        db.Add(Zeitachse.Erfassen(new KontoStatusVersion { KontoId = konto.Id, Status = Kontostatus.Vorbereitet }, ausfuehrung.Heute, null, v));
        var code = ZugangscodeAnlegen(v, konto.Id, null);
        await aufgaben.AnlegenAsync(v, Aufgabenregeln.Zugangsbrief, $"Zugangsbrief:{konto.Id:N}", "Konto", konto.Id,
            klasseFuerBrief is null ? Rolle.Sekretariat : Rolle.Klassenleitung, klasseFuerBrief, "Zugangsbrief drucken",
            ausfuehrung.Jetzt.AddDays(7), $"konten/{konto.Id}", abbruch: abbruch);
        return (konto, code);
    }

    public static string Benutzername(string vorname, string nachname)
    {
        static string Ascii(string s) => new(Din5007Ascii(s.ToLowerInvariant()).Where(c => c is >= 'a' and <= 'z' or '-').ToArray());
        return $"{Ascii(vorname.Split(' ')[0])}.{Ascii(nachname.Replace(' ', '-'))}";
    }

    private static string Din5007Ascii(string s) => s.Replace("ä", "ae", StringComparison.Ordinal).Replace("ö", "oe", StringComparison.Ordinal)
        .Replace("ü", "ue", StringComparison.Ordinal).Replace("ß", "ss", StringComparison.Ordinal).Normalize(NormalizationForm.FormD);

    private string ZugangscodeAnlegen(Vorgang v, Guid? kontoId, Guid? sorgebeziehungId)
    {
        var code = Geheimnisse.Einmalcode();
        db.Add(new Zugangscode
        {
            KontoId = kontoId,
            SorgebeziehungId = sorgebeziehungId,
            Pruefwert = Geheimnisse.CodePruefwert(code),
            Ablauf = ausfuehrung.Jetzt.AddDays(60),
            ErzeugtDurchId = v.Id,
        });
        return code;
    }

    /// <summary>Elterneinladung je Sorgebeziehung, nicht je Kind (UC-102).</summary>
    public async Task<string> ElterneinladungAsync(Guid sorgebeziehungId, CancellationToken abbruch = default)
    {
        var s = await db.Q<Sorgebeziehung>().SingleAsync(x => x.Id == sorgebeziehungId, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Konten, new Gegenstandsbereich(ausfuehrung.Schule, PersonId: s.KindId), abbruch);
        var v = vorgaenge.Neu("Elterneinladung erzeugt", Umkehrbarkeit.Umkehrbar);
        vorgaenge.Bezug(v, "Sorgebeziehung", s.Id);
        var code = ZugangscodeAnlegen(v, null, s.Id);
        await db.SaveChangesAsync(abbruch);
        return code;
    }

    /// <summary>Neuer Zugangscode für ein Konto (Zugangsbrief, UC-105 für jüngere Kinder).</summary>
    public async Task<string> NeuerZugangscodeAsync(Guid kontoId, CancellationToken abbruch = default)
    {
        var konto = await db.Q<Konto>().SingleAsync(k => k.Id == kontoId, abbruch);
        var darfVerwaltung = await rechte.HatRolleAsync(Rolle.Sekretariat, Rolle.Schulleitung, Rolle.Systemverwaltung);
        if (!darfVerwaltung)
        {
            // UC-105: Klassenleitung und unterrichtende Lehrkräfte für Kinder unter der Altersgrenze der Schulregel.
            var grenze = await regeln.WertAsync(ausfuehrung.Schule, Regelschluessel.PasswortAltersgrenze, ausfuehrung.Heute, abbruch);
            var kern = await db.Gueltig<Personenkern>(ausfuehrung.Heute).SingleOrDefaultAsync(k => k.PersonId == konto.PersonId, abbruch);
            var klasse = await db.Gueltig<Domain.Stundenplan.Lerngruppenmitgliedschaft>(ausfuehrung.Heute).Where(m => m.PersonId == konto.PersonId)
                .Select(m => m.LerngruppeId).ToListAsync(abbruch);
            var f = await rechte.PruefenAsync(Taetigkeit.Erfassen, Datenkategorie.Klassenbuch, new Gegenstandsbereich(ausfuehrung.Schule, klasse, konto.PersonId), abbruch);
            if (!f.Erlaubt || kern is null || Lebensalter.Alter(kern.Geburtsdatum, ausfuehrung.Heute) >= grenze.AlsZahl)
            {
                throw new FachlicherFehler("KEIN_RECHT", $"Lehrkräfte setzen Zugänge nur für Kinder ihrer Lerngruppen unter {grenze.Wert} Jahren zurück ({grenze.Begruendung}).",
                    "Sekretariat");
            }
        }

        var v = vorgaenge.Neu("Zugangscode erzeugt", Umkehrbarkeit.Umkehrbar);
        vorgaenge.Bezug(v, "Konto", konto.Id);
        var code = ZugangscodeAnlegen(v, konto.Id, null);
        await db.SaveChangesAsync(abbruch);
        return code;
    }

    /// <summary>
    /// Code einlösen (UC-102 bzw. Erstanmeldung mit Zugangsbrief): Konto aktiv, Elternkonto ggf. anlegen. Das Passwort setzt danach der
    /// Baustein Zugang (ASP.NET Core Identity) – die Oberfläche prüft es vorher gegen die Passwortregeln.
    /// </summary>
    public async Task<Konto> EinloesenAsync(string code, CancellationToken abbruch = default)
    {
        var pruefwert = Geheimnisse.CodePruefwert(code);
        var z = await db.Q<Zugangscode>().SingleOrDefaultAsync(x => x.Pruefwert == pruefwert, abbruch);
        if (z is null || z.EingeloestAm is not null || z.Ablauf < ausfuehrung.Jetzt)
        {
            throw new FachlicherFehler("CODE_UNGUELTIG", "Der Code ist ungültig oder abgelaufen. Bitte wenden Sie sich an das Sekretariat.");
        }

        Konto konto;
        if (z.SorgebeziehungId is { } sb)
        {
            var s = await db.Q<Sorgebeziehung>().SingleAsync(x => x.Id == sb, abbruch);
            var aktiv = await db.Gueltig<Sorgebeziehungsversion>(ausfuehrung.Heute).AnyAsync(x => x.SorgebeziehungId == sb, abbruch);
            var gesperrt = s.PersonId is { } p && await db.Gueltig<Sperre>(ausfuehrung.Heute).AnyAsync(x => x.KindId == s.KindId && x.GesperrtePersonId == p, abbruch);
            if (!aktiv || gesperrt || s.PersonId is null)
            {
                throw new FachlicherFehler("CODE_UNGUELTIG", "Bitte wenden Sie sich an das Sekretariat.");
            }

            ausfuehrung.Kanal = Kanal.Elternportal;
            var v = vorgaenge.Neu("Elternkonto registriert", Umkehrbarkeit.NurKorrigierbar);
            konto = (await AnlegenAsync(v, s.PersonId.Value, Kontoart.Eltern, null, abbruch)).Konto;
            z.EingeloestAm = ausfuehrung.Jetzt;
            await AktivierenAsync(v, konto, abbruch);
        }
        else
        {
            konto = await db.Q<Konto>().SingleAsync(k => k.Id == z.KontoId, abbruch);
            var v = vorgaenge.Neu("Zugang eingerichtet", Umkehrbarkeit.NurKorrigierbar);
            z.EingeloestAm = ausfuehrung.Jetzt;
            await AktivierenAsync(v, konto, abbruch);
        }

        await db.SaveChangesAsync(abbruch);
        return konto;
    }

    private async Task AktivierenAsync(Vorgang v, Konto konto, CancellationToken abbruch)
    {
        var status = await db.Q<KontoStatusVersion>().Where(s => s.KontoId == konto.Id).ToListAsync(abbruch);
        status.AddRange(db.ChangeTracker.Entries<KontoStatusVersion>().Where(e => e.State == EntityState.Added && e.Entity.KontoId == konto.Id).Select(e => e.Entity));
        db.Anwenden(Zeitachse.Setzen(status.Distinct().ToList(), new KontoStatusVersion { KontoId = konto.Id, Status = Kontostatus.Aktiv }, ausfuehrung.Heute, null, v,
            Erfassungsart.AenderungAbDatum));
        await aufgaben.AutomatischSchliessenAsync(v, Aufgabenregeln.Zugangsbrief, konto.Id, abbruch);
    }

    /// <summary>Volljährigkeit (UC-107): wird zur Laufzeit berechnet; hier nur die Automatik „Schüler/in und Eltern informieren“ als Liste.</summary>
    public async Task<IReadOnlyList<Guid>> HeuteVolljaehrigAsync(Guid schuleId, CancellationToken abbruch = default)
    {
        var heute = ausfuehrung.Heute;
        var schueler = await db.Gueltig<Zugehoerigkeit>(heute).Where(z => z.SchuleId == schuleId && z.Art == Zugehoerigkeitsart.Schueler).Select(z => z.PersonId).ToListAsync(abbruch);
        var kerne = await db.Gueltig<Personenkern>(heute).Where(k => schueler.Contains(k.PersonId)).ToListAsync(abbruch);
        return kerne.Where(k => k.Geburtsdatum.AddYears(Familienmodell.Volljaehrigkeit) == heute).Select(k => k.PersonId).ToList();
    }

    /// <summary>Konten von Personen ohne Zugehörigkeit nach der Übergangsfrist sperren (UC-106, Nachtlauf).</summary>
    public async Task<int> AbgaengerSperrenAsync(Guid schuleId, CancellationToken abbruch = default)
    {
        var frist = await regeln.WertAsync(schuleId, Regelschluessel.KontoUebergangTage, ausfuehrung.Heute, abbruch);
        var stichtag = ausfuehrung.Heute.AddDays(-frist.AlsZahl);
        var geendet = await db.Q<Zugehoerigkeit>().Where(z => z.SchuleId == schuleId && z.ErsetztDurchId == null && z.GueltigBis != null && z.GueltigBis <= stichtag)
            .Select(z => z.PersonId).Distinct().ToListAsync(abbruch);
        var anzahl = 0;
        Vorgang? v = null;
        foreach (var p in geendet)
        {
            var nochZugehoerig = await db.Gueltig<Zugehoerigkeit>(ausfuehrung.Heute).AnyAsync(z => z.PersonId == p, abbruch)
                                 || (await familie.KinderVonAsync(p, Befugnis.Auskunft, ausfuehrung.Heute, abbruch)).Count > 0;
            var konto = await db.Q<Konto>().SingleOrDefaultAsync(k => k.PersonId == p, abbruch);
            if (nochZugehoerig || konto is null)
            {
                continue;
            }

            var status = await db.Q<KontoStatusVersion>().Where(s => s.KontoId == konto.Id).ToListAsync(abbruch);
            if (status.AlsStichtag(ausfuehrung.Heute).Any(s => s.Status == Kontostatus.Gesperrt))
            {
                continue;
            }

            v ??= vorgaenge.Neu("Konten nach Abgang gesperrt", Umkehrbarkeit.Umkehrbar, $"Übergangsfrist ({frist.Begruendung}) abgelaufen", schuleId);
            db.Anwenden(Zeitachse.Setzen(status, new KontoStatusVersion { KontoId = konto.Id, Status = Kontostatus.Gesperrt }, ausfuehrung.Heute, null, v, Erfassungsart.AenderungAbDatum));
            vorgaenge.Bezug(v, "Konto", konto.Id);
            anzahl++;
        }

        return anzahl;
    }
}
