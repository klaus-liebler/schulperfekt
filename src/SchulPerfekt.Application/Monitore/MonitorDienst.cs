using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Dateien;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Monitore;
using SchulPerfekt.Domain.Vertretung;
using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Application.Monitore;

/// <summary>
/// Wandelt eine Präsentation (PPTX, ODP, PDF) in Folienbilder (PNG) um. Umsetzung in der Infrastruktur mit LibreOffice und Poppler, wenn sie auf
/// dem Server installiert sind; sonst nicht verfügbar – dann lädt man die Folien als Bilder hoch (PowerPoint: Exportieren → PNG).
/// </summary>
public interface IFolienwandler
{
    bool Verfuegbar { get; }

    string Beschreibung { get; }

    Task<IReadOnlyList<byte[]>> InBilderAsync(byte[] datei, string endung, CancellationToken abbruch);
}

public sealed record Monitorzeile(Guid Id, string Bezeichnung, Monitorprofil Profil, bool Widerrufen, bool KuerzelZeigen, TimeOnly MorgenAb, int PlanSekunden,
    int FolieSekunden, int PlanNachFolien, IReadOnlyList<Praesentationszeile> Praesentationen, int? JahrgangVon = null, int? JahrgangBis = null, int Spalten = 2);

public sealed record Praesentationszeile(Guid Id, string Titel, DateOnly GueltigVon, DateOnly? GueltigBis, int Folien, bool GiltHeute);

/// <summary>Eine Zeile des Vertretungsplans auf dem Monitor; Kürzel sind leer, wenn das Profil sie nicht zeigt.</summary>
public sealed record Monitortag(DateOnly Tag, string Titel, IReadOnlyList<Anzeigezeile> Zeilen);

/// <summary>Termin unter „Demnächst“ (mit Datum, optional Uhrzeit und Ort) oder Aushang vom Schwarzen Brett (<see cref="IstAushang"/>, ohne eigenes Datum).</summary>
public sealed record Demnaechstzeile(DateOnly Von, DateOnly Bis, string Titel, string Art, TimeOnly? Zeit = null, string? Ort = null)
{
    public bool IstAushang => Art == "Aushang";
}

public sealed record Monitoranzeige(Guid MonitorId, string Bezeichnung, Monitorprofil Profil, string Schule, IReadOnlyList<Monitortag> Tage,
    IReadOnlyList<Demnaechstzeile> Demnaechst, IReadOnlyList<Guid> Folien, IReadOnlyList<Monitorschritt> Ablauf, int ZeilenJeSeite, DateTimeOffset Zeit,
    IReadOnlyList<Planseite> Seiten, int Spalten, string? Jahrgangsfilter)
{
    /// <summary>Dauer eines Durchlaufs aller Seiten und Folien in Sekunden (so lange wartet man höchstens auf die eigene Klasse).</summary>
    public int DurchlaufSekunden => Ablauf.Sum(s => s.Sekunden);

    /// <summary>Prüfwert des Inhalts: Ändert er sich, lädt der Monitor neu (ohne Uhrzeit, damit nicht jede Minute neu geladen wird).</summary>
    public string Stand => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Tage, Demnaechst, Folien, Ablauf })))[..16];
}

/// <summary>
/// Monitore im Schulgebäude (FA-412 ff., UC-407, UC-808): Lehrerzimmer und öffentliche Monitore mit geheimem, widerrufbarem Token, Vertretungsplan
/// heute und ab einer Uhrzeit morgen, „Demnächst“ aus Kalender, Veranstaltungen, Sprechtag und Schwarzem Brett, Präsentationen im Wechsel.
/// Öffentlich gilt Datensparsamkeit: Klasse, Stunde, Fach, Raum, Maßnahme; Kürzel nur, wenn eingeschaltet; nie Namen, nie Gründe.
/// </summary>
public sealed class MonitorDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, StundenplanDienst plan, IFolienwandler wandler)
{
    public const int ZeilenJeSeite = 12;

    public const int DemnaechstTage = 14;

    public const long HoechstGroesse = 60L * 1024 * 1024;

    public bool WandlerVerfuegbar => wandler.Verfuegbar;

    public string WandlerBeschreibung => wandler.Beschreibung;

