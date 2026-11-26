using System.Runtime.CompilerServices;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Application.Kern;

/// <summary>
/// Wer handelt gerade, für welche Schule, über welchen Kanal und in welchem Ausführungskontext (je Anfrage bzw. Hintergrundlauf).
/// Die Oberfläche setzt die Werte nach der Anmeldung; Hintergrunddienste setzen „Automatik“ mit Regel.
/// </summary>
public sealed class Ausfuehrung(TimeProvider zeit)
{
    public Guid? KontoId { get; set; }

    public Guid? PersonId { get; set; }

    public Guid? SchuleId { get; set; }

    public Kanal Kanal { get; set; } = Kanal.Verwaltung;

    public Ausfuehrungskontext Kontext { get; set; } = Ausfuehrungskontext.Echtbetrieb;

    /// <summary>Bei Automatik: Name der Regel (FK-00 R7).</summary>
    public string? Regel { get; set; }

    /// <summary>Anmeldung mit zweitem Faktor (FK-01 R6: nötig für Freigaberollen).</summary>
    public bool ZweiterFaktor { get; set; }

    /// <summary>Im Trockenlauf: der Lauf, zu dem gesammelte Ausgänge gehören.</summary>
    public Guid? TrockenlaufId { get; set; }

    public TimeProvider Zeit { get; } = zeit;

    public DateTimeOffset Jetzt => Zeit.GetUtcNow();

    public DateOnly Heute => Schulzeit.Heute(Zeit);

    public Guid Schule => SchuleId ?? throw new FachlicherFehler("SCHULE_FEHLT", "Bitte zuerst eine Schule wählen.");

    public Guid Person => PersonId ?? throw new FachlicherFehler("NICHT_ANGEMELDET", "Bitte zuerst anmelden.");

    /// <summary>Für Hintergrundläufe: Automatik einer Regel an einer Schule.</summary>
    public Ausfuehrung AlsAutomatik(Guid? schuleId, string regel, Ausfuehrungskontext kontext = Ausfuehrungskontext.Echtbetrieb)
    {
        KontoId = null;
        PersonId = null;
        SchuleId = schuleId;
        Kanal = Kanal.Automatik;
        Regel = regel;
        Kontext = kontext;
        return this;
    }
}

/// <summary>Legt Vorgänge an und veröffentlicht Ereignisse in derselben Transaktion (FK-00 R8).</summary>
public sealed class Vorgaenge(Datenbank db, Ausfuehrung ausfuehrung)
{
    /// <summary>Letzter vergebener Zeitpunkt je Uhr (eine Uhr im Betrieb; in Tests hat jede Testumgebung ihre eigene, die sich nicht beeinflussen).</summary>
    private static readonly ConditionalWeakTable<TimeProvider, StrongBox<long>> LetzteZeitpunkte = new();

    /// <summary>Nach einem Sprung der Spielzeit zurück (FK-14 A3): die eindeutige Erfassungszeit beginnt wieder beim Zeitpunkt der Uhr.</summary>
    public static void UhrZuruecksetzen(TimeProvider uhr) => Interlocked.Exchange(ref LetzteZeitpunkte.GetValue(uhr, _ => new StrongBox<long>()).Value, 0);

    /// <summary>Streng steigende Erfassungszeit (Mikrosekunden wie PostgreSQL), damit die Reihenfolge der Vorgänge eindeutig ist.</summary>
    private static DateTimeOffset Eindeutig(TimeProvider uhr, DateTimeOffset jetzt)
    {
        var letzter = LetzteZeitpunkte.GetValue(uhr, _ => new StrongBox<long>());
        var ticks = jetzt.UtcTicks - (jetzt.UtcTicks % 10);
        long alt, neu;
        do
        {
            alt = Interlocked.Read(ref letzter.Value);
            neu = Math.Max(ticks, alt + 10);
        }
        while (Interlocked.CompareExchange(ref letzter.Value, neu, alt) != alt);
        return new DateTimeOffset(neu, TimeSpan.Zero);
    }

