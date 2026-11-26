using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Geraete;
using SchulPerfekt.Domain.Identitaet;

namespace SchulPerfekt.Application.Geraete;

/// <summary>
/// Letztes Bild je Übertragung und Gerät – nur im Arbeitsspeicher, nie in der Datenbank oder im Protokoll (FA-1526 „ohne Aufzeichnung“, FA-1528).
/// Schlüssel (Übertragung, Gerät); das Bild der Lehrkraft liegt unter <see cref="Guid.Empty"/>.
/// </summary>
public sealed class Bildschirmpuffer
{
    public const int HoechstBytes = 1_500_000;

    public sealed record Bild(byte[] Daten, DateTimeOffset Zeit);

    private readonly ConcurrentDictionary<(Guid, Guid), Bild> bilder = new();
    private readonly ConcurrentDictionary<(Guid, Guid), DateTimeOffset> abgeholt = new();

    public void Ablegen(Guid uebertragung, Guid geraet, byte[] daten, DateTimeOffset zeit) => bilder[(uebertragung, geraet)] = new(daten, zeit);

    public Bild? Holen(Guid uebertragung, Guid geraet) => bilder.GetValueOrDefault((uebertragung, geraet));

    public void Abgeholt(Guid uebertragung, Guid geraet, DateTimeOffset zeit) => abgeholt[(uebertragung, geraet)] = zeit;

    public DateTimeOffset? ZuletztAbgeholt(Guid uebertragung, Guid geraet) => abgeholt.TryGetValue((uebertragung, geraet), out var z) ? z : null;

    public void Entfernen(Guid uebertragung)
    {
        foreach (var k in bilder.Keys.Where(k => k.Item1 == uebertragung))
        {
            bilder.TryRemove(k, out _);
        }

        foreach (var k in abgeholt.Keys.Where(k => k.Item1 == uebertragung))
        {
            abgeholt.TryRemove(k, out _);
        }
    }
}

/// <summary>Weckt wartende Geräte, sobald ein Befehl für sie vorliegt (langer Abruf statt 60-Sekunden-Takt).</summary>
public sealed class Geraetesignal
{
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource> warter = new();

    public void Wecken(IEnumerable<Guid> geraete)
    {
        foreach (var g in geraete)
        {
            if (warter.TryRemove(g, out var t))
            {
                t.TrySetResult();
            }
        }
    }