    private async Task VerwaltenSicherstellenAsync(CancellationToken abbruch)
    {
        if (!await rechte.HatRolleAsync(Rolle.Schulleitung, Rolle.Sekretariat, Rolle.Systemverwaltung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Monitore und das Schwarze Brett pflegen Sekretariat, Schulleitung und Systemverwaltung.", "Sekretariat");
        }
    }

    private static string Pruefwert(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token.Trim())));

    private static string NeuesToken() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(20));

    private async Task<Schulmonitor> EigenerAsync(Guid id, CancellationToken abbruch) =>
        await db.Q<Schulmonitor>().SingleOrDefaultAsync(m => m.Id == id && m.SchuleId == ausfuehrung.Schule, abbruch)
        ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Monitor gibt es nicht.");

    // ---------- Verwaltung ----------

    public async Task<IReadOnlyList<Monitorzeile>> MonitoreAsync(CancellationToken abbruch = default)
    {
        await VerwaltenSicherstellenAsync(abbruch);
        var monitore = await db.Q<Schulmonitor>().Where(m => m.SchuleId == ausfuehrung.Schule).OrderBy(m => m.Bezeichnung).ToListAsync(abbruch);
        var ids = monitore.Select(m => m.Id).ToList();
        var praes = await db.Q<Monitorpraesentation>().Where(p => ids.Contains(p.SchulmonitorId)).OrderBy(p => p.Reihenfolge).ToListAsync(abbruch);
        var pids = praes.Select(p => p.Id).ToList();
        var folien = await db.Q<Monitorfolie>().Where(f => pids.Contains(f.MonitorpraesentationId)).GroupBy(f => f.MonitorpraesentationId)
            .ToDictionaryAsync(g => g.Key, g => g.Count(), abbruch);
        var heute = ausfuehrung.Heute;
        return monitore.Select(m => new Monitorzeile(m.Id, m.Bezeichnung, m.Profil, m.WiderrufenUm is not null, m.KuerzelZeigen, m.MorgenAb, m.PlanSekunden, m.FolieSekunden,
            m.PlanNachFolien, praes.Where(p => p.SchulmonitorId == m.Id).Select(p => new Praesentationszeile(p.Id, p.Titel, p.GueltigVon, p.GueltigBis,
                folien.GetValueOrDefault(p.Id), Gilt(p, heute))).ToList(), m.JahrgangVon, m.JahrgangBis, m.Spalten)).ToList();
    }

    private static bool Gilt(Monitorpraesentation p, DateOnly tag) => p.GueltigVon <= tag && (p.GueltigBis is null || tag <= p.GueltigBis);

    /// <summary>Monitor anlegen; zurück kommt das Token für die Adresse (gespeichert wird nur sein Prüfwert).</summary>
    public async Task<(Guid Id, string Token)> AnlegenAsync(string bezeichnung, Monitorprofil profil, CancellationToken abbruch = default)
    {
        await VerwaltenSicherstellenAsync(abbruch);
        if (string.IsNullOrWhiteSpace(bezeichnung))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte eine Bezeichnung angeben, z. B. „Foyer Eingang“.");
        }

        var token = NeuesToken();
        var v = vorgaenge.Neu($"Monitor „{bezeichnung.Trim()}“ angelegt");
        var m = new Schulmonitor { SchuleId = ausfuehrung.Schule, Bezeichnung = bezeichnung.Trim(), Profil = profil, TokenPruefwert = Pruefwert(token), VorgangId = v.Id };
        db.Add(m);
        vorgaenge.Bezug(v, nameof(Schulmonitor), m.Id);
        await db.SaveChangesAsync(abbruch);
        return (m.Id, token);
    }

    /// <summary>Neue Adresse ausgeben; die alte gilt sofort nicht mehr (z. B. wenn ein Foto der Adresse kursiert).</summary>
    public async Task<string> TokenErneuernAsync(Guid id, CancellationToken abbruch = default)
    {
        await VerwaltenSicherstellenAsync(abbruch);
        var m = await EigenerAsync(id, abbruch);
        var token = NeuesToken();
        var v = vorgaenge.Neu($"Monitor „{m.Bezeichnung}“: neue Adresse", Umkehrbarkeit.NachAussenWirksam);
        vorgaenge.Bezug(v, nameof(Schulmonitor), m.Id);
        m.TokenPruefwert = Pruefwert(token);
        m.WiderrufenUm = null;
        await db.SaveChangesAsync(abbruch);
        return token;
    }

    /// <summary>Vorschau-Dauer in echter Zeit (FK-14 R6: Tokens laufen unabhängig von der Spielzeit).</summary>
    public static readonly TimeSpan Vorschaudauer = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Vorschau für die Verwaltung: eigenes, kurzlebiges Token (30 Minuten), mit dem die Monitoransicht genauso erscheint wie auf dem Gerät.
    /// Gesperrte Monitore haben keine Vorschau.
    /// </summary>
    public async Task<string> VorschauAsync(Guid id, CancellationToken abbruch = default)
    {
        await VerwaltenSicherstellenAsync(abbruch);
        var m = await EigenerAsync(id, abbruch);
        if (m.WiderrufenUm is not null)
        {
            throw new FachlicherFehler("GESPERRT", "Dieser Monitor ist gesperrt; bitte zuerst eine neue Adresse erzeugen.");
        }

        var jetzt = Realzeit.Jetzt;
        db.RemoveRange(await db.Q<Monitorvorschau>().Where(x => x.GueltigBis < jetzt).ToListAsync(abbruch));
        var token = NeuesToken();
        db.Add(new Monitorvorschau { SchulmonitorId = m.Id, Pruefwert = Pruefwert(token), GueltigBis = jetzt + Vorschaudauer });
        await db.SaveChangesAsync(abbruch);
        return token;
    }

    public async Task WiderrufenAsync(Guid id, CancellationToken abbruch = default)
    {
        await VerwaltenSicherstellenAsync(abbruch);
        var m = await EigenerAsync(id, abbruch);
        var v = vorgaenge.Neu($"Monitor „{m.Bezeichnung}“ gesperrt", Umkehrbarkeit.NachAussenWirksam);
        vorgaenge.Bezug(v, nameof(Schulmonitor), m.Id);
        m.WiderrufenUm = v.Zeitpunkt;
        await db.SaveChangesAsync(abbruch);
    }

    public async Task EinstellenAsync(Guid id, bool kuerzelZeigen, TimeOnly morgenAb, int planSekunden, int folieSekunden, int planNachFolien, CancellationToken abbruch = default,
        int? jahrgangVon = null, int? jahrgangBis = null, int? spalten = null)
    {
        await VerwaltenSicherstellenAsync(abbruch);
        var m = await EigenerAsync(id, abbruch);
        if (planSekunden is < 5 or > 600 || folieSekunden is < 3 or > 600 || planNachFolien is < 0 or > 100 || spalten is not (null or 1 or 2)
            || jahrgangVon > jahrgangBis)
        {
            throw new FachlicherFehler("ANGABE_UNGUELTIG", "Takt: Plan 5–600 s, Folie 3–600 s, Plan nach 0–100 Folien; Spalten 1 oder 2; Jahrgänge von ≤ bis.");
        }

        var v = vorgaenge.Neu($"Monitor „{m.Bezeichnung}“ eingestellt");
        vorgaenge.Bezug(v, nameof(Schulmonitor), m.Id);
        (m.KuerzelZeigen, m.MorgenAb, m.PlanSekunden, m.FolieSekunden, m.PlanNachFolien) = (kuerzelZeigen, morgenAb, planSekunden, folieSekunden, planNachFolien);
        (m.JahrgangVon, m.JahrgangBis, m.Spalten) = (jahrgangVon, jahrgangBis, spalten ?? m.Spalten);
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>
    /// Präsentation hochladen (FA-417): Bilder (PNG, JPEG), ein ZIP mit Bildern (PowerPoint: Exportieren → PNG) oder – mit Folienwandler – PPTX, ODP,
    /// PDF. Gespeichert und ausgeliefert werden nur geprüfte Bilder; aktive Inhalte kommen nie auf den Monitor.
    /// </summary>
    public async Task<Guid> PraesentationAsync(Guid monitorId, string titel, DateOnly von, DateOnly? bis, IReadOnlyList<(string Name, byte[] Daten)> dateien,
        CancellationToken abbruch = default)
    {
        await VerwaltenSicherstellenAsync(abbruch);
        var m = await EigenerAsync(monitorId, abbruch);
        if (string.IsNullOrWhiteSpace(titel) || bis < von)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte einen Titel und einen gültigen Zeitraum angeben.");
        }

        var bilder = new List<(byte[] Daten, string Typ)>();
        foreach (var (name, daten) in dateien.OrderBy(d => d.Name, Natuerlich))
        {
            if (daten.Length > HoechstGroesse)
            {
                throw new FachlicherFehler("ZU_GROSS", $"„{name}“ ist größer als {HoechstGroesse / 1024 / 1024} MB.");
            }

            var endung = Path.GetExtension(name).ToLowerInvariant();
            if (Bildtyp(daten) is { } typ)
            {
                bilder.Add((daten, typ));
            }
            else if (endung == ".zip")
            {
                using var zip = new ZipArchive(new MemoryStream(daten), ZipArchiveMode.Read);
                foreach (var e in zip.Entries.Where(e => e.Length > 0 && e.Length < HoechstGroesse).OrderBy(e => e.FullName, Natuerlich))
                {
                    using var s = e.Open();
                    using var ms = new MemoryStream();
                    await s.CopyToAsync(ms, abbruch);
                    if (Bildtyp(ms.ToArray()) is { } t)
                    {
                        bilder.Add((ms.ToArray(), t));
                    }
                }
            }
            else if (endung is ".pptx" or ".ppt" or ".odp" or ".pdf")
            {
                if (!wandler.Verfuegbar)
                {
                    throw new FachlicherFehler("WANDLER_FEHLT",
                        "Auf diesem Server ist kein Folienwandler installiert. In PowerPoint „Datei → Exportieren → Dateityp ändern → PNG → Alle Folien“ wählen und die Bilder (oder ein ZIP) hochladen.",
                        "Systemverwaltung");
                }

                bilder.AddRange((await wandler.InBilderAsync(daten, endung, abbruch)).Where(b => Bildtyp(b) is not null).Select(b => (b, Bildtyp(b)!)));
            }
            else
            {
                throw new FachlicherFehler("DATEITYP", $"„{name}“ ist weder ein Bild (PNG, JPEG) noch ein ZIP mit Bildern{(wandler.Verfuegbar ? " noch eine Präsentation (PPTX, ODP, PDF)" : "")}.");
            }
        }

        if (bilder.Count == 0)
        {
            throw new FachlicherFehler("KEINE_FOLIEN", "In den Dateien wurden keine Folienbilder gefunden.");
        }

        var v = vorgaenge.Neu($"Präsentation „{titel.Trim()}“ für Monitor „{m.Bezeichnung}“");
        var naechste = await db.Q<Monitorpraesentation>().Where(p => p.SchulmonitorId == m.Id).MaxAsync(p => (int?)p.Reihenfolge, abbruch) ?? 0;
        var praes = new Monitorpraesentation { SchulmonitorId = m.Id, Titel = titel.Trim(), GueltigVon = von, GueltigBis = bis, Reihenfolge = naechste + 1, VorgangId = v.Id };
        db.Add(praes);
        var nr = 1;
        foreach (var (daten, typ) in bilder)
        {
            var pruefsumme = Convert.ToHexStringLower(SHA256.HashData(daten));
            var inhalt = await db.Q<Dateiinhalt>().FirstOrDefaultAsync(i => i.SchuleId == ausfuehrung.Schule && i.Pruefsumme == pruefsumme, abbruch)
                         ?? db.ChangeTracker.Entries<Dateiinhalt>().Select(e => e.Entity).FirstOrDefault(i => i.Pruefsumme == pruefsumme);
            if (inhalt is null)
            {
                inhalt = new Dateiinhalt { SchuleId = ausfuehrung.Schule, Pruefsumme = pruefsumme, Groesse = daten.Length, Daten = daten };
                db.Add(inhalt);
            }

            db.Add(new Monitorfolie { MonitorpraesentationId = praes.Id, Nummer = nr++, DateiinhaltId = inhalt.Id, Inhaltstyp = typ });
        }

        vorgaenge.Bezug(v, nameof(Monitorpraesentation), praes.Id);
        await db.SaveChangesAsync(abbruch);
        return praes.Id;
    }

    /// <summary>„Folie2“ vor „Folie10“ (PowerPoint nummeriert ohne führende Nullen).</summary>
    private static readonly IComparer<string> Natuerlich = Comparer<string>.Create((a, b) =>
    {
        static string Schluessel(string s) => System.Text.RegularExpressions.Regex.Replace(s.ToLowerInvariant(), @"\d+", z => z.Value.PadLeft(8, '0'));
        return string.CompareOrdinal(Schluessel(a), Schluessel(b));
    });

    /// <summary>Nur echte Bilder anhand der Signatur (nicht der Endung): PNG oder JPEG.</summary>
    public static string? Bildtyp(byte[] d) =>
        d.Length > 8 && d[0] == 0x89 && d[1] == 0x50 && d[2] == 0x4E && d[3] == 0x47 ? "image/png"
        : d.Length > 3 && d[0] == 0xFF && d[1] == 0xD8 && d[2] == 0xFF ? "image/jpeg"
        : null;

    private async Task<Monitorpraesentation> PraesentationLadenAsync(Guid id, CancellationToken abbruch)
    {
        var p = await db.Q<Monitorpraesentation>().SingleOrDefaultAsync(x => x.Id == id, abbruch) ?? throw new FachlicherFehler("UNBEKANNT", "Diese Präsentation gibt es nicht.");
        await EigenerAsync(p.SchulmonitorId, abbruch);
        return p;
    }

    public async Task PraesentationEntfernenAsync(Guid id, CancellationToken abbruch = default)
    {
        await VerwaltenSicherstellenAsync(abbruch);
        var p = await PraesentationLadenAsync(id, abbruch);
        vorgaenge.Bezug(vorgaenge.Neu($"Präsentation „{p.Titel}“ vom Monitor genommen"), nameof(Monitorpraesentation), p.Id);
        db.RemoveRange(await db.Q<Monitorfolie>().Where(f => f.MonitorpraesentationId == p.Id).ToListAsync(abbruch));
        db.Remove(p);
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Präsentation in der Reihenfolge nach vorn (−1) oder hinten (+1) schieben.</summary>
    public async Task VerschiebenAsync(Guid id, int richtung, CancellationToken abbruch = default)
    {
        await VerwaltenSicherstellenAsync(abbruch);
        var p = await PraesentationLadenAsync(id, abbruch);
        var alle = await db.Q<Monitorpraesentation>().Where(x => x.SchulmonitorId == p.SchulmonitorId).OrderBy(x => x.Reihenfolge).ToListAsync(abbruch);
        var i = alle.IndexOf(p);
        var j = Math.Clamp(i + Math.Sign(richtung), 0, alle.Count - 1);
        (alle[i], alle[j]) = (alle[j], alle[i]);
        for (var k = 0; k < alle.Count; k++)
        {
            alle[k].Reihenfolge = k + 1;
        }

        await db.SaveChangesAsync(abbruch);
    }

    // ---------- Schwarzes Brett ----------

    public async Task<Guid> AushangAsync(string titel, string text, DateOnly von, DateOnly bis, bool oeffentlich, CancellationToken abbruch = default)
    {
        await VerwaltenSicherstellenAsync(abbruch);
        if (string.IsNullOrWhiteSpace(titel) || bis < von)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte Titel und ein Ablaufdatum nicht vor dem Beginn angeben.");
        }

        var v = vorgaenge.Neu($"Aushang „{titel.Trim()}“");
        var a = new Aushang { SchuleId = ausfuehrung.Schule, Titel = titel.Trim(), Text = (text ?? "").Trim(), Von = von, Bis = bis, Oeffentlich = oeffentlich, VorgangId = v.Id };
        db.Add(a);
        vorgaenge.Bezug(v, nameof(Aushang), a.Id);
        await db.SaveChangesAsync(abbruch);
        return a.Id;
    }

    public async Task<IReadOnlyList<Aushang>> AushaengeAsync(CancellationToken abbruch = default)
    {
        await VerwaltenSicherstellenAsync(abbruch);
        var heute = ausfuehrung.Heute;
        return await db.Q<Aushang>().Where(a => a.SchuleId == ausfuehrung.Schule && a.Bis >= heute).OrderBy(a => a.Von).ToListAsync(abbruch);
    }

    public async Task AushangBeendenAsync(Guid id, CancellationToken abbruch = default)
    {
        await VerwaltenSicherstellenAsync(abbruch);
        var a = await db.Q<Aushang>().SingleOrDefaultAsync(x => x.Id == id && x.SchuleId == ausfuehrung.Schule, abbruch) ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Aushang gibt es nicht.");
        vorgaenge.Bezug(vorgaenge.Neu($"Aushang „{a.Titel}“ abgenommen"), nameof(Aushang), a.Id);
        a.Bis = ausfuehrung.Heute.AddDays(-1);
        await db.SaveChangesAsync(abbruch);
    }

    // ---------- Anzeige (ohne Anmeldung, über das Token) ----------

    /// <summary>Monitor zum Token; null, wenn unbekannt oder gesperrt. Bindet die Ausführung an die Schule des Monitors (Mandantentrennung).</summary>
    private async Task<Schulmonitor?> MonitorZumTokenAsync(string token, CancellationToken abbruch)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var pw = Pruefwert(token);
        var m = await db.Q<Schulmonitor>().FirstOrDefaultAsync(x => x.TokenPruefwert == pw && x.WiderrufenUm == null, abbruch);
        if (m is null)
        {
            // Vorschau der Verwaltung (kurzlebig, echte Zeit)
            var jetzt = Realzeit.Jetzt;
            var vorschau = db.Q<Monitorvorschau>().Where(v => v.Pruefwert == pw && v.GueltigBis > jetzt).Select(v => v.SchulmonitorId);
            m = await db.Q<Schulmonitor>().FirstOrDefaultAsync(x => vorschau.Contains(x.Id) && x.WiderrufenUm == null, abbruch);
        }
        if (m is not null)
        {
            ausfuehrung.AlsAutomatik(m.SchuleId, "Monitor");
        }

        return m;
    }

    public async Task<Monitoranzeige?> AnzeigeAsync(string token, bool kompakt = false, CancellationToken abbruch = default)
    {
        var m = await MonitorZumTokenAsync(token, abbruch);
        if (m is null)
        {
            return null;
        }

        var jetzt = ausfuehrung.Jetzt;
        var heute = ausfuehrung.Heute;
        var oeffentlich = m.Profil == Monitorprofil.Oeffentlich;
        var kuerzel = !oeffentlich || m.KuerzelZeigen;

        var tage = new List<Monitortag> { await TagAsync(m, heute, "Heute", kuerzel, TimeOnly.FromDateTime(Schulzeit.Lokal(jetzt)), abbruch) };
        if (TimeOnly.FromDateTime(Schulzeit.Lokal(jetzt)) >= m.MorgenAb)
        {
            for (var t = heute.AddDays(1); t <= heute.AddDays(7); t = t.AddDays(1))
            {
                if ((await plan.KalendertagAsync(m.SchuleId, t, null, abbruch)).Unterricht)
                {
                    tage.Add(await TagAsync(m, t, t == heute.AddDays(1) ? "Morgen" : t.ToString("dddd", CultureInfo.GetCultureInfo("de-DE")), kuerzel, null, abbruch));
                    break;
                }
            }
        }

        var demnaechst = await DemnaechstAsync(m.SchuleId, heute, oeffentlich, abbruch);
        var folien = new List<Guid>();
        if (!kompakt)
        {
            var praes = (await db.Q<Monitorpraesentation>().Where(p => p.SchulmonitorId == m.Id).OrderBy(p => p.Reihenfolge).ToListAsync(abbruch)).Where(p => Gilt(p, heute))
                .Select(p => p.Id).ToList();
            var alle = await db.Q<Monitorfolie>().Where(f => praes.Contains(f.MonitorpraesentationId)).ToListAsync(abbruch);
            folien = praes.SelectMany(p => alle.Where(f => f.MonitorpraesentationId == p).OrderBy(f => f.Nummer).Select(f => f.Id)).ToList();
        }

        // Blättern (lange Pläne): je Spalte 12 Einträge; zweispaltig steht „Demnächst“ auf einer eigenen Seite am Ende
        var spalten = kompakt ? 1 : Math.Clamp(m.Spalten, 1, 2);
        var seiten = Vertretungsanzeige.Blaettern(tage.Select(t => ($"{t.Titel}, {t.Tag.ToString("dddd, d. MMMM", CultureInfo.GetCultureInfo("de-DE"))}", t.Zeilen)).ToList(),
            ZeilenJeSeite * spalten);
        var planSeiten = seiten.Count + (spalten == 2 ? 1 : 0);
        var ablauf = Monitorablauf.Berechnen(planSeiten, folien.Count, m.PlanSekunden, m.FolieSekunden, m.PlanNachFolien);
        var schule = await db.Gueltig<Domain.Mandanten.Schulangaben>(heute).Where(s => s.SchuleId == m.SchuleId).Select(s => s.Name).FirstOrDefaultAsync(abbruch) ?? "";
        return new Monitoranzeige(m.Id, m.Bezeichnung, m.Profil, schule, tage, demnaechst, folien, ablauf, ZeilenJeSeite, jetzt, seiten, spalten,
            m.JahrgangVon is null && m.JahrgangBis is null ? null : Vertretungsanzeige.Bereich([m.JahrgangVon ?? m.JahrgangBis, m.JahrgangBis ?? m.JahrgangVon]));
    }

    /// <summary>
    /// Änderungen eines Tages, aufbereitet (Klaus, 24.11.2026): heute ohne Stunden, die seit mehr als 10 Minuten vorbei sind; gleiche Änderungen
    /// aufeinanderfolgender Stunden zusammengefasst, ganze Tage einer Klasse in einer Zeile; nach Jahrgang und Klasse sortiert; Jahrgangsfilter des Monitors.
    /// </summary>
    private async Task<Monitortag> TagAsync(Schulmonitor m, DateOnly tag, string titel, bool kuerzel, TimeOnly? jetzt, CancellationToken abbruch)
    {
        var alle = (await plan.TagesplanAsync(m.SchuleId, tag, abbruch))
            .Where(s => (m.JahrgangVon is null || s.Jahrgang >= m.JahrgangVon) && (m.JahrgangBis is null || s.Jahrgang <= m.JahrgangBis)).ToList();
        var jeKlasse = alle.GroupBy(s => s.Lerngruppentext).ToDictionary(g => g.Key, g => g.Count());
        var stunden = alle.Where(s => s.Massnahme is not null).ToList();
        var aenderungen = stunden.Select(s => new Aenderungsstunde(s.Stunde, s.Ende, s.Lerngruppentext, s.Jahrgang, s.Fach, s.Raum,
            s.Massnahme switch
            {
                Massnahmenart.Entfall => "entfällt",
                Massnahmenart.Eva => "eigenverantwortliches Arbeiten",
                Massnahmenart.Raumtausch => "Raumänderung",
                Massnahmenart.Betreuung => "Betreuung",
                Massnahmenart.Zusammenlegung => "Zusammenlegung",
                Massnahmenart.Verlegung => "verlegt",
                _ => "Vertretung",
            }, s.Massnahme == Massnahmenart.Entfall, kuerzel ? s.LehrkraftKuerzel : null, kuerzel ? s.VertretungKuerzel : null));
        return new Monitortag(tag, titel, Vertretungsanzeige.Aufbereiten(aenderungen, jeKlasse, jetzt));
    }

    /// <summary>„Demnächst“: Kalender (Ferien, Feiertage, Termine), genehmigte Veranstaltungen, veröffentlichter Sprechtag, Schwarzes Brett.</summary>
    private async Task<IReadOnlyList<Demnaechstzeile>> DemnaechstAsync(Guid schule, DateOnly heute, bool oeffentlich, CancellationToken abbruch)
    {
        var bis = heute.AddDays(DemnaechstTage);
        var liste = new List<Demnaechstzeile>();
        if (await plan.SchuljahrAsync(schule, heute, abbruch) is { } sj)
        {
            liste.AddRange((await plan.KalenderAsync(sj.Id, abbruch)).Where(e => e.Art != Domain.Stundenplan.Kalendertagart.Unterrichtstag && e.FuerAlle && e.Bis >= heute && e.Von <= bis)
                .Select(e => new Demnaechstzeile(e.Von, e.Bis, e.Bezeichnung.Replace(" ⚑ prüfen", "", StringComparison.Ordinal), e.Art.Anzeigetext())));
        }

        var veranstaltungen = await (from v in db.Q<Domain.Klassenbuch.SchulischeVeranstaltung>()
                                         .Where(v => v.SchuleId == schule && v.GenehmigtDurchId != null && v.Bis >= heute && v.Von <= bis && (!oeffentlich || v.Oeffentlich))
                                     join a in db.Gueltig<Domain.Stundenplan.Lerngruppenangaben>(heute) on v.LerngruppeId equals a.LerngruppeId into ag
                                     from a in ag.DefaultIfEmpty()
                                     select new { v.Von, v.Bis, v.Bezeichnung, v.Art, Klasse = a == null ? null : a.Name }).ToListAsync(abbruch);
        liste.AddRange(veranstaltungen.Select(v => new Demnaechstzeile(v.Von, v.Bis, v.Klasse is null ? v.Bezeichnung : $"{v.Klasse}: {v.Bezeichnung}", v.Art.Anzeigetext())));
        liste.AddRange(await db.Q<Domain.Termine.Sprechtag>().Where(s => s.SchuleId == schule && s.VeroeffentlichtePlanungId != null && s.Datum >= heute && s.Datum <= bis)
            .Select(s => new Demnaechstzeile(s.Datum, s.Datum, "Elternsprechtag", "Termin")).ToListAsync(abbruch));
        // Schultermine (Modul 9): öffentliche Monitore nur „öffentlich“ markierte, das Lehrerzimmer alle außer Klassenterminen
        var termine = await db.Q<Domain.Termine.Schultermin>().Where(t => t.SchuleId == schule && (t.BisTag ?? t.Tag) >= heute && t.Tag <= bis
                                                                         && (oeffentlich ? t.Oeffentlich : t.Zielgruppe != Domain.Termine.Terminzielgruppe.Lerngruppe || t.Oeffentlich))
            .ToListAsync(abbruch);
        liste.AddRange(termine.Select(t => new Demnaechstzeile(t.Tag, t.BisTag ?? t.Tag, t.Titel, "Termin", t.Beginn, t.Ort)));
        if (!oeffentlich)
        {
            // Konferenzen und Dienstbesprechungen mit Einladung nur im Lehrerzimmer
            var vonZeit = Schulzeit.AlsUtc(heute, TimeOnly.MinValue);
            var bisZeit = Schulzeit.AlsUtc(bis.AddDays(1), TimeOnly.MinValue);
            var sitzungen = await db.Q<Domain.Termine.Sitzung>().Where(s => s.SchuleId == schule && s.EingeladenAm != null && s.Beginn >= vonZeit && s.Beginn < bisZeit
                                                                           && (s.Art == Domain.Termine.Sitzungsart.Lehrerkonferenz || s.Art == Domain.Termine.Sitzungsart.Dienstbesprechung))
                .ToListAsync(abbruch);
            liste.AddRange(sitzungen.Select(s =>
            {
                var lokal = Schulzeit.Lokal(s.Beginn);
                return new Demnaechstzeile(DateOnly.FromDateTime(lokal), DateOnly.FromDateTime(lokal), s.Titel, "Konferenz", TimeOnly.FromDateTime(lokal), s.Ort);
            }));
        }

        liste.AddRange(await db.Q<Aushang>().Where(a => a.SchuleId == schule && a.Von <= heute && a.Bis >= heute && (!oeffentlich || a.Oeffentlich))
            .Select(a => new Demnaechstzeile(a.Von, a.Bis, a.Text == "" ? a.Titel : a.Titel + ": " + a.Text, "Aushang", null, null)).ToListAsync(abbruch));
        return liste.Where(z => z.IstAushang).OrderByDescending(z => z.Von).Take(5)
            .Concat(liste.Where(z => !z.IstAushang).OrderBy(z => z.Von).ThenBy(z => z.Zeit).Take(10)).ToList();
    }

    /// <summary>Folienbild des Monitors (nur Bilder, nur Folien gültiger Präsentationen dieses Monitors).</summary>
    public async Task<(byte[] Daten, string Typ)?> FolieAsync(string token, Guid folieId, CancellationToken abbruch = default)
    {
        var m = await MonitorZumTokenAsync(token, abbruch);
        if (m is null)
        {
            return null;
        }

        var f = await (from fo in db.Q<Monitorfolie>().Where(x => x.Id == folieId)
                       join p in db.Q<Monitorpraesentation>().Where(p => p.SchulmonitorId == m.Id) on fo.MonitorpraesentationId equals p.Id
                       join i in db.Q<Dateiinhalt>() on fo.DateiinhaltId equals i.Id
                       select new { i.Daten, fo.Inhaltstyp }).FirstOrDefaultAsync(abbruch);
        return f is null || Bildtyp(f.Daten) is null ? null : (f.Daten, f.Inhaltstyp);
    }
}
