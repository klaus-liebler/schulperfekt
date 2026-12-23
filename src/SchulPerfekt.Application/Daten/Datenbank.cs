using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Application.Daten;

/// <summary>
/// Datenzugriff der Anwendung (Port). Das Modell entsteht per Konvention aus allen Fachklassen mit <see cref="ZeitlichkeitAttribute"/>;
/// Fremdschlüssel werden aus den Namen der Id-Spalten abgeleitet (<see cref="Fremdschluessel"/>). Die PostgreSQL-Besonderheiten
/// (Ausschlussbedingungen, Collation, nur-anhängendes Protokoll) ergänzt die Infrastruktur.
/// </summary>
public abstract class Datenbank(DbContextOptions optionen)
    : Microsoft.AspNetCore.Identity.EntityFrameworkCore.IdentityUserContext<CorePerfect.Sicherheit.Anmeldekonto, Guid,
        Microsoft.AspNetCore.Identity.IdentityUserClaim<Guid>, Microsoft.AspNetCore.Identity.IdentityUserLogin<Guid>,
        Microsoft.AspNetCore.Identity.IdentityUserToken<Guid>, Microsoft.AspNetCore.Identity.IdentityUserPasskey<Guid>>(optionen)
{
    public static IReadOnlyList<Type> Entitaetstypen { get; } = typeof(Vorgang).Assembly.GetTypes()
        .Where(t => t is { IsClass: true, IsAbstract: false } && t.GetCustomAttribute<ZeitlichkeitAttribute>() is not null)
        .OrderBy(t => t.FullName, StringComparer.Ordinal)
        .ToList();

    public IQueryable<T> Q<T>() where T : class => Set<T>();

    /// <summary>Aktuelle Versionen (aktueller Wissensstand), gültig am Tag.</summary>
    public IQueryable<T> Gueltig<T>(DateOnly tag) where T : BitemporaleVersion =>
        Set<T>().Where(v => v.ErsetztDurchId == null && v.GueltigVon <= tag && (v.GueltigBis == null || tag < v.GueltigBis));

    /// <summary>Stichtagsabfrage: gültig am Tag, bekannt zum Zeitpunkt (bitemporal, FK-00).</summary>
    public IQueryable<T> AlsStichtag<T>(DateOnly tag, DateTimeOffset bekanntAm) where T : BitemporaleVersion =>
        Set<T>().Where(v => v.GueltigVon <= tag && (v.GueltigBis == null || tag < v.GueltigBis)
                            && v.ErfasstDurch.Zeitpunkt <= bekanntAm
                            && (v.ErsetztDurch == null || bekanntAm < v.ErsetztDurch.Zeitpunkt));

    /// <summary>Aktuelle Versionen, die den Zeitraum [von, bis) überschneiden.</summary>
    public IQueryable<T> Ueberschneidend<T>(DateOnly von, DateOnly? bis) where T : BitemporaleVersion =>
        Set<T>().Where(v => v.ErsetztDurchId == null && (bis == null || v.GueltigVon < bis) && (v.GueltigBis == null || von < v.GueltigBis));

    /// <summary>Wendet eine Änderung aus <see cref="Zeitachse"/> an (ersetzte Versionen sind schon markiert).</summary>
    public void Anwenden<T>(Zeitachse.Aenderung<T> aenderung) where T : BitemporaleVersion => Set<T>().AddRange(aenderung.Neu);

    protected override void ConfigureConventions(ModelConfigurationBuilder konventionen)
    {
        // Aufzählungen als Text: lesbar in der Datenbank und robust gegen Umsortieren.
        konventionen.Properties<Enum>().HaveConversion<string>().HaveMaxLength(60);
        konventionen.Properties<decimal>().HavePrecision(12, 4);
        // Zeitpunkte immer in UTC speichern (FK-00 R1), auch wenn ein Wert mit lokalem Versatz entsteht.
        konventionen.Properties<DateTimeOffset>().HaveConversion<UtcKonverter>();
        konventionen.Properties<DateTimeOffset?>().HaveConversion<UtcKonverter>();
    }

    protected override void OnModelCreating(ModelBuilder modell)
    {
        base.OnModelCreating(modell);   // ASP.NET Core Identity (Anmeldekonten, Verknüpfungen, Passkeys …; Baustein Zugang)
        CorePerfect.Sicherheit.AnmeldeModell.Konfigurieren(modell);
        foreach (var typ in Entitaetstypen)
        {
            var e = modell.Entity(typ);
            e.ToTable(typ.Name);
            if (typ == typeof(Domain.Betrieb.Protokolleintrag))
            {
                e.HasKey(nameof(Domain.Betrieb.Protokolleintrag.Nummer));
            }

            if (typeof(BitemporaleVersion).IsAssignableFrom(typ))
            {
                e.HasOne(typeof(Vorgang), nameof(BitemporaleVersion.ErfasstDurch)).WithMany()
                    .HasForeignKey(nameof(BitemporaleVersion.ErfasstDurchId)).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(typeof(Vorgang), nameof(BitemporaleVersion.ErsetztDurch)).WithMany()
                    .HasForeignKey(nameof(BitemporaleVersion.ErsetztDurchId)).OnDelete(DeleteBehavior.Restrict);
                var schluessel = typ.GetCustomAttribute<ZeitlichkeitAttribute>()!.Schluessel;
                if (schluessel.Count > 0)
                {
                    e.HasIndex(schluessel.ToArray());
                }
            }

            foreach (var p in typ.GetProperties().Where(p => p.CanWrite && (p.PropertyType == typeof(Guid) || p.PropertyType == typeof(Guid?))))
            {
                if (p.Name is "Id" or nameof(BitemporaleVersion.ErfasstDurchId) or nameof(BitemporaleVersion.ErsetztDurchId))
                {
                    continue;
                }

                var ziel = Fremdschluessel.Ziel(typ, p.Name);
                if (ziel is not null)
                {
                    e.HasOne(ziel).WithMany().HasForeignKey(p.Name).OnDelete(DeleteBehavior.Restrict);
                }
                else
                {
                    e.HasIndex(p.Name);
                }
            }

            foreach (var p in typ.GetProperties().Where(p => p.CanWrite && p.PropertyType == typeof(string)))
            {
                if (!Fremdschluessel.LangeTexte.Contains(p.Name))
                {
                    e.Property(p.Name).HasMaxLength(400);
                }
            }
        }

        Einschraenkungen(modell);
        ModellErgaenzen(modell);
    }

    /// <summary>Eindeutigkeiten, die fachlich gelten.</summary>
    private static void Einschraenkungen(ModelBuilder m)
    {
        m.Entity<Domain.Identitaet.Konto>().HasIndex(k => k.PersonId).IsUnique();
        m.Entity<Domain.Identitaet.Konto>().HasIndex(k => k.Benutzername).IsUnique();
        m.Entity<Domain.Aufgaben.Aufgabe>().HasIndex(a => new { a.SchuleId, a.Schluessel }).IsUnique();
        m.Entity<Domain.Stundenplan.Stundeninstanz>().HasIndex(s => new { s.Datum, s.Stunde, s.UnterrichtId }).IsUnique();
        m.Entity<Domain.Stundenplan.Planstand>().HasIndex(p => new { p.SchuljahrId, p.Nummer }).IsUnique();
        m.Entity<Domain.Vertretung.Vertretungsplanstand>().HasIndex(p => new { p.SchuleId, p.Datum, p.Nummer }).IsUnique();
        m.Entity<Domain.Betrieb.Ereignisverarbeitung>().HasIndex(v => new { v.EreignisId, v.Empfaenger }).IsUnique();
        m.Entity<Domain.Mandanten.Schule>().HasIndex(s => s.Schulnummer).IsUnique();
        m.Entity<Domain.Personen.Merkmalart>().HasIndex(s => s.Schluessel).IsUnique();
        m.Entity<Domain.Dokumente.Dokument>().HasIndex(d => d.Pruefcode).IsUnique();
        m.Entity<Domain.Schuljahreswechsel.Wechsellauf>().HasIndex(l => new { l.VorhabenId, l.Nummer }).IsUnique();
        m.Entity<Domain.Aufnahme.Entscheidungslauf>().HasIndex(l => new { l.VerfahrenId, l.Nummer }).IsUnique();
        m.Entity<Domain.Stundenplan.Kalendereintrag>().Property(e => e.Kennung).HasMaxLength(CorePerfect.Kalender.Ferienkalender.HoechstlaengeKennung);
        m.Entity<Domain.Querschnitt.Kalenderabo>().HasIndex(l => l.Pruefwert).IsUnique();
        m.Entity<Domain.Betrieb.AusgehendesEreignis>().HasIndex(l => l.Zeitpunkt);
    }

    /// <summary>Anbieterspezifische Ergänzungen (Collation, Erweiterungen).</summary>
    protected virtual void ModellErgaenzen(ModelBuilder modell)
    {
    }
}

