using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Geraete;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Stundenplan;

namespace SchulPerfekt.Application.Geraete;

/// <summary>Filter für die Auswahl vieler Geräte (FA-1529); leere Felder schränken nicht ein. Alternativ eine Liste von Serien- oder Inventarnummern.</summary>
public sealed record Geraetefilter(Guid? LerngruppeId = null, int? Jahrgang = null, Guid? PoolId = null, string? Modell = null, Plattform? Plattform = null,
    Eigentumsmodell? Eigentum = null, bool? Eingerichtet = null, int? OhneKontaktTage = null, bool NurAbgaenger = false, string? Liste = null);

/// <summary>Ein Gerät in Auswahl und Vorschau: was es ist, wem es gehört, und ob die Aktion möglich ist (mit Grund).</summary>
public sealed record Auswahlzeile(Guid GeraetId, string Bezeichnung, string? Inventarnummer, string? Seriennummer, string? Modell, string? Zuordnung, string? Koffer,
    DateTimeOffset? LetzterKontakt, bool Eingerichtet, string? Gesperrt);

/// <summary>Vorschau einer Massenaktion: genaue Zahl, gesperrte Fälle mit Grund, Geräte ohne Kontakt, ob eine zweite Person freigeben muss.</summary>
public sealed record Massenvorschau(Massenaktion Aktion, int Moeglich, int Gesperrt, int OhneKontakt, bool VierAugen, int Schwelle, string Satz,
    IReadOnlyList<Auswahlzeile> Zeilen, IReadOnlyList<string> NichtGefunden);

public sealed record Massenstand(Guid Id, string Titel, Massenaktion Aktion, Massenauftragsstatus Status, int Gesamt, int Offen, int Erteilt, int Erledigt,
    int Uebersprungen, int Fehler, DateTimeOffset Erstellt, string ErstelltVon, string? FreigegebenVon, bool DarfFreigeben);

public sealed record Massenschrittzeile(string Geraet, Massenschrittstatus Status, int Welle, int Versuche, string? Hinweis);

/// <summary>Vorschlag aus dem Schuljahreswechsel (FA-1533): Abgänger-Geräte zurücknehmen und zurücksetzen.</summary>
public sealed record Wechselvorschlag(int Abgaenger, IReadOnlyList<Auswahlzeile> Geraete);