    public async Task WartenAsync(Guid geraet, TimeSpan hoechstens, CancellationToken abbruch)
    {
        var t = warter.GetOrAdd(geraet, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
        await Task.WhenAny(t.Task, Task.Delay(hoechstens, abbruch));
    }
}

public sealed record Stundenangebot(Guid StundeninstanzId, Guid LerngruppeId, string Lerngruppe, string Fach, int Stunde, DateTimeOffset Ende, string? GrundOhnePlan = null);

public sealed record Schuelergeraet(Guid GeraetId, string Bezeichnung, Guid PersonId, string Person, Eigentumsmodell Eigentumsmodell, bool Eingerichtet, string? Hinweis);

public sealed record Teilnahmestand(Guid GeraetId, string Bezeichnung, string Person, DateTimeOffset? LetztesBild, DateTimeOffset? Abgeholt, bool Verbunden);

public sealed record Uebertragungsstand(Guid Id, Bildschirmrichtung Richtung, Guid LerngruppeId, DateTimeOffset Ende, bool Aktiv, bool Weitergabe,
    IReadOnlyList<Teilnahmestand> Geraete, DateTimeOffset? BildDerLehrkraft);

/// <summary>
/// Bildschirmübertragung in beide Richtungen (FA-1526) mit den Schutzregeln aus FA-1528: nur während einer eigenen Stunde mit der Lerngruppe,
/// Ende automatisch mit der Stunde, Protokoll nur mit Wer/Wann/Welche Geräte. Bilder laufen über den <see cref="Bildschirmpuffer"/>.
/// </summary>
public sealed class BildschirmDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, StundenplanDienst plan,
    Personenverzeichnis verzeichnis, Bildschirmpuffer puffer, Geraetesignal signal, Aufgaben.AufgabenDienst aufgaben)
{
    /// <summary>Höchstdauer einer Übertragung ohne Stunde laut Plan.</summary>
    public static readonly TimeSpan DauerOhnePlan = TimeSpan.FromMinutes(45);

    /// <summary>Eigene Stunden, die gerade laufen (ab 5 Minuten vor Beginn), je Lerngruppe.</summary>
    public async Task<IReadOnlyList<Stundenangebot>> StundenJetztAsync(CancellationToken abbruch = default)
    {
        var person = ausfuehrung.Person;
        var heute = ausfuehrung.Heute;
        var uhr = TimeOnly.FromDateTime(Schulzeit.Lokal(ausfuehrung.Jetzt));
        var stunden = (await plan.PersoenlichAsync(person, heute, abbruch))
            .Where(s => s.HaltendePersonen.Contains(person) && !s.Entfaellt && s.Beginn.AddMinutes(-5) <= uhr && uhr < s.Ende).ToList();
        var lgIds = stunden.SelectMany(s => s.Lerngruppen).Distinct().ToList();
        var gruppen = await db.Gueltig<Domain.Stundenplan.Lerngruppenangaben>(heute).Where(l => lgIds.Contains(l.LerngruppeId))
            .ToDictionaryAsync(l => l.LerngruppeId, l => l.Name, abbruch);
        return stunden.SelectMany(s => s.Lerngruppen.Select(lg => new Stundenangebot(s.StundeninstanzId, lg, gruppen.GetValueOrDefault(lg, s.Lerngruppentext), s.Fach,
            s.Stunde, Schulzeit.AlsUtc(s.Datum, s.Ende)))).ToList();
    }

    /// <summary>
    /// Eigene Stunde mit der Lerngruppe laut Plan (FA-1528). Stimmt der Plan nicht (kurzfristige Vertretung, getauschte Stunde), darf eine
    /// Lehrkraft mit Begründung trotzdem starten – der Datenstand verhindert nichts Wichtiges (NFA-21); die Schulleitung erhält einen Hinweis.
    /// </summary>
    private async Task<Stundenangebot> StundeAsync(Guid lerngruppeId, string? grundOhnePlan, CancellationToken abbruch)
    {
        if ((await StundenJetztAsync(abbruch)).FirstOrDefault(s => s.LerngruppeId == lerngruppeId) is { } s)
        {
            return s;
        }

        if (string.IsNullOrWhiteSpace(grundOhnePlan))
        {
            throw new FachlicherFehler("KEINE_STUNDE", "Laut Plan haben Sie gerade keine Stunde mit dieser Lerngruppe (FA-1528). Stimmt der Plan nicht, "
                                                     + "zum Beispiel bei einer kurzfristigen Vertretung, starten Sie mit kurzer Begründung – die Schulleitung erhält einen Hinweis.");
        }

        if (!await rechte.HatRolleAsync(Rolle.Lehrkraft, Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Bildschirme übertragen nur Lehrkräfte.", "Lehrkraft");
        }

        var name = await db.Gueltig<Domain.Stundenplan.Lerngruppenangaben>(ausfuehrung.Heute).Where(l => l.LerngruppeId == lerngruppeId).Select(l => l.Name)
                       .FirstOrDefaultAsync(abbruch)
                   ?? throw new FachlicherFehler("LERNGRUPPE_UNBEKANNT", "Diese Lerngruppe gibt es nicht.");
        return new Stundenangebot(Guid.Empty, lerngruppeId, name, "ohne Plan", 0, ausfuehrung.Jetzt + DauerOhnePlan, grundOhnePlan.Trim());
    }

    /// <summary>Alle Klassen der Schule – für den Start ohne Stunde laut Plan (NFA-21).</summary>
    public async Task<IReadOnlyList<Auswahl<Guid>>> KlassenAsync(CancellationToken abbruch = default) =>
        (await (from g in db.Q<Domain.Stundenplan.Lerngruppe>().Where(g => g.SchuleId == ausfuehrung.Schule && g.Art == Domain.Stundenplan.Lerngruppenart.Klasse)
                join a in db.Gueltig<Domain.Stundenplan.Lerngruppenangaben>(ausfuehrung.Heute) on g.Id equals a.LerngruppeId
                orderby a.Jahrgang, a.Name
                select new { g.Id, a.Name }).ToListAsync(abbruch)).Select(x => new Auswahl<Guid>(x.Id, x.Name)).ToList();

    /// <summary>Stundenangebot ohne Plan mit Begründung (für die Oberfläche; geprüft wird beim Start).</summary>
    public async Task<Stundenangebot> OhnePlanAsync(Guid lerngruppeId, string grund, CancellationToken abbruch = default) =>
        await StundeAsync(lerngruppeId, string.IsNullOrWhiteSpace(grund) ? null : grund, abbruch);

    /// <summary>Geräte der Kinder einer Lerngruppe (laut Geräteausgabe) mit Hinweisen je Plattform und Eigentumsmodell (FA-1527).</summary>
    public async Task<IReadOnlyList<Schuelergeraet>> GeraeteAsync(Guid lerngruppeId, CancellationToken abbruch = default)
    {
        var heute = ausfuehrung.Heute;
        var mitglieder = await plan.MitgliederAsync(lerngruppeId, heute, abbruch);
        var zuordnungen = await db.Gueltig<Geraetezuordnung>(heute).Where(z => z.PersonId != null && mitglieder.Contains(z.PersonId.Value)).ToListAsync(abbruch);
        var ids = zuordnungen.Select(z => z.GeraetId).ToList();
        var geraete = await db.Q<Geraet>().Where(g => ids.Contains(g.Id) && g.SchuleId == ausfuehrung.Schule).ToDictionaryAsync(g => g.Id, abbruch);
        var namen = await verzeichnis.KurzAsync(zuordnungen.Select(z => z.PersonId!.Value), heute, abbruch);
        return zuordnungen.Where(z => geraete.ContainsKey(z.GeraetId)).Select(z =>
        {
            var g = geraete[z.GeraetId];
            var hinweis = g.TokenPruefwert is null ? "nicht eingerichtet"
                : g.Eigentumsmodell == Eigentumsmodell.Privatgeraet ? "Privatgerät: das Kind stimmt jedes Mal selbst zu"
                : "Android fragt auf dem Gerät einmal je Sitzung nach";
            return new Schuelergeraet(g.Id, g.Bezeichnung, z.PersonId!.Value, namen[z.PersonId.Value].Anzeigename, g.Eigentumsmodell, g.TokenPruefwert is not null, hinweis);
        }).OrderBy(x => x.Person, StringComparer.CurrentCulture).ToList();
    }

    /// <summary>Schülerbildschirme ansehen (FA-1526 b): die Geräte senden, die Lehrkraft sieht Kacheln.</summary>
    public async Task<Guid> AnsehenAsync(Guid lerngruppeId, IReadOnlyCollection<Guid> geraete, string? grundOhnePlan = null, CancellationToken abbruch = default)
    {
        var stunde = await StundeAsync(lerngruppeId, grundOhnePlan, abbruch);
        var erlaubt = (await GeraeteAsync(lerngruppeId, abbruch)).Where(g => g.Eingerichtet).Select(g => g.GeraetId).ToHashSet();
        var auswahl = geraete.Where(erlaubt.Contains).Distinct().ToList();
        if (auswahl.Count == 0)
        {
            throw new FachlicherFehler("KEINE_GERAETE", "Keines der gewählten Geräte gehört zu dieser Lerngruppe oder ist eingerichtet.");
        }

        return await StartenAsync(Bildschirmrichtung.AnDieLehrkraft, stunde, auswahl, null, null, Geraetebefehlsart.BildschirmSenden, abbruch);
    }

    /// <summary>
    /// Auf allen Geräten der Lerngruppe zeigen (FA-1526 a): den Bildschirm der Lehrkraft oder – mit <paramref name="quelleGeraetId"/> – einen
    /// Schülerbildschirm aus einer laufenden Übertragung „an die Lehrkraft“. Andere Apps sind solange gesperrt.
    /// </summary>
    public async Task<Guid> ZeigenAsync(Guid lerngruppeId, Guid? quelleGeraetId, string? grundOhnePlan = null, CancellationToken abbruch = default)
    {
        var stunde = await StundeAsync(lerngruppeId, grundOhnePlan, abbruch);
        Guid? quelle = null;
        if (quelleGeraetId is { } qg)
        {
            var laufend = await LaufendeAsync(abbruch);
            quelle = laufend.FirstOrDefault(u => u.Richtung == Bildschirmrichtung.AnDieLehrkraft && u.LerngruppeId == lerngruppeId && u.Geraete.Any(g => g.GeraetId == qg))?.Id
                     ?? throw new FachlicherFehler("QUELLE_FEHLT", "Diesen Schülerbildschirm sehen Sie gerade nicht; zuerst „Bildschirme ansehen“.");
        }

        var ziele = (await GeraeteAsync(lerngruppeId, abbruch)).Where(g => g.Eingerichtet && g.GeraetId != quelleGeraetId).Select(g => g.GeraetId).ToList();
        if (ziele.Count == 0)
        {
            throw new FachlicherFehler("KEINE_GERAETE", "In dieser Lerngruppe ist kein eingerichtetes Gerät ausgegeben.");
        }

        return await StartenAsync(Bildschirmrichtung.AnDieKlasse, stunde, ziele, quelle, quelleGeraetId, Geraetebefehlsart.BildschirmZeigen, abbruch);
    }

    private async Task<Guid> StartenAsync(Bildschirmrichtung richtung, Stundenangebot stunde, IReadOnlyList<Guid> geraete, Guid? quelle, Guid? quellGeraet,
        Geraetebefehlsart befehl, CancellationToken abbruch)
    {
        var ohnePlan = stunde.GrundOhnePlan is not null;
        if (!ohnePlan)
        {
            await plan.InstanzSicherstellenAsync(stunde.StundeninstanzId, ausfuehrung.Heute, abbruch);
        }

        var v = vorgaenge.Neu($"Bildschirmübertragung {richtung.Anzeigetext()} gestartet{(ohnePlan ? " (ohne Stunde laut Plan)" : "")}", Umkehrbarkeit.NachAussenWirksam,
            stunde.GrundOhnePlan);
        var u = new Bildschirmuebertragung
        {
            SchuleId = ausfuehrung.Schule, Richtung = richtung, PersonId = ausfuehrung.Person, LerngruppeId = stunde.LerngruppeId,
            StundeninstanzId = ohnePlan ? null : stunde.StundeninstanzId, GrundOhnePlan = stunde.GrundOhnePlan, QuellUebertragungId = quelle, QuellGeraetId = quellGeraet,
            Beginn = v.Zeitpunkt, Ende = stunde.Ende, VorgangId = v.Id,
        };
        db.Add(u);
        vorgaenge.Bezug(v, nameof(Bildschirmuebertragung), u.Id);
        if (ohnePlan)
        {
            // Widerspruch zwischen Plan und Handeln: anzeigen und melden, nicht verhindern (NFA-21)
            var wer = await verzeichnis.NameAsync(ausfuehrung.Person, ausfuehrung.Heute, abbruch);
            await aufgaben.AnlegenAsync(v, Aufgaben.Aufgabenregeln.BildschirmOhnePlan, $"BildschirmOhnePlan:{u.Id:N}", nameof(Bildschirmuebertragung), u.Id,
                Rolle.Schulleitung, null, $"Bildschirmübertragung ohne Stunde laut Plan: {wer}, {stunde.Lerngruppe} – „{stunde.GrundOhnePlan}“ (Plan prüfen)",
                ausfuehrung.Jetzt.AddDays(1), "stundenplan", abbruch: abbruch);
        }
        foreach (var g in geraete)
        {
            db.Add(new Bildschirmteilnahme { BildschirmuebertragungId = u.Id, GeraetId = g });
            db.Add(new Geraetebefehl { GeraetId = g, Art = befehl, Parameter = u.Id.ToString(), VorgangId = v.Id, Erteilt = v.Zeitpunkt });
        }

        await db.SaveChangesAsync(abbruch);
        signal.Wecken(geraete);
        return u.Id;
    }

    /// <summary>
    /// Prüfungsmodus von Hand (FA-1511, NFA-21 Nr. 3): Die Lehrkraft startet ihn für gewählte Geräte ihrer Lerngruppe in der eigenen Stunde (oder mit
    /// Begründung, wenn der Plan nicht stimmt) und beendet ihn jederzeit – Beenden hängt nie am Plan. Aus dem Klausurplan kommt höchstens ein Vorschlag.
    /// </summary>
    public async Task<NaechsteSchritte> PruefungsmodusAsync(Guid lerngruppeId, IReadOnlyCollection<Guid> geraete, bool an, string? grundOhnePlan = null,
        CancellationToken abbruch = default)
    {
        if (!await rechte.HatRolleAsync(Rolle.Lehrkraft, Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Den Prüfungsmodus steuern Lehrkräfte.", "Lehrkraft");
        }

        string? grund = null;
        if (an)
        {
            grund = (await StundeAsync(lerngruppeId, grundOhnePlan, abbruch)).GrundOhnePlan;
        }

        var erlaubt = (await GeraeteAsync(lerngruppeId, abbruch)).Where(g => g.Eingerichtet && g.Eigentumsmodell != Eigentumsmodell.Privatgeraet).Select(g => g.GeraetId).ToHashSet();
        var auswahl = geraete.Where(erlaubt.Contains).Distinct().ToList();
        if (auswahl.Count == 0)
        {
            throw new FachlicherFehler("KEINE_GERAETE", "Keines der gewählten Geräte ist ein eingerichtetes Schul- oder Leihgerät dieser Lerngruppe (Privatgeräte nur Schulbereich, FA-1506).");
        }

        var v = vorgaenge.Neu(an ? "Prüfungsmodus von Hand gestartet" : "Prüfungsmodus von Hand beendet", Umkehrbarkeit.NachAussenWirksam, grund);
        foreach (var g in auswahl)
        {
            db.Add(new Geraetebefehl
            {
                GeraetId = g, Art = an ? Geraetebefehlsart.Pruefungsmodus : Geraetebefehlsart.PruefungsmodusEnde, Parameter = an ? "de.schulperfekt.geraete" : null,
                VorgangId = v.Id, Erteilt = v.Zeitpunkt,
            });
            vorgaenge.Bezug(v, nameof(Geraet), g);
        }

        await db.SaveChangesAsync(abbruch);
        signal.Wecken(auswahl);
        return NaechsteSchritte.Mit(an ? $"Prüfungsmodus für {auswahl.Count} Gerät(e) gestartet." : $"Prüfungsmodus für {auswahl.Count} Gerät(e) beendet.");
    }

    /// <summary>Beenden (Lehrkraft der Übertragung oder Schulleitung); die Geräte schließen Anzeige bzw. Aufnahme sofort.</summary>
    public async Task BeendenAsync(Guid id, CancellationToken abbruch = default)
    {
        var u = await EigeneAsync(id, abbruch);
        if (u.BeendetUm is not null)
        {
            return;
        }

        var v = vorgaenge.Neu("Bildschirmübertragung beendet", Umkehrbarkeit.NachAussenWirksam);
        vorgaenge.Bezug(v, nameof(Bildschirmuebertragung), u.Id);
        u.BeendetUm = v.Zeitpunkt;
        var geraete = await db.Q<Bildschirmteilnahme>().Where(t => t.BildschirmuebertragungId == id).Select(t => t.GeraetId).ToListAsync(abbruch);
        foreach (var g in geraete)
        {
            db.Add(new Geraetebefehl { GeraetId = g, Art = Geraetebefehlsart.BildschirmEnde, Parameter = id.ToString(), VorgangId = v.Id, Erteilt = v.Zeitpunkt });
        }

        // eine Weitergabe dieses Schülerbildschirms an die Klasse endet mit
        foreach (var w in await db.Q<Bildschirmuebertragung>().Where(x => x.QuellUebertragungId == id && x.BeendetUm == null).Select(x => x.Id).ToListAsync(abbruch))
        {
            await db.SaveChangesAsync(abbruch);
            await BeendenAsync(w, abbruch);
        }

        await db.SaveChangesAsync(abbruch);
        puffer.Entfernen(id);
        signal.Wecken(geraete);
    }

    private async Task<Bildschirmuebertragung> EigeneAsync(Guid id, CancellationToken abbruch)
    {
        var u = await db.Q<Bildschirmuebertragung>().SingleOrDefaultAsync(x => x.Id == id && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UEBERTRAGUNG_UNBEKANNT", "Diese Bildschirmübertragung gibt es nicht.");
        if (u.PersonId != ausfuehrung.Person && !await rechte.HatRolleAsync(Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Eine Bildschirmübertragung sieht und steuert nur die Lehrkraft, die sie gestartet hat.", "Lehrkraft der Stunde");
        }

        return u;
    }

    private bool Aktiv(Bildschirmuebertragung u) => u.BeendetUm is null && ausfuehrung.Jetzt < u.Ende;

    public async Task<IReadOnlyList<Uebertragungsstand>> LaufendeAsync(CancellationToken abbruch = default)
    {
        var person = ausfuehrung.Person;
        var jetzt = ausfuehrung.Jetzt;
        var ids = await db.Q<Bildschirmuebertragung>().Where(u => u.PersonId == person && u.BeendetUm == null && u.Ende > jetzt).Select(u => u.Id).ToListAsync(abbruch);
        var liste = new List<Uebertragungsstand>();
        foreach (var id in ids)
        {
            liste.Add(await StandAsync(id, abbruch));
        }

        return liste;
    }

    public async Task<Uebertragungsstand> StandAsync(Guid id, CancellationToken abbruch = default)
    {
        var u = await EigeneAsync(id, abbruch);
        var teilnahmen = await (from t in db.Q<Bildschirmteilnahme>().Where(t => t.BildschirmuebertragungId == id)
                                join g in db.Q<Geraet>() on t.GeraetId equals g.Id
                                select new { g.Id, g.Bezeichnung }).ToListAsync(abbruch);
        var zuordnung = await db.Gueltig<Geraetezuordnung>(ausfuehrung.Heute).Where(z => teilnahmen.Select(t => t.Id).Contains(z.GeraetId) && z.PersonId != null).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(zuordnung.Select(z => z.PersonId!.Value), ausfuehrung.Heute, abbruch);
        return new Uebertragungsstand(u.Id, u.Richtung, u.LerngruppeId, u.Ende, Aktiv(u), u.QuellUebertragungId is not null,
            teilnahmen.Select(t =>
            {
                var p = zuordnung.FirstOrDefault(z => z.GeraetId == t.Id)?.PersonId;
                var bild = puffer.Holen(id, t.Id)?.Zeit;
                var abgeholt = puffer.ZuletztAbgeholt(id, t.Id);
                var verbunden = (bild ?? abgeholt) is { } z && ausfuehrung.Jetzt - z < TimeSpan.FromSeconds(10);
                return new Teilnahmestand(t.Id, t.Bezeichnung, p is { } pid ? namen[pid].Anzeigename : "–", bild, abgeholt, verbunden);
            }).OrderBy(t => t.Person, StringComparer.CurrentCulture).ToList(),
            puffer.Holen(id, Guid.Empty)?.Zeit);
    }

    // ---------- Bilder: Lehrkraft ----------

    public async Task LehrkraftBildAsync(Guid id, byte[] bild, CancellationToken abbruch = default)
    {
        var u = await EigeneAsync(id, abbruch);
        Pruefen(u, bild);
        if (u.Richtung != Bildschirmrichtung.AnDieKlasse || u.QuellUebertragungId is not null)
        {
            throw new FachlicherFehler("FALSCHE_RICHTUNG", "In diese Übertragung sendet nicht die Lehrkraft.");
        }

        puffer.Ablegen(id, Guid.Empty, bild, ausfuehrung.Jetzt);
    }

    public async Task<byte[]?> LehrkraftHolenAsync(Guid id, Guid geraetId, CancellationToken abbruch = default)
    {
        var u = await EigeneAsync(id, abbruch);
        return u.Richtung == Bildschirmrichtung.AnDieLehrkraft ? puffer.Holen(id, geraetId)?.Daten : null;
    }

    // ---------- Bilder: Geräte-App ----------

    /// <summary>Gerät sendet ein Bild seiner Übertragung „an die Lehrkraft“.</summary>
    public async Task GeraetBildAsync(Geraet g, Guid id, byte[] bild, CancellationToken abbruch = default)
    {
        var u = await TeilnahmeAsync(g, id, Bildschirmrichtung.AnDieLehrkraft, abbruch);
        Pruefen(u, bild);
        puffer.Ablegen(id, g.Id, bild, ausfuehrung.Jetzt);
    }

    /// <summary>Gerät holt das aktuelle Bild einer Übertragung „an die Klasse“ (Lehrkraft oder weitergegebener Schülerbildschirm).</summary>
    public async Task<byte[]?> GeraetHolenAsync(Geraet g, Guid id, CancellationToken abbruch = default)
    {
        var u = await TeilnahmeAsync(g, id, Bildschirmrichtung.AnDieKlasse, abbruch);
        if (!Aktiv(u))
        {
            throw new FachlicherFehler("UEBERTRAGUNG_BEENDET", "Die Bildschirmübertragung ist beendet.");
        }

        puffer.Abgeholt(id, g.Id, ausfuehrung.Jetzt);
        return (u.QuellUebertragungId is { } q && u.QuellGeraetId is { } qg ? puffer.Holen(q, qg) : puffer.Holen(id, Guid.Empty))?.Daten;
    }

    private async Task<Bildschirmuebertragung> TeilnahmeAsync(Geraet g, Guid id, Bildschirmrichtung richtung, CancellationToken abbruch)
    {
        var u = await db.Q<Bildschirmuebertragung>().SingleOrDefaultAsync(x => x.Id == id && x.SchuleId == g.SchuleId && x.Richtung == richtung, abbruch);
        if (u is null || !await db.Q<Bildschirmteilnahme>().AnyAsync(t => t.BildschirmuebertragungId == id && t.GeraetId == g.Id, abbruch))
        {
            throw new FachlicherFehler("UEBERTRAGUNG_BEENDET", "Dieses Gerät gehört nicht (mehr) zu der Bildschirmübertragung.");
        }

        return u;
    }

    private void Pruefen(Bildschirmuebertragung u, byte[] bild)
    {
        if (!Aktiv(u))
        {
            throw new FachlicherFehler("UEBERTRAGUNG_BEENDET", "Die Bildschirmübertragung ist beendet.");
        }

        if (bild.Length is 0 or > Bildschirmpuffer.HoechstBytes || bild[0] != 0xFF || bild[1] != 0xD8)
        {
            throw new FachlicherFehler("BILD_UNGUELTIG", "Erwartet wird ein JPEG-Bild bis 1,5 MB.");
        }
    }
}
