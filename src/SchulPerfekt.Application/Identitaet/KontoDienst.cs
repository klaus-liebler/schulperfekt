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

/// <summary>Passwort-Prüfwerte (PBKDF2-SHA256) und Einmalcodes; Klartexte werden nie gespeichert.</summary>
public static class Geheimnisse
{
    private const int Runden = 210_000;

    public static string PasswortPruefwert(string passwort)
    {
        var salz = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(passwort, salz, Runden, HashAlgorithmName.SHA256, 32);
        return $"pbkdf2-sha256${Runden}${Convert.ToBase64String(salz)}${Convert.ToBase64String(hash)}";
    }

    public static bool PasswortPruefen(string passwort, string? pruefwert)
    {
        var teile = pruefwert?.Split('$');
        if (teile is not { Length: 4 })
        {
            return false;
        }

        var hash = Rfc2898DeriveBytes.Pbkdf2(passwort, Convert.FromBase64String(teile[2]), int.Parse(teile[1], CultureInfo.InvariantCulture),
            HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(hash, Convert.FromBase64String(teile[3]));
    }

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

/// <summary>Zeitbasierte Einmalpasswörter (TOTP, RFC 6238) für den zweiten Faktor der Beschäftigten (architektur.md „Sicherheit“).</summary>
public static class Totp
{
    private const string Base32 = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static byte[] NeuesGeheimnis() => RandomNumberGenerator.GetBytes(20);

    public static string AlsBase32(byte[] daten)
    {
        var sb = new StringBuilder();
        int puffer = 0, bits = 0;
        foreach (var b in daten)
        {
            puffer = (puffer << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                sb.Append(Base32[(puffer >> (bits - 5)) & 31]);
                bits -= 5;
            }
        }

        if (bits > 0)
        {
            sb.Append(Base32[(puffer << (5 - bits)) & 31]);
        }

        return sb.ToString();
    }

    public static string Code(byte[] geheimnis, DateTimeOffset zeit)
    {
        var zaehler = BitConverter.GetBytes(zeit.ToUnixTimeSeconds() / 30);
        if (BitConverter.IsLittleEndian)
        {
            Array.Reverse(zaehler);
        }

        var hash = HMACSHA1.HashData(geheimnis, zaehler);
        var o = hash[^1] & 0x0F;
        var wert = ((hash[o] & 0x7F) << 24) | (hash[o + 1] << 16) | (hash[o + 2] << 8) | hash[o + 3];
        return (wert % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    public static bool Pruefen(byte[] geheimnis, string code, DateTimeOffset zeit) =>
        new[] { -30, 0, 30 }.Any(d => Code(geheimnis, zeit.AddSeconds(d)) == code.Trim());

    public static string Uri(string konto, byte[] geheimnis) => $"otpauth://totp/SchulPerfekt:{System.Uri.EscapeDataString(konto)}?secret={AlsBase32(geheimnis)}&issuer=SchulPerfekt";
}

public sealed record Anmeldeergebnis(Konto Konto, bool ZweiterFaktorNoetig, bool ZweiterFaktorEingerichtet);

/// <summary>Konten, Zugangscodes, Elterneinladungen, Anmeldung (FK-01, UC-101 bis UC-107).</summary>
public sealed class KontoDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, AufgabenDienst aufgaben, Schulregeln regeln,
    Rechtepruefer rechte, ISchluesseldienst schluessel, IProtokoll protokoll, Familienmodell familie)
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

    /// <summary>Code einlösen und Passwort setzen (UC-102 bzw. Erstanmeldung mit Zugangsbrief).</summary>
    public async Task<Konto> EinloesenAsync(string code, string passwort, CancellationToken abbruch = default)
    {
        if (passwort.Length < 10)
        {
            throw new FachlicherFehler("PASSWORT_KURZ", "Das Passwort braucht mindestens 10 Zeichen.");
        }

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
            await AktivierenAsync(v, konto, passwort, abbruch);
        }
        else
        {
            konto = await db.Q<Konto>().SingleAsync(k => k.Id == z.KontoId, abbruch);
            var v = vorgaenge.Neu("Zugang eingerichtet", Umkehrbarkeit.NurKorrigierbar);
            z.EingeloestAm = ausfuehrung.Jetzt;
            await AktivierenAsync(v, konto, passwort, abbruch);
        }

        await db.SaveChangesAsync(abbruch);
        return konto;
    }

    private async Task AktivierenAsync(Vorgang v, Konto konto, string passwort, CancellationToken abbruch)
    {
        foreach (var alt in await db.Q<Anmeldeverfahren>().Where(a => a.KontoId == konto.Id && a.Art == Anmeldeart.Passwort && a.WiderrufenAm == null).ToListAsync(abbruch))
        {
            alt.WiderrufenAm = ausfuehrung.Jetzt;
        }

        var totp = await db.Q<Anmeldeverfahren>().Where(a => a.KontoId == konto.Id && a.ZweiterFaktorGeheimnis != null && a.WiderrufenAm == null)
            .Select(a => a.ZweiterFaktorGeheimnis).FirstOrDefaultAsync(abbruch);
        db.Add(new Anmeldeverfahren { KontoId = konto.Id, Art = Anmeldeart.Passwort, PasswortPruefwert = Geheimnisse.PasswortPruefwert(passwort), ZweiterFaktorGeheimnis = totp, EingerichtetAm = ausfuehrung.Jetzt });
        var status = await db.Q<KontoStatusVersion>().Where(s => s.KontoId == konto.Id).ToListAsync(abbruch);
        status.AddRange(db.ChangeTracker.Entries<KontoStatusVersion>().Where(e => e.State == EntityState.Added && e.Entity.KontoId == konto.Id).Select(e => e.Entity));
        db.Anwenden(Zeitachse.Setzen(status.Distinct().ToList(), new KontoStatusVersion { KontoId = konto.Id, Status = Kontostatus.Aktiv }, ausfuehrung.Heute, null, v,
            Erfassungsart.AenderungAbDatum));
        await aufgaben.AutomatischSchliessenAsync(v, Aufgabenregeln.Zugangsbrief, konto.Id, abbruch);
    }

    /// <summary>Anmeldung mit Benutzername und Passwort; zweiter Faktor für Beschäftigte, wenn eingerichtet (FK-01 R6).</summary>
    public async Task<Anmeldeergebnis?> AnmeldenAsync(string benutzername, string passwort, CancellationToken abbruch = default)
    {
        var konto = await db.Q<Konto>().SingleOrDefaultAsync(k => k.Benutzername == benutzername.Trim().ToLowerInvariant(), abbruch);
        var verfahren = konto is null ? null : await db.Q<Anmeldeverfahren>()
            .Where(a => a.KontoId == konto.Id && a.Art == Anmeldeart.Passwort && a.WiderrufenAm == null).OrderByDescending(a => a.EingerichtetAm).FirstOrDefaultAsync(abbruch);
        var aktiv = konto is not null && await db.Gueltig<KontoStatusVersion>(ausfuehrung.Heute).AnyAsync(s => s.KontoId == konto.Id && s.Status == Kontostatus.Aktiv, abbruch);
        if (konto is null || verfahren is null || !aktiv || !Geheimnisse.PasswortPruefen(passwort, verfahren.PasswortPruefwert))
        {
            await protokoll.SchreibenAsync(Protokollart.Anmeldung, null, konto?.Id, "Konto", konto?.Id, "Anmeldung fehlgeschlagen", abbruch);
            return null;
        }

        await protokoll.SchreibenAsync(Protokollart.Anmeldung, null, konto.Id, "Konto", konto.Id, "Anmeldung mit Passwort", abbruch);
        return new Anmeldeergebnis(konto, verfahren.HatZweitenFaktor, verfahren.HatZweitenFaktor);
    }

    public async Task<bool> ZweitenFaktorPruefenAsync(Guid kontoId, string code, CancellationToken abbruch = default)
    {
        var geheim = await db.Q<Anmeldeverfahren>().Where(a => a.KontoId == kontoId && a.WiderrufenAm == null && a.ZweiterFaktorGeheimnis != null)
            .Select(a => a.ZweiterFaktorGeheimnis).FirstOrDefaultAsync(abbruch);
        return geheim is not null && Totp.Pruefen(schluessel.Entschluesseln(geheim), code, ausfuehrung.Jetzt);
    }

    /// <summary>Zweiten Faktor einrichten: Geheimnis erzeugen; gültig erst nach Bestätigung mit einem Code.</summary>
    public static byte[] ZweitenFaktorVorbereiten() => Totp.NeuesGeheimnis();

    public async Task<NaechsteSchritte> ZweitenFaktorBestaetigenAsync(byte[] geheimnis, string code, CancellationToken abbruch = default)
    {
        if (!Totp.Pruefen(geheimnis, code, ausfuehrung.Jetzt))
        {
            throw new FachlicherFehler("CODE_FALSCH", "Der Code passt nicht. Bitte die Uhrzeit des Telefons prüfen und den aktuellen Code eingeben.");
        }

        var konto = await db.Q<Konto>().SingleAsync(k => k.PersonId == ausfuehrung.Person, abbruch);
        var v = vorgaenge.Neu("Zweiter Faktor eingerichtet", Umkehrbarkeit.NurKorrigierbar);
        vorgaenge.Bezug(v, "Konto", konto.Id);
        var verfahren = await db.Q<Anmeldeverfahren>().Where(a => a.KontoId == konto.Id && a.Art == Anmeldeart.Passwort && a.WiderrufenAm == null).ToListAsync(abbruch);
        foreach (var a in verfahren)
        {
            a.ZweiterFaktorGeheimnis = schluessel.Verschluesseln(geheimnis);
        }

        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Zweiter Faktor ist eingerichtet. Freigaben sind ab der nächsten Anmeldung möglich.", new Folgeschritt("Zur Startseite", "", true));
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