    public Vorgang Neu(string art, Umkehrbarkeit umkehrbarkeit = Umkehrbarkeit.Umkehrbar, string? grund = null, Guid? schuleId = null)
    {
        var zeitpunkt = Eindeutig(ausfuehrung.Zeit, ausfuehrung.Jetzt);
        var v = new Vorgang
        {
            Id = Ids.Neu(zeitpunkt),
            Art = art,
            Zeitpunkt = zeitpunkt,
            KontoId = ausfuehrung.KontoId,
            Regel = ausfuehrung.KontoId is null ? ausfuehrung.Regel ?? "System" : null,
            Kanal = ausfuehrung.Kanal,
            Grund = string.IsNullOrWhiteSpace(grund) ? null : grund.Trim(),
            Kontext = ausfuehrung.Kontext,
            Umkehrbarkeit = umkehrbarkeit,
            SchuleId = schuleId ?? ausfuehrung.SchuleId,
        };
        db.Add(v);
        return v;
    }

    public void Bezug(Vorgang v, string gegenstandsart, Guid gegenstandId) =>
        db.Add(new VorgangBezug { VorgangId = v.Id, Gegenstandsart = gegenstandsart, GegenstandId = gegenstandId });

    /// <summary>Ereignis in den Ausgang (gleiche Transaktion wie der Vorgang).</summary>
    public void Ereignis(Vorgang v, string art, string gegenstandsart, Guid gegenstandId, DateOnly? datum = null)
    {
        db.Add(new AusgehendesEreignis
        {
            Id = Ids.Neu(v.Zeitpunkt),
            SchuleId = v.SchuleId,
            VorgangId = v.Id,
            Art = art,
            Gegenstandsart = gegenstandsart,
            GegenstandId = gegenstandId,
            Datum = datum,
            Zeitpunkt = v.Zeitpunkt,
            Kontext = v.Kontext,
        });
    }
}

/// <summary>Bekannte Ereignisarten (FK-00 „Ereignisse und Wirkungsketten“).</summary>
public static class Ereignisarten
{
    public const string SchuelerabwesenheitGemeldet = "Schuelerabwesenheit.Gemeldet";
    public const string SchuelerabwesenheitGeaendert = "Schuelerabwesenheit.Geaendert";
    public const string BeschaeftigtenabwesenheitGemeldet = "Beschaeftigtenabwesenheit.Gemeldet";
    public const string PlanstandFreigegeben = "Planstand.Freigegeben";
    public const string VertretungsplanFreigegeben = "Vertretungsplan.Freigegeben";
    public const string AnwesenheitErfasst = "Anwesenheit.Erfasst";

    /// <summary>Beobachtung widerspricht dem Datenstand: krank bzw. abwesend gemeldet, aber im Unterricht (NFA-21).</summary>
    public const string AnwesenheitWiderspruch = "Anwesenheit.Widerspruch";
    public const string FamilienbeziehungGeaendert = "Familienbeziehung.Geaendert";
    public const string ZugehoerigkeitBegonnen = "Zugehoerigkeit.Begonnen";
    public const string ZugehoerigkeitBeendet = "Zugehoerigkeit.Beendet";
    public const string NachrichtVersendet = "Nachricht.Versendet";
    public const string BestaetigungEingegangen = "Bestaetigung.Eingegangen";
    public const string BeurlaubungGenehmigt = "Beurlaubung.Genehmigt";
    public const string EntschuldigungEingereicht = "Entschuldigung.Eingereicht";
    public const string RegelBestaetigt = "Regel.Bestaetigt";
    public const string KontaktaenderungBeantragt = "Kontaktaenderung.Beantragt";
    public const string SchuljahreswechselScharf = "Schuljahreswechsel.ScharfGeschaltet";
    public const string AufnahmeVerbindlich = "Aufnahme.Verbindlich";
}

/// <summary>Empfänger von Ereignissen im Prozess (Idempotenz über Ereignis-Id × Name, FK-00 R8).</summary>
public interface IEreignisempfaenger
{
    string Name { get; }

    bool Interessiert(string art);

    Task VerarbeitenAsync(AusgehendesEreignis ereignis, CancellationToken abbruch);
}