/// <summary>Speichert Zeitpunkte als UTC.</summary>
public sealed class UtcKonverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTimeOffset, DateTimeOffset>(v => v.ToUniversalTime(), v => v);

/// <summary>
/// Leitet aus dem Namen einer Id-Spalte die Zieltabelle ab (z. B. KindId → Person, KlasseId → Lerngruppe). Spalten, die bewusst auf
/// verschiedene Gegenstände zeigen (BezugId, GegenstandId, BereichId, ZielId), sind ohne Fremdschlüssel; ein Architekturtest prüft,
/// dass jede andere Id-Spalte aufgelöst wird.
/// </summary>
public static class Fremdschluessel
{
    public static readonly IReadOnlySet<string> Polymorph = new HashSet<string>
    {
        "BezugId", "GegenstandId", "BereichId", "ZielId", "LagerortId", "UebergeordnetId", "KorbBereichId",
    };

    public static readonly IReadOnlySet<string> LangeTexte = new HashSet<string>
    {
        "Inhalt", "Text", "Begruendung", "Bemerkung", "Klartext", "Fehler", "Zeugen", "NichtAbbildbar", "Anmerkung", "Erklaerung", "Notizen",
    };

    private static readonly Dictionary<string, string> Synonyme = new()
    {
        ["Kind"] = "Person", ["KindA"] = "Person", ["KindB"] = "Person", ["GewuenschtesKind"] = "Person", ["GesperrtePerson"] = "Person",
        ["AbsenderPerson"] = "Person", ["ErteiltDurch"] = "Person", ["KorbPerson"] = "Person", ["BearbeitendePerson"] = "Person",
        ["VertretungPerson"] = "Person", ["EmpfaengerPerson"] = "Person", ["UebungsPerson"] = "Person", ["KlassenleitungPerson"] = "Person",
        ["Lehrkraft"] = "Person", ["PersonA"] = "Person", ["PersonB"] = "Person", ["Gruppe"] = "ManuelleGruppe",
        ["Korrigiert"] = "Stundeneintrag",
        ["Klasse"] = "Lerngruppe", ["QuellKlasse"] = "Lerngruppe", ["VorgaengerKlasse"] = "Lerngruppe", ["Klassenraum"] = "Raum",
        ["ErstelltDurch"] = "Vorgang", ["FreigegebenDurch"] = "Vorgang", ["GemeldetDurch"] = "Vorgang", ["EntfallenDurch"] = "Vorgang",
        ["MachtRueckgaengig"] = "Vorgang", ["VersandVorgang"] = "Vorgang", ["EntscheidungVorgang"] = "Vorgang", ["ErzeugtDurch"] = "Vorgang",
        ["ImAuftragVonKonto"] = "Konto",
        ["Verfahren"] = "Aufnahmeverfahren", ["Vorhaben"] = "Wechselvorhaben", ["Zweck"] = "Einwilligungszweck",
        ["Antrag"] = "Beurlaubungsantrag", ["Erfassung"] = "Anwesenheitserfassung", ["VonSchuljahr"] = "Schuljahr",
        ["NachSchuljahr"] = "Schuljahr", ["NeuausstellungVon"] = "Dokument", ["Bescheid"] = "Dokument", ["Bericht"] = "Dokument",
        ["Vorlage"] = "Dokumentvorlage", ["Vorlagenversion"] = "Dokumentvorlagenversion", ["Zertifikat"] = "Nutzerzertifikat",
        ["Postausgang"] = "Postausgangseintrag", ["EingeloestFuerGeraet"] = "Geraet", ["QuellUebertragung"] = "Bildschirmuebertragung", ["QuellGeraet"] = "Geraet", ["Ereignis"] = "AusgehendesEreignis",
        ["Trockenlauf"] = "Wechsellauf", ["Veranstaltung"] = "SchulischeVeranstaltung", ["ZielStundeninstanz"] = "Stundeninstanz",
        ["Text"] = "Einwilligungstext", ["Ersthelfer"] = "Person", ["AusgeloestVon"] = "Person", ["ErfasstVon"] = "Person", ["ErstelltVon"] = "Person", ["Beurteilung"] = "Gefaehrdungsbeurteilung", ["Ausbildungslehrkraft"] = "Person", ["Mitglied"] = "Vereinsmitglied", ["UebernommenVon"] = "Person", ["AbholendePerson"] = "Person", ["Verantwortlich"] = "Person", ["Autor"] = "Person", ["Zustaendig"] = "Person", ["Gastgeber"] = "Person", ["Begleitperson"] = "Person", ["Leitung"] = "Person", ["AntwortDokument"] = "Dokument", ["BerichtigtDurch"] = "Verbandbucheintrag", ["StornoVon"] = "Mensabuchung", ["UmsetzungDurch"] = "Person", ["BestelltVon"] = "Person", ["GenehmigtDurch"] = "Vorgang", ["Eltern"] = "Person", ["Melder"] = "Person", ["GebuchtVon"] = "Person", ["FreigegebenVon"] = "Person", ["FokusLernapp"] = "Lernapp", ["Elternordner"] = "Ordner", ["BestaetigtVon"] = "Person", ["BesitzerPerson"] = "Person", ["VorlageInhalt"] = "Dateiinhalt", ["Stufengruppe"] = "Lerngruppe", ["Zielgruppe"] = "Lerngruppe", ["VorgeschlagenVonPerson"] = "Person", ["FreigegebenVonPerson"] = "Person",
    };