/// <summary>
/// Massenaktionen der Geräteverwaltung (Modul 15, FA-1529 bis FA-1534): Auswahl per Filter oder Liste, Vorschau mit genauer Zahl und erklärten gesperrten
/// Fällen, Bestätigung durch Eingabe der Zahl, Vier-Augen-Freigabe für unumkehrbare Aktionen ab einer Schwelle (Schulregel „Geraete.MassenFreigabeAb“,
/// ⚑), Ausführung als Hintergrundauftrag in Wellen (<see cref="WelleAusfuehrenAsync"/>), Befehle warten auf Geräte ohne Kontakt, Fehler werden
/// wiederholt. Alles mit Vorgang und Protokoll; robust gegen veraltete Zuordnungen (Stand wird je Welle neu gelesen).
/// </summary>
public sealed class GeraeteMassenDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis,
    Schulregeln regeln, AufgabenDienst aufgaben, Geraetesignal signal)
{
    public const string Schwellenregel = "Geraete.MassenFreigabeAb";
    public const int Wiederholungen = 3;

    private Gegenstandsbereich Schule => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    public static bool Unumkehrbar(Massenaktion a) => a is Massenaktion.Zuruecksetzen or Massenaktion.Rueckgabe or Massenaktion.Aussondern;

    private async Task<int> SchwelleAsync(CancellationToken abbruch)
    {
        try
        {
            return (await regeln.WertAsync(ausfuehrung.Schule, Schwellenregel, ausfuehrung.Heute, abbruch)).AlsZahl;
        }
        catch (InvalidOperationException)
        {
            return 20;
        }
    }

    // ---------- Koffer ----------

    public async Task<IReadOnlyList<(Guid Id, string Name, int Geraete)>> KofferAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Geraete, Schule, abbruch);
        var koffer = await db.Q<Geraetepool>().Where(p => p.SchuleId == ausfuehrung.Schule).OrderBy(p => p.Name).ToListAsync(abbruch);
        var ids = koffer.Select(k => k.Id).ToList();
        var anzahl = await db.Gueltig<Geraetezuordnung>(ausfuehrung.Heute).Where(z => z.GeraetepoolId != null && ids.Contains(z.GeraetepoolId.Value))
            .GroupBy(z => z.GeraetepoolId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key!.Value, x => x.N, abbruch);
        return koffer.Select(k => (k.Id, k.Name, anzahl.GetValueOrDefault(k.Id))).ToList();
    }

    public async Task<Guid> KofferAnlegenAsync(string name, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Geraete, Schule, abbruch);
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte einen Namen angeben, z. B. „Koffer 3 – Jahrgang 3“.");
        }

        var v = vorgaenge.Neu("Gerätekoffer angelegt");
        var k = new Geraetepool { SchuleId = ausfuehrung.Schule, Name = name.Trim() };
        db.Add(k);
        vorgaenge.Bezug(v, nameof(Geraetepool), k.Id);
        await db.SaveChangesAsync(abbruch);
        return k.Id;
    }

    // ---------- Auswahl ----------

    /// <summary>Geräte nach Filter oder Liste (Serien- bzw. Inventarnummern, auch aus dem Scanner); ausgesonderte Geräte nur bei der Inventur.</summary>
    public async Task<(IReadOnlyList<Auswahlzeile> Zeilen, IReadOnlyList<string> NichtGefunden)> AuswahlAsync(Geraetefilter f, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Geraete, Schule, abbruch);
        var heute = ausfuehrung.Heute;
        var geraete = await db.Q<Geraet>().Where(g => g.SchuleId == ausfuehrung.Schule && g.AusgesondertAm == null).ToListAsync(abbruch);
        var zuordnungen = (await db.Gueltig<Geraetezuordnung>(heute).ToListAsync(abbruch)).ToDictionary(z => z.GeraetId);
        var nichtGefunden = new List<string>();
        if (!string.IsNullOrWhiteSpace(f.Liste))
        {
            var nummern = f.Liste.Split(['\n', '\r', ',', ';', '\t', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToList();
            var treffer = geraete.Where(g => nummern.Contains(g.Seriennummer ?? "\0", StringComparer.OrdinalIgnoreCase)
                                             || nummern.Contains(g.Inventarnummer ?? "\0", StringComparer.OrdinalIgnoreCase)).ToList();
            nichtGefunden = nummern.Where(n => !treffer.Any(g => string.Equals(g.Seriennummer, n, StringComparison.OrdinalIgnoreCase)
                                                                   || string.Equals(g.Inventarnummer, n, StringComparison.OrdinalIgnoreCase))).ToList();
            geraete = treffer;
        }

        // Personen, Klassen, Jahrgänge der Zuordnungen (zum Stichtag neu gelesen – robust gegen veraltete Zuordnungen)
        var personen = zuordnungen.Values.Where(z => z.PersonId is not null).Select(z => z.PersonId!.Value).Distinct().ToList();
        var kurz = await verzeichnis.KurzAsync(personen, heute, abbruch);
        var klassen = await verzeichnis.KlassenAsync(personen, heute, abbruch);
        var gruppen = await db.Gueltig<Lerngruppenangaben>(heute).ToDictionaryAsync(a => a.LerngruppeId, a => (a.Name, a.Jahrgang), abbruch);
        var koffer = await db.Q<Geraetepool>().Where(p => p.SchuleId == ausfuehrung.Schule).ToDictionaryAsync(p => p.Id, p => p.Name, abbruch);
        var abgaenger = f.NurAbgaenger ? await AbgaengerAsync(abbruch) : null;

        Guid? KlasseVon(Geraetezuordnung? z) => z?.LerngruppeId ?? (z?.PersonId is { } p && klassen.TryGetValue(p, out var k) && k.Id != Guid.Empty ? k.Id : null);
        var liste = new List<Auswahlzeile>();
        foreach (var g in geraete.OrderBy(g => g.Inventarnummer ?? g.Bezeichnung, StringComparer.Ordinal))
        {
            var z = zuordnungen.GetValueOrDefault(g.Id);
            var klasse = KlasseVon(z);
            if (f.LerngruppeId is { } lg && klasse != lg
                || f.Jahrgang is { } jg && (klasse is not { } kk || !gruppen.TryGetValue(kk, out var a) || a.Jahrgang != jg)
                || f.PoolId is { } pool && z?.GeraetepoolId != pool
                || !string.IsNullOrWhiteSpace(f.Modell) && !string.Equals(g.Modell, f.Modell.Trim(), StringComparison.OrdinalIgnoreCase)
                || f.Plattform is { } pl && g.Plattform != pl
                || f.Eigentum is { } e && g.Eigentumsmodell != e
                || f.Eingerichtet is { } ein && (g.TokenPruefwert is not null) != ein
                || f.OhneKontaktTage is { } tage && g.LetzterKontakt is { } lk && ausfuehrung.Jetzt - lk < TimeSpan.FromDays(tage)
                || abgaenger is not null && (z?.PersonId is not { } pid || !abgaenger.Contains(pid)))
            {
                continue;
            }

            var wer = z?.PersonId is { } p2 && kurz.TryGetValue(p2, out var pk) ? $"{pk.Anzeigename}{(klasse is { } kl && gruppen.TryGetValue(kl, out var ga) ? $" ({ga.Name})" : "")}"
                : z?.LerngruppeId is { } l2 && gruppen.TryGetValue(l2, out var gl) ? gl.Name : null;
            liste.Add(new Auswahlzeile(g.Id, g.Bezeichnung, g.Inventarnummer, g.Seriennummer, g.Modell, wer,
                z?.GeraetepoolId is { } kp ? koffer.GetValueOrDefault(kp) : null, g.LetzterKontakt, g.TokenPruefwert is not null, null));
        }

        return (liste, nichtGefunden);
    }

    /// <summary>Kinder, die die Schule zum Ende des Schuljahrs verlassen (höchster Jahrgang der Schule bzw. Abgang laut Zugehörigkeit).</summary>
    private async Task<HashSet<Guid>> AbgaengerAsync(CancellationToken abbruch)
    {
        var heute = ausfuehrung.Heute;
        var sj = await db.Q<Schuljahr>().Where(s => s.SchuleId == ausfuehrung.Schule && s.Beginn <= heute && heute <= s.Ende).FirstOrDefaultAsync(abbruch);
        if (sj is null)
        {
            return [];
        }

        var klassen = await (from g in db.Q<Lerngruppe>().Where(g => g.SchuljahrId == sj.Id && g.Art == Lerngruppenart.Klasse)
                             join a in db.Gueltig<Lerngruppenangaben>(heute) on g.Id equals a.LerngruppeId
                             select new { g.Id, a.Jahrgang }).ToListAsync(abbruch);
        var hoechster = klassen.Max(k => k.Jahrgang);
        var ids = klassen.Where(k => k.Jahrgang == hoechster).Select(k => k.Id).ToList();
        var kinder = await db.Gueltig<Lerngruppenmitgliedschaft>(heute).Where(m => ids.Contains(m.LerngruppeId)).Select(m => m.PersonId).ToListAsync(abbruch);
        // wer schon vorher geht (Zugehörigkeit endet vor Schuljahresende)
        var gehen = await db.Gueltig<Zugehoerigkeit>(heute).Where(z => z.SchuleId == ausfuehrung.Schule && z.Art == Zugehoerigkeitsart.Schueler && z.GueltigBis != null
                                                                        && z.GueltigBis <= sj.Ende.AddDays(1)).Select(z => z.PersonId).ToListAsync(abbruch);
        return kinder.Concat(gehen).ToHashSet();
    }

    // ---------- Vorschau und Anlegen ----------

    /// <summary>Warum die Aktion für dieses Gerät nicht geht (oder null). Wird bei der Vorschau und erneut je Welle geprüft.</summary>
    private static string? Sperre(Massenaktion a, Geraet g)
    {
        if (g.AusgesondertAm is not null && a != Massenaktion.Inventur)
        {
            return "ausgesondert";
        }

        var befehl = a is Massenaktion.Zuruecksetzen or Massenaktion.Sperren or Massenaktion.Entsperren;
        if (befehl && g.TokenPruefwert is null)
        {
            return "nicht eingerichtet – ein Befehl erreicht es nicht";
        }

        if (g.Eigentumsmodell == Eigentumsmodell.Privatgeraet && a is Massenaktion.Sperren or Massenaktion.Zuruecksetzen or Massenaktion.Aussondern)
        {
            return "Privatgerät – die Schule verwaltet nur den Schulbereich";
        }

        return null;
    }

    public async Task<Massenvorschau> VorschauAsync(Massenaktion aktion, Geraetefilter filter, CancellationToken abbruch = default)
    {
        var (zeilen, nichtGefunden) = await AuswahlAsync(filter, abbruch);
        var geraete = await GeraeteAsync(zeilen.Select(z => z.GeraetId).ToList(), abbruch);
        var mit = zeilen.Select(z => z with { Gesperrt = Sperre(aktion, geraete[z.GeraetId]) }).ToList();
        var moeglich = mit.Count(z => z.Gesperrt is null);
        var ohneKontakt = mit.Count(z => z.Gesperrt is null && (z.LetzterKontakt is null || ausfuehrung.Jetzt - z.LetzterKontakt > TimeSpan.FromDays(30)));
        var schwelle = await SchwelleAsync(abbruch);
        var vierAugen = Unumkehrbar(aktion) && moeglich >= schwelle;
        var satz = $"{moeglich} {(moeglich == 1 ? "Gerät wird" : "Geräte werden")} {Verb(aktion)}"
                   + (ohneKontakt > 0 ? $", {ohneKontakt} davon {(ohneKontakt == 1 ? "hat" : "haben")} seit 30 Tagen keinen Kontakt (der Befehl wartet auf sie)" : "")
                   + (mit.Count - moeglich > 0 ? $"; {mit.Count - moeglich} gesperrt (Grund je Gerät)" : "") + ".";
        return new Massenvorschau(aktion, moeglich, mit.Count - moeglich, ohneKontakt, vierAugen, schwelle, satz, mit, nichtGefunden);
    }

    private static string Verb(Massenaktion a) => a switch
    {
        Massenaktion.Zuruecksetzen => "zurückgesetzt",
        Massenaktion.Sperren => "gesperrt",
        Massenaktion.Entsperren => "entsperrt",
        Massenaktion.Rueckgabe => "zurückgenommen und zurückgesetzt",
        Massenaktion.KofferZuordnen => "dem Koffer zugeordnet",
        Massenaktion.LerngruppeZuordnen => "der Lerngruppe zugeordnet",
        Massenaktion.Aussondern => "ausgesondert",
        _ => "bei der Inventur geprüft",
    };

    /// <summary>
    /// Massenauftrag anlegen: Die Zahl der möglichen Geräte muss eingetippt werden (Schutz vor Versehen). Unumkehrbare Aktionen ab der Schwelle warten
    /// auf die Freigabe einer zweiten Person (Aufgabe an Systemverwaltung und Schulleitung), sonst beginnt die Ausführung sofort.
    /// </summary>
    public async Task<Guid> AnlegenAsync(Massenaktion aktion, Geraetefilter filter, int bestaetigteZahl, string? parameter = null, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Geraete, Schule, abbruch);
        if (Unumkehrbar(aktion))
        {
            await rechte.SicherstellenAsync(Taetigkeit.Freigeben, Datenkategorie.Geraete, Schule, abbruch);
        }

        if (aktion is Massenaktion.KofferZuordnen or Massenaktion.LerngruppeZuordnen && !Guid.TryParse(parameter, out _))
        {
            throw new FachlicherFehler("ZIEL_FEHLT", "Bitte das Ziel wählen (Koffer bzw. Lerngruppe).");
        }

        var vorschau = await VorschauAsync(aktion, filter, abbruch);
        if (vorschau.Moeglich == 0)
        {
            throw new FachlicherFehler("NICHTS_ZU_TUN", "In der Auswahl ist kein Gerät, für das die Aktion möglich ist.");
        }

        if (bestaetigteZahl != vorschau.Moeglich)
        {
            throw new FachlicherFehler("ZAHL_FALSCH", $"Zur Bestätigung bitte die Zahl {vorschau.Moeglich} eingeben – sie beschreibt, wie viele Geräte betroffen sind.");
        }

        var v = vorgaenge.Neu($"Massenaktion angelegt: {Verb(aktion)} ({vorschau.Moeglich} Geräte)", Unumkehrbar(aktion) ? Umkehrbarkeit.NachAussenWirksam : Umkehrbarkeit.Umkehrbar);
        var auftrag = new Massenauftrag
        {
            SchuleId = ausfuehrung.Schule, Aktion = aktion, Parameter = parameter, Titel = vorschau.Satz, ErstelltDurchId = v.Id,
            Status = vorschau.VierAugen ? Massenauftragsstatus.WartetAufFreigabe : Massenauftragsstatus.Laeuft,
        };
        db.Add(auftrag);
        var i = 0;
        foreach (var z in vorschau.Zeilen)
        {
            db.Add(new Massenauftragsgeraet
            {
                MassenauftragId = auftrag.Id, GeraetId = z.GeraetId, Welle = i++ / auftrag.Wellengroesse + 1,
                Status = z.Gesperrt is null ? Massenschrittstatus.Offen : Massenschrittstatus.Uebersprungen, Hinweis = z.Gesperrt,
            });
        }

        vorgaenge.Bezug(v, nameof(Massenauftrag), auftrag.Id);
        if (vorschau.VierAugen)
        {
            foreach (var rolle in new[] { Rolle.Systemverwaltung, Rolle.Schulleitung })
            {
                await aufgaben.AnlegenAsync(v, "MassenaktionFreigeben", $"Massenauftrag:{auftrag.Id:N}:{rolle}", nameof(Massenauftrag), auftrag.Id, rolle, null,
                    $"Massenaktion freigeben: {vorschau.Satz}", ausfuehrung.Jetzt.AddDays(2), "geraete", abbruch: abbruch);
            }
        }

        await db.SaveChangesAsync(abbruch);
        return auftrag.Id;
    }

    /// <summary>Vier-Augen-Freigabe: nur eine andere Person als die, die den Auftrag angelegt hat (zweiter Faktor über das Recht „Freigeben“).</summary>
    public async Task FreigebenAsync(Guid auftragId, bool freigeben, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Freigeben, Datenkategorie.Geraete, Schule, abbruch);
        var a = await AuftragAsync(auftragId, abbruch);
        if (a.Status != Massenauftragsstatus.WartetAufFreigabe)
        {
            throw new FachlicherFehler("NICHT_OFFEN", "Dieser Auftrag wartet nicht auf eine Freigabe.");
        }

        var ersteller = await db.Q<Vorgang>().Where(v => v.Id == a.ErstelltDurchId).Select(v => v.KontoId).SingleAsync(abbruch);
        if (ersteller == ausfuehrung.KontoId)
        {
            throw new FachlicherFehler("VIER_AUGEN", "Vier-Augen-Prinzip: Den Auftrag gibt eine andere Person frei als die, die ihn angelegt hat.",
                "Systemverwaltung oder Schulleitung");
        }

        var v = vorgaenge.Neu(freigeben ? "Massenaktion freigegeben" : "Massenaktion abgelehnt", Umkehrbarkeit.NachAussenWirksam);
        vorgaenge.Bezug(v, nameof(Massenauftrag), a.Id);
        a.Status = freigeben ? Massenauftragsstatus.Laeuft : Massenauftragsstatus.Abgelehnt;
        a.FreigegebenDurchId = v.Id;
        await aufgaben.AutomatischSchliessenAsync(v, "MassenaktionFreigeben", a.Id, abbruch);
        await db.SaveChangesAsync(abbruch);
    }

    // ---------- Ausführung ----------

    /// <summary>
    /// Eine Welle eines laufenden Auftrags ausführen (Hintergrunddienst, aber auch direkt aufrufbar): je Gerät Stand neu lesen, Sperre erneut prüfen,
    /// Befehl erteilen bzw. Zuordnung ändern; Fehler werden bis zu <see cref="Wiederholungen"/>-mal wiederholt. Liefert die Zahl bearbeiteter Geräte.
    /// Erteilte Befehle gelten als erledigt, sobald das Gerät sie quittiert – Geräte ohne Kontakt holen sie beim nächsten Abruf.
    /// </summary>
    public async Task<int> WelleAusfuehrenAsync(Guid auftragId, CancellationToken abbruch = default)
    {
        var a = await AuftragAsync(auftragId, abbruch);
        if (a.Status != Massenauftragsstatus.Laeuft)
        {
            return 0;
        }

        // erteilte Befehle: erledigt, sobald das Gerät quittiert hat
        var erteilt = await db.Q<Massenauftragsgeraet>().Where(x => x.MassenauftragId == a.Id && x.Status == Massenschrittstatus.Erteilt && x.GeraetebefehlId != null).ToListAsync(abbruch);
        var befehlIds = erteilt.Select(x => x.GeraetebefehlId!.Value).ToList();
        var quittiert = await db.Q<Geraetebefehl>().Where(b => befehlIds.Contains(b.Id) && b.Ausgefuehrt != null).Select(b => b.Id).ToListAsync(abbruch);
        foreach (var x in erteilt.Where(x => quittiert.Contains(x.GeraetebefehlId!.Value)))
        {
            x.Status = Massenschrittstatus.Erledigt;
        }

        var naechste = await db.Q<Massenauftragsgeraet>().Where(x => x.MassenauftragId == a.Id && (x.Status == Massenschrittstatus.Offen
                                                                                                    || x.Status == Massenschrittstatus.Fehler && x.Versuche < Wiederholungen))
            .OrderBy(x => x.Welle).ThenBy(x => x.Id).Take(a.Wellengroesse).ToListAsync(abbruch);
        if (naechste.Count == 0)
        {
            if (!await db.Q<Massenauftragsgeraet>().AnyAsync(x => x.MassenauftragId == a.Id && x.Status == Massenschrittstatus.Erteilt, abbruch))
            {
                a.Status = Massenauftragsstatus.Abgeschlossen;
                a.Abgeschlossen = ausfuehrung.Jetzt;
                vorgaenge.Bezug(vorgaenge.Neu("Massenaktion abgeschlossen"), nameof(Massenauftrag), a.Id);
            }

            await db.SaveChangesAsync(abbruch);
            return 0;
        }

        var v = vorgaenge.Neu($"Massenaktion: Welle {naechste[0].Welle} ({naechste.Count} Geräte)", Unumkehrbar(a.Aktion) ? Umkehrbarkeit.NachAussenWirksam : Umkehrbarkeit.Umkehrbar);
        vorgaenge.Bezug(v, nameof(Massenauftrag), a.Id);
        var geraete = await GeraeteAsync(naechste.Select(x => x.GeraetId).ToList(), abbruch);
        var ids = geraete.Keys.ToList();
        var zuordnungen = (await db.Q<Geraetezuordnung>().Where(z => ids.Contains(z.GeraetId)).ToListAsync(abbruch)).ToLookup(z => z.GeraetId);
        var geweckt = new List<Guid>();
        foreach (var x in naechste)
        {
            x.Versuche++;
            try
            {
                var g = geraete[x.GeraetId];
                if (Sperre(a.Aktion, g) is { } grund)
                {
                    (x.Status, x.Hinweis) = (Massenschrittstatus.Uebersprungen, grund); // Stand hat sich seit der Vorschau geändert
                    continue;
                }

                switch (a.Aktion)
                {
                    case Massenaktion.Zuruecksetzen or Massenaktion.Sperren or Massenaktion.Entsperren:
                        x.GeraetebefehlId = Befehl(g, a.Aktion switch
                        {
                            Massenaktion.Sperren => Geraetebefehlsart.Sperren,
                            Massenaktion.Entsperren => Geraetebefehlsart.Entsperren,
                            _ => Geraetebefehlsart.Zuruecksetzen,
                        }, a.Aktion == Massenaktion.Sperren ? a.Parameter : null, v);
                        x.Status = Massenschrittstatus.Erteilt;
                        geweckt.Add(g.Id);
                        break;
                    case Massenaktion.Rueckgabe:
                        db.Anwenden(Zeitachse.Setzen(zuordnungen[g.Id], null, ausfuehrung.Heute, null, v, Erfassungsart.AenderungAbDatum));
                        if (g.TokenPruefwert is not null)
                        {
                            x.GeraetebefehlId = Befehl(g, Geraetebefehlsart.Zuruecksetzen, g.Eigentumsmodell == Eigentumsmodell.Privatgeraet ? "nur Arbeitsprofil" : null, v);
                            x.Status = Massenschrittstatus.Erteilt;
                            geweckt.Add(g.Id);
                        }
                        else
                        {
                            x.Status = Massenschrittstatus.Erledigt;
                        }

                        break;
                    case Massenaktion.KofferZuordnen or Massenaktion.LerngruppeZuordnen:
                        var ziel = Guid.Parse(a.Parameter!);
                        db.Anwenden(Zeitachse.Setzen(zuordnungen[g.Id],
                            a.Aktion == Massenaktion.KofferZuordnen ? new Geraetezuordnung { GeraetId = g.Id, GeraetepoolId = ziel }
                                : new Geraetezuordnung { GeraetId = g.Id, LerngruppeId = ziel },
                            ausfuehrung.Heute, null, v, Erfassungsart.AenderungAbDatum));
                        x.Status = Massenschrittstatus.Erledigt;
                        break;
                    case Massenaktion.Aussondern:
                        db.Anwenden(Zeitachse.Setzen(zuordnungen[g.Id], null, ausfuehrung.Heute, null, v, Erfassungsart.AenderungAbDatum));
                        g.AusgesondertAm = ausfuehrung.Heute;
                        g.TokenPruefwert = null;
                        x.Status = Massenschrittstatus.Erledigt;
                        break;
                    default: // Inventur: Kontakt in den letzten 7 Tagen = vorhanden
                        x.Status = g.LetzterKontakt is { } k && ausfuehrung.Jetzt - k < TimeSpan.FromDays(7) ? Massenschrittstatus.Erledigt : Massenschrittstatus.Fehler;
                        x.Hinweis = x.Status == Massenschrittstatus.Fehler ? "seit über 7 Tagen kein Kontakt – bitte suchen bzw. scannen" : null;
                        x.Versuche = Wiederholungen;
                        break;
                }
            }
            catch (Exception e) when (e is FachlicherFehler or InvalidOperationException)
            {
                (x.Status, x.Hinweis) = (Massenschrittstatus.Fehler, e.Message);
            }
        }

        await db.SaveChangesAsync(abbruch);
        signal.Wecken(geweckt);
        return naechste.Count;
    }

    private Guid Befehl(Geraet g, Geraetebefehlsart art, string? parameter, Vorgang v)
    {
        var b = new Geraetebefehl { GeraetId = g.Id, Art = art, Parameter = parameter, VorgangId = v.Id, Erteilt = v.Zeitpunkt };
        db.Add(b);
        return b.Id;
    }

    /// <summary>Laufende Aufträge aller Schulen (für den Hintergrunddienst).</summary>
    public async Task<IReadOnlyList<(Guid Id, Guid SchuleId)>> LaufendeAsync(CancellationToken abbruch = default) =>
        (await db.Q<Massenauftrag>().Where(a => a.Status == Massenauftragsstatus.Laeuft).Select(a => new { a.Id, a.SchuleId }).ToListAsync(abbruch))
        .Select(a => (a.Id, a.SchuleId)).ToList();

    // ---------- Stand ----------

    public async Task<IReadOnlyList<Massenstand>> AuftraegeAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Geraete, Schule, abbruch);
        var liste = await db.Q<Massenauftrag>().Where(a => a.SchuleId == ausfuehrung.Schule).ToListAsync(abbruch);
        var ids = liste.Select(a => a.Id).ToList();
        var zaehler = (await db.Q<Massenauftragsgeraet>().Where(x => ids.Contains(x.MassenauftragId)).GroupBy(x => new { x.MassenauftragId, x.Status })
            .Select(g => new { g.Key.MassenauftragId, g.Key.Status, N = g.Count() }).ToListAsync(abbruch)).ToLookup(x => x.MassenauftragId);
        var vorgangIds = liste.Select(a => a.ErstelltDurchId).Concat(liste.Where(a => a.FreigegebenDurchId != null).Select(a => a.FreigegebenDurchId!.Value)).ToList();
        var vorg = await db.Q<Vorgang>().Where(v => vorgangIds.Contains(v.Id)).Select(v => new { v.Id, v.Zeitpunkt, v.KontoId }).ToDictionaryAsync(v => v.Id, abbruch);
        var kontoIds = vorg.Values.Where(v => v.KontoId != null).Select(v => v.KontoId!.Value).ToList();
        var konten = await db.Q<Konto>().Where(k => kontoIds.Contains(k.Id)).ToDictionaryAsync(k => k.Id, k => k.PersonId, abbruch);
        var namen = await verzeichnis.KurzAsync(konten.Values, ausfuehrung.Heute, abbruch);
        string Wer(Guid vorgang) => vorg.TryGetValue(vorgang, out var x) && x.KontoId is { } k && konten.TryGetValue(k, out var p) && namen.TryGetValue(p, out var n) ? n.Anzeigename : "Automatik";
        var darf = await rechte.PruefenAsync(Taetigkeit.Freigeben, Datenkategorie.Geraete, Schule, abbruch);
        return liste.OrderByDescending(a => vorg.GetValueOrDefault(a.ErstelltDurchId)?.Zeitpunkt).Select(a =>
        {
            int N(Massenschrittstatus s) => zaehler[a.Id].Where(x => x.Status == s).Sum(x => x.N);
            var ersteller = vorg.GetValueOrDefault(a.ErstelltDurchId)?.KontoId;
            return new Massenstand(a.Id, a.Titel, a.Aktion, a.Status, zaehler[a.Id].Sum(x => x.N), N(Massenschrittstatus.Offen), N(Massenschrittstatus.Erteilt),
                N(Massenschrittstatus.Erledigt), N(Massenschrittstatus.Uebersprungen), N(Massenschrittstatus.Fehler), vorg.GetValueOrDefault(a.ErstelltDurchId)?.Zeitpunkt ?? default,
                Wer(a.ErstelltDurchId), a.FreigegebenDurchId is { } f ? Wer(f) : null,
                a.Status == Massenauftragsstatus.WartetAufFreigabe && darf.Erlaubt && ersteller != ausfuehrung.KontoId);
        }).ToList();
    }

    /// <summary>Abschlussbericht je Gerät (offen, wartet, erledigt, übersprungen mit Grund, Fehler).</summary>
    public async Task<IReadOnlyList<Massenschrittzeile>> BerichtAsync(Guid auftragId, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Geraete, Schule, abbruch);
        var a = await AuftragAsync(auftragId, abbruch);
        return await (from x in db.Q<Massenauftragsgeraet>().Where(x => x.MassenauftragId == a.Id)
                      join g in db.Q<Geraet>() on x.GeraetId equals g.Id
                      orderby x.Welle, g.Bezeichnung
                      select new Massenschrittzeile(g.Inventarnummer ?? g.Bezeichnung, x.Status, x.Welle, x.Versuche, x.Hinweis)).ToListAsync(abbruch);
    }

    // ---------- Massenaufnahme ----------

    /// <summary>
    /// Lieferung erfassen (FA-1532): Zeilen „Seriennummer;Inventarnummer“ (Lieferschein, CSV oder Scanner); Ziel Koffer bzw. Lerngruppe. Inventarnummern
    /// ohne Angabe werden fortlaufend vergeben (Präfix + Nummer).
    /// </summary>
    public async Task<(Guid Lieferung, int Geraete)> LieferungAsync(string lieferschein, string modell, Plattform plattform, Eigentumsmodell eigentum, Guid? koffer,
        Guid? lerngruppe, string zeilen, string praefix = "INV", CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Geraete, Schule, abbruch);
        var liste = zeilen.Split(['\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(z => z.Split([';', ',', '\t'], StringSplitOptions.TrimEntries)).Where(t => t[0].Length > 0 && !t[0].StartsWith("Serien", StringComparison.OrdinalIgnoreCase)).ToList();
        if (liste.Count == 0 || string.IsNullOrWhiteSpace(modell))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte Modell und mindestens eine Seriennummer angeben (eine je Zeile, optional „;Inventarnummer“).");
        }

        var doppelt = liste.GroupBy(t => t[0], StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        var bekannt = await db.Q<Geraet>().Where(g => g.SchuleId == ausfuehrung.Schule && g.Seriennummer != null).Select(g => g.Seriennummer!).ToListAsync(abbruch);
        bekannt.AddRange(await (from e in db.Q<Geraeteerwartung>()
                                join lf in db.Q<Geraetelieferung>().Where(x => x.SchuleId == ausfuehrung.Schule) on e.GeraetelieferungId equals lf.Id
                                select e.Seriennummer).ToListAsync(abbruch));
        var schonDa = liste.Select(t => t[0]).Where(s => bekannt.Contains(s, StringComparer.OrdinalIgnoreCase)).ToList();
        if (doppelt.Count > 0 || schonDa.Count > 0)
        {
            throw new FachlicherFehler("DOPPELT", $"Doppelte bzw. schon bekannte Seriennummern: {string.Join(", ", doppelt.Concat(schonDa).Take(10))}.");
        }

        var v = vorgaenge.Neu($"Gerätelieferung erfasst ({liste.Count} Geräte)");
        var l = new Geraetelieferung
        {
            SchuleId = ausfuehrung.Schule, Lieferschein = lieferschein.Trim(), Modell = modell.Trim(), Plattform = plattform, Eigentumsmodell = eigentum, GeraetepoolId = koffer,
            LerngruppeId = lerngruppe, Eingang = ausfuehrung.Heute, VorgangId = v.Id,
        };
        db.Add(l);
        var naechste = await NaechsteInventarnummerAsync(praefix, abbruch);
        foreach (var t in liste)
        {
            db.Add(new Geraeteerwartung
            {
                GeraetelieferungId = l.Id, Seriennummer = t[0], Inventarnummer = t.Length > 1 && t[1].Length > 0 ? t[1] : $"{praefix}-{naechste++:D5}",
            });
        }

        vorgaenge.Bezug(v, nameof(Geraetelieferung), l.Id);
        await db.SaveChangesAsync(abbruch);
        return (l.Id, liste.Count);
    }

    private async Task<int> NaechsteInventarnummerAsync(string praefix, CancellationToken abbruch)
    {
        var vorhanden = await db.Q<Geraet>().Where(g => g.SchuleId == ausfuehrung.Schule && g.Inventarnummer != null).Select(g => g.Inventarnummer!).ToListAsync(abbruch);
        var erwartet = await (from e in db.Q<Geraeteerwartung>()
                              join l in db.Q<Geraetelieferung>().Where(l => l.SchuleId == ausfuehrung.Schule) on e.GeraetelieferungId equals l.Id
                              select e.Inventarnummer).ToListAsync(abbruch);
        return vorhanden.Concat(erwartet).Where(n => n.StartsWith(praefix + "-", StringComparison.Ordinal))
            .Select(n => int.TryParse(n[(praefix.Length + 1)..], CultureInfo.InvariantCulture, out var z) ? z : 0).DefaultIfEmpty(0).Max() + 1;
    }

    public async Task<IReadOnlyList<(Guid Id, string Lieferschein, string Modell, int Erwartet, int Eingerichtet, string Ziel)>> LieferungenAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Geraete, Schule, abbruch);
        var liste = await db.Q<Geraetelieferung>().Where(l => l.SchuleId == ausfuehrung.Schule).OrderByDescending(l => l.Eingang).ToListAsync(abbruch);
        var ids = liste.Select(l => l.Id).ToList();
        var stand = await db.Q<Geraeteerwartung>().Where(e => ids.Contains(e.GeraetelieferungId)).GroupBy(e => e.GeraetelieferungId)
            .Select(g => new { g.Key, N = g.Count(), E = g.Count(e => e.GeraetId != null) }).ToDictionaryAsync(x => x.Key, abbruch);
        var koffer = await db.Q<Geraetepool>().Where(p => p.SchuleId == ausfuehrung.Schule).ToDictionaryAsync(p => p.Id, p => p.Name, abbruch);
        var gruppen = await db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute).ToDictionaryAsync(a => a.LerngruppeId, a => a.Name, abbruch);
        return liste.Select(l => (l.Id, l.Lieferschein, l.Modell, stand.GetValueOrDefault(l.Id)?.N ?? 0, stand.GetValueOrDefault(l.Id)?.E ?? 0,
            l.GeraetepoolId is { } k ? koffer.GetValueOrDefault(k, "?") : l.LerngruppeId is { } g ? gruppen.GetValueOrDefault(g, "?") : "ohne Ziel")).ToList();
    }

    /// <summary>Etiketten der Lieferung (Inventarnummer, Seriennummer, QR mit der Inventarnummer) als Liste für das PDF.</summary>
    public async Task<IReadOnlyList<(string Inventarnummer, string Zeile2)>> EtikettenAsync(Guid lieferung, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Geraete, Schule, abbruch);
        var l = await db.Q<Geraetelieferung>().SingleAsync(x => x.Id == lieferung && x.SchuleId == ausfuehrung.Schule, abbruch);
        return (await db.Q<Geraeteerwartung>().Where(e => e.GeraetelieferungId == l.Id).OrderBy(e => e.Inventarnummer).ToListAsync(abbruch))
            .Select(e => (e.Inventarnummer, $"{l.Modell} · SN {e.Seriennummer}")).ToList();
    }

    // ---------- Ausgabe per Scan ----------

    /// <summary>Ausgabe per Scan (FA-1532): Gerät (Inventar- oder Seriennummer) einem Kind zuordnen; das Kind per Name oder Klasse und Name.</summary>
    public async Task<string> AusgebenAsync(string geraetNummer, Guid kind, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Geraete, Schule, abbruch);
        var n = geraetNummer.Trim();
        var g = await db.Q<Geraet>().FirstOrDefaultAsync(x => x.SchuleId == ausfuehrung.Schule && x.AusgesondertAm == null && (x.Inventarnummer == n || x.Seriennummer == n), abbruch)
                ?? throw new FachlicherFehler("GERAET_UNBEKANNT", $"Kein Gerät mit der Nummer „{n}“.");
        var v = vorgaenge.Neu("Gerät ausgegeben (Scan)");
        vorgaenge.Bezug(v, nameof(Geraet), g.Id);
        var versionen = await db.Q<Geraetezuordnung>().Where(z => z.GeraetId == g.Id).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen(versionen, new Geraetezuordnung { GeraetId = g.Id, PersonId = kind }, ausfuehrung.Heute, null, v, Erfassungsart.AenderungAbDatum));
        await db.SaveChangesAsync(abbruch);
        return $"{g.Inventarnummer ?? g.Bezeichnung} → {await verzeichnis.NameAsync(kind, ausfuehrung.Heute, abbruch)}";
    }

    // ---------- Schuljahreswechsel ----------

    /// <summary>Vorschlag zum Schuljahreswechsel (FA-1533): Geräte der Abgänger zurücknehmen und zurücksetzen – als Massenaktion freizugeben.</summary>
    public async Task<Wechselvorschlag> WechselvorschlagAsync(CancellationToken abbruch = default)
    {
        var abgaenger = await AbgaengerAsync(abbruch);
        var (zeilen, _) = await AuswahlAsync(new Geraetefilter(NurAbgaenger: true), abbruch);
        return new Wechselvorschlag(abgaenger.Count, zeilen);
    }

    // ---------- Hilfen ----------

    private async Task<Massenauftrag> AuftragAsync(Guid id, CancellationToken abbruch) =>
        await db.Q<Massenauftrag>().SingleOrDefaultAsync(a => a.Id == id && a.SchuleId == ausfuehrung.Schule, abbruch)
        ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Massenauftrag gibt es nicht.");

    private async Task<Dictionary<Guid, Geraet>> GeraeteAsync(IReadOnlyList<Guid> ids, CancellationToken abbruch) =>
        await db.Q<Geraet>().Where(g => ids.Contains(g.Id)).ToDictionaryAsync(g => g.Id, abbruch);

    /// <summary>CSV des Abschlussberichts (für die Akte).</summary>
    public static string Csv(IReadOnlyList<Massenschrittzeile> zeilen)
    {
        var sb = new StringBuilder("Gerät;Welle;Stand;Versuche;Hinweis\n");
        foreach (var z in zeilen)
        {
            sb.Append(CultureInfo.InvariantCulture, $"{z.Geraet};{z.Welle};{z.Status.Anzeigetext()};{z.Versuche};{z.Hinweis}\n");
        }

        return sb.ToString();
    }
}