    private static readonly Dictionary<(string Typ, string Spalte), string> Ausnahmen = new()
    {
        [("Planstand", "VorgaengerId")] = "Planstand",
        [("Zwischenstand", "AufgabeId")] = "AufgabeAnLerngruppe",
        [("Laufregel", "LaufId")] = "Planungslauf",
        [("Verletzung", "LaufId")] = "Planungslauf",
        [("Vorschlagsentscheidung", "LaufId")] = "Planungslauf",
        [("Vertretungsplanstand", "LaufId")] = "Planungslauf",
        [("Befund", "LaufId")] = "Wechsellauf",
        [("WechselFreigabe", "LaufId")] = "Wechsellauf",
        [("Pruefauftrag", "LaufId")] = "Wechsellauf",
        [("Laufergebnis", "LaufId")] = "Entscheidungslauf",
        [("LaufFreigabe", "LaufId")] = "Entscheidungslauf",
        [("Zertifikatsperre", "ZertifikatId")] = "Nutzerzertifikat",
        [("Wahl", "ProtokollId")] = "Dokument",
        [("Sprechtag", "VeroeffentlichtePlanungId")] = "Sprechtagsplanung",
        [("Fortbildungsentscheidung", "AntragId")] = "Fortbildungsantrag",
    };

    private static readonly Dictionary<string, Type> TypNachName = Datenbank.Entitaetstypen.ToDictionary(t => t.Name);

    public static Type? Ziel(Type typ, string spalte)
    {
        if (Polymorph.Contains(spalte))
        {
            return null;
        }

        if (Ausnahmen.TryGetValue((typ.Name, spalte), out var ausnahme))
        {
            return TypNachName[ausnahme];
        }

        var name = spalte[..^2];
        if (Synonyme.TryGetValue(name, out var synonym))
        {
            name = synonym;
        }

        return TypNachName.GetValueOrDefault(name);
    }
}
