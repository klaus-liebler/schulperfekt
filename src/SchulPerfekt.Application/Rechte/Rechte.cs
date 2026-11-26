using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Domain.Vertretung;

namespace SchulPerfekt.Application.Rechte;

/// <summary>Fachliche Gruppe von Angaben mit Schutzstufe (FK-00 „Datenkategorien“, FK-01).</summary>
public enum Datenkategorie
{
    Stammdaten,
    Kontakt,
    Familie,
    Sperren,
    Anwesenheit,
    Fehlzeitgruende,
    Klassenbuch,
    Stundenplan,
    Vertretung,
    [Description("Abwesenheitsgründe Beschäftigte")]
    AbwesenheitsgrundBeschaeftigte,
    Nachrichten,
    Einwilligungen,
    Gesundheit,
    Planung,
    Aufnahme,
    Schuljahreswechsel,
    Dokumente,
    Protokoll,
    Konten,
    Rollen,
    Geraete,
    [Description("KI")]
    Ki,
    Schulregeln,
    /// <summary>Betriebsstand: Sicherungen, Läufe, Zustellung (Fahrplan I6).</summary>
    Betrieb,
    /// <summary>Lagebild bei Räumung und Bedrohung, Übungen (Modul 12).</summary>
    Notfall,
    /// <summary>Verbandbuch und Unfallanzeigen (Modul 12).</summary>
    Unfall,
    /// <summary>Offene Ganztagsschule: Buchungen, Anwesenheit, Abholung (FA-510).</summary>
    Ganztag,
    /// <summary>Leistungsnachweise, Noten, Kompetenzraster, Zeugnisse (Modul 6).</summary>
    Leistung,
    /// <summary>Förderpläne und pädagogische Notizen (Modul 7).</summary>
    [Description("Förderung")]
    Foerderung,
    /// <summary>Veranstaltungen, Ausflüge, Elternsprechtag (Modul 9, FA-807).</summary>
    Termine,
    /// <summary>Gremien, Wahlen, Ämter (Modul 33).</summary>
    Mitwirkung,
    /// <summary>Amtliche Statistik, Ausfallstatistik (Modul 17).</summary>
    Statistik,
    /// <summary>Lern-Apps: Katalog, Freigabe, Freischaltung je Lerngruppe (Modul 14).</summary>
    [Description("Lern-Apps")]
    Lernapps,
    /// <summary>Kurswahlen der Oberstufe, Wahlpflicht- und AG-Wahlen (FA-308, FA-309).</summary>
    Kurswahl,
    /// <summary>Raumbelegung, Buchungen, Ausleihe (Modul 10).</summary>
    [Description("Räume und Ausleihe")]
    Raeume,
    /// <summary>Mängel, Prüffristen, Schlüssel (Modul 11).</summary>
    [Description("Gebäude")]
    Gebaeude,
    /// <summary>Deputat, Anrechnungen, Mehrarbeit, Fortbildung, Nachweise (Modul 13) – keine Personalakte.</summary>
    Personal,
    /// <summary>Einsammlungen, Kassenbücher, Auslagen (Modul 16).</summary>
    Finanzen,
    /// <summary>Anonyme Stimmungsabfragen, nur zusammengefasst ab der Mindestgröße (Modul 24, FA-2403).</summary>
    Wohlbefinden,
    /// <summary>Anonyme Meldungen an das Beratungsteam (Modul 24, FA-2401) – ausschließlich für das Beratungsteam, auch nicht für die Schulleitung.</summary>
    Kummerkasten,
    /// <summary>Fundbüro (Modul 23, FA-2304).</summary>
    [Description("Fundbüro")]
    Fundbuero,
    /// <summary>Förderverein: eigener Bereich, getrennt vom Schulbetrieb (Modul 23, FA-2301) – auch nicht für die Schulleitung.</summary>
    [Description("Förderverein")]
    Foerderverein,
    /// <summary>ePortfolio, Wettbewerbe, Berufsorientierung (Modul 26).</summary>
    Portfolio,
    /// <summary>Sportfeste, Sport- und Schwimmabzeichen, Schwimmfähigkeit (Modul 27).</summary>
    Sport,
    /// <summary>Gefährdungsbeurteilungen und Unterweisungen (Modul 28).</summary>
    Arbeitsschutz,
    /// <summary>Ausbildung im Vorbereitungsdienst, Praxissemester, Praktika (Modul 28).</summary>
    Ausbildung,
    /// <summary>Schulprogramm, Konzepte, Fortbildungsplan (Modul 29).</summary>
    Schulprogramm,
    /// <summary>Neuigkeiten, öffentliche Feeds, Infoabende (Modul 30).</summary>
    [Description("Öffentlichkeitsarbeit")]
    Oeffentlichkeit,
    /// <summary>Telefonnotizen, Rückrufe, Sprachagent (Modul 31).</summary>
    Telefonie,
    /// <summary>Fallbearbeitung im Beratungsteam (Modul 24, FA-2402) – eigene Vertraulichkeitsstufe, auch nicht für die Schulleitung.</summary>
    [Description("Beratungsfälle")]
    Beratung,
    /// <summary>Kinderschutzvorgänge (Modul 7, FA-704): Lehrkräfte und Personal melden, sehen danach aber nur Schulleitung und Beratungsteam.</summary>
    Kinderschutz,
    /// <summary>Beschwerden von Eltern und Dritten (Modul 24, FA-2405).</summary>
    Beschwerden,
    /// <summary>Schülerausweise, Besucher, Schließfächer (Modul 25).</summary>
    Campus,
    /// <summary>Speiseplan, Bestellungen und Mensakonten (Modul 25, FA-2504).</summary>
    Mensa,
}

public enum Taetigkeit
{
    Lesen,
    Erfassen,
    Aendern,
    Freigeben,
    Exportieren,
}

/// <summary>Worauf sich eine Prüfung bezieht: Schule und optional Lerngruppe(n) bzw. Person (Kind).</summary>
public sealed record Gegenstandsbereich(Guid SchuleId, IReadOnlyCollection<Guid>? Lerngruppen = null, Guid? PersonId = null, int? Jahrgang = null)
{
    public static Gegenstandsbereich Schule(Guid schuleId) => new(schuleId);
}

/// <summary>Eine Rolle der Person mit Bereich und Herkunft („Klassenleitung 2b laut Klassenzuordnung seit 01.08.“).</summary>
public sealed record WirksameRolle(Rolle Rolle, Bereichsart Bereichsart, IReadOnlyCollection<Guid> Bereich, string Herkunft, DateOnly? Bis);

/// <summary>Schritt der Prüfung für das Werkzeug „Warum darf X das (nicht)?“.</summary>
public sealed record Pruefschritt(int Nummer, string Text, bool Bestanden);

public sealed record Rechtepruefung(Freigabe Ergebnis, IReadOnlyList<Pruefschritt> Schritte, IReadOnlyList<WirksameRolle> Rollen);

/// <summary>Berechtigungen je Rolle (FK-01 „Standardrollen“): Rolle × Datenkategorie × Tätigkeiten.</summary>
public static class Berechtigungen
{
    private static readonly Taetigkeit[] Alle = Enum.GetValues<Taetigkeit>();
    private static readonly Taetigkeit[] Lesen = [Taetigkeit.Lesen];
    private static readonly Taetigkeit[] LesenErfassen = [Taetigkeit.Lesen, Taetigkeit.Erfassen];
    private static readonly Taetigkeit[] Pflegen = [Taetigkeit.Lesen, Taetigkeit.Erfassen, Taetigkeit.Aendern];
    private static readonly Taetigkeit[] LesenExportieren = [Taetigkeit.Lesen, Taetigkeit.Exportieren];
    private static readonly Taetigkeit[] PflegenExportieren = [Taetigkeit.Lesen, Taetigkeit.Erfassen, Taetigkeit.Aendern, Taetigkeit.Exportieren];

    private static readonly Dictionary<Rolle, Dictionary<Datenkategorie, Taetigkeit[]>> Matrix = new()
    {
        [Rolle.Schulleitung] = Enum.GetValues<Datenkategorie>().Where(k => k is not (Datenkategorie.Gesundheit or Datenkategorie.Protokoll or Datenkategorie.Kummerkasten
                or Datenkategorie.Foerderverein or Datenkategorie.Beratung))
            .ToDictionary(k => k, _ => Alle),
        [Rolle.Sekretariat] = new()
        {
            [Datenkategorie.Stammdaten] = Pflegen, [Datenkategorie.Kontakt] = Pflegen, [Datenkategorie.Familie] = Pflegen,
            [Datenkategorie.Sperren] = Pflegen, [Datenkategorie.Fehlzeitgruende] = Pflegen, [Datenkategorie.Anwesenheit] = Lesen,
            [Datenkategorie.Nachrichten] = Pflegen, [Datenkategorie.Einwilligungen] = Pflegen, [Datenkategorie.Dokumente] = Pflegen,
            [Datenkategorie.Konten] = Pflegen, [Datenkategorie.Aufnahme] = Pflegen, [Datenkategorie.Schuljahreswechsel] = Pflegen,
            [Datenkategorie.Stundenplan] = Lesen, [Datenkategorie.Vertretung] = Lesen, [Datenkategorie.AbwesenheitsgrundBeschaeftigte] = LesenErfassen,
            [Datenkategorie.Geraete] = Pflegen, [Datenkategorie.Gesundheit] = Pflegen, [Datenkategorie.Notfall] = Pflegen,
            [Datenkategorie.Unfall] = Pflegen, [Datenkategorie.Ganztag] = Pflegen, [Datenkategorie.Leistung] = Lesen,
            [Datenkategorie.Termine] = Pflegen, [Datenkategorie.Mitwirkung] = Pflegen, [Datenkategorie.Statistik] = LesenExportieren,
            [Datenkategorie.Raeume] = Pflegen, [Datenkategorie.Gebaeude] = Pflegen, [Datenkategorie.Personal] = PflegenExportieren,
            [Datenkategorie.Finanzen] = PflegenExportieren, [Datenkategorie.Fundbuero] = Pflegen, [Datenkategorie.Sport] = Lesen,
            [Datenkategorie.Oeffentlichkeit] = Pflegen, [Datenkategorie.Telefonie] = Pflegen, [Datenkategorie.Schulprogramm] = Lesen,
            [Datenkategorie.Beschwerden] = Pflegen, [Datenkategorie.Campus] = Pflegen, [Datenkategorie.Mensa] = Pflegen,
        },
        [Rolle.Vertretungsplanung] = new()
        {
            [Datenkategorie.Vertretung] = Alle, [Datenkategorie.AbwesenheitsgrundBeschaeftigte] = Pflegen, [Datenkategorie.Stundenplan] = Lesen,
            [Datenkategorie.Planung] = Alle, [Datenkategorie.Stammdaten] = Lesen,
        },
        [Rolle.Stundenplanung] = new()
        {
            [Datenkategorie.Stundenplan] = Alle, [Datenkategorie.Planung] = Alle, [Datenkategorie.Stammdaten] = Lesen, [Datenkategorie.Kurswahl] = Pflegen,
        },
        [Rolle.Koordination] = new()
        {
            [Datenkategorie.Stammdaten] = Lesen, [Datenkategorie.Aufnahme] = LesenErfassen, [Datenkategorie.Schuljahreswechsel] = LesenErfassen,
            [Datenkategorie.Planung] = LesenErfassen, [Datenkategorie.Termine] = Pflegen, [Datenkategorie.Statistik] = Lesen,
            [Datenkategorie.Kurswahl] = PflegenExportieren, [Datenkategorie.Schulprogramm] = Pflegen, [Datenkategorie.Oeffentlichkeit] = Pflegen,
            [Datenkategorie.Portfolio] = LesenErfassen,
        },
        [Rolle.Systemverwaltung] = new()
        {
            [Datenkategorie.Konten] = Alle, [Datenkategorie.Rollen] = Pflegen, [Datenkategorie.Geraete] = Alle, [Datenkategorie.Ki] = Alle,
            [Datenkategorie.Stammdaten] = Lesen, [Datenkategorie.Betrieb] = Alle, [Datenkategorie.Lernapps] = Pflegen,
        },
        [Rolle.Datenschutzbeauftragte] = new() { [Datenkategorie.Protokoll] = Lesen, [Datenkategorie.Ki] = Lesen },
        [Rolle.Lehrkraft] = new()
        {
            [Datenkategorie.Stundenplan] = Lesen, [Datenkategorie.Vertretung] = Lesen, [Datenkategorie.Stammdaten] = Lesen,
            [Datenkategorie.Planung] = LesenErfassen, [Datenkategorie.Nachrichten] = LesenErfassen,
            [Datenkategorie.Notfall] = LesenErfassen, [Datenkategorie.Unfall] = LesenErfassen, [Datenkategorie.Termine] = LesenErfassen,
            [Datenkategorie.Lernapps] = Lesen, [Datenkategorie.Raeume] = LesenErfassen, [Datenkategorie.Gebaeude] = LesenErfassen,
            [Datenkategorie.Fundbuero] = LesenErfassen, [Datenkategorie.Sport] = LesenErfassen, [Datenkategorie.Arbeitsschutz] = Lesen,
            [Datenkategorie.Schulprogramm] = Lesen, [Datenkategorie.Ausbildung] = Lesen, [Datenkategorie.Kinderschutz] = [Taetigkeit.Erfassen],
            [Datenkategorie.Campus] = LesenErfassen,
        },
        [Rolle.Paedagogik] = new()
        {
            [Datenkategorie.Stundenplan] = Lesen, [Datenkategorie.Vertretung] = Lesen, [Datenkategorie.Stammdaten] = Lesen,
            [Datenkategorie.Notfall] = LesenErfassen, [Datenkategorie.Unfall] = LesenErfassen, [Datenkategorie.Ganztag] = Pflegen, [Datenkategorie.Termine] = Lesen,
            [Datenkategorie.Raeume] = LesenErfassen, [Datenkategorie.Gebaeude] = LesenErfassen,
            [Datenkategorie.Gesundheit] = Lesen, [Datenkategorie.Kontakt] = Lesen, [Datenkategorie.Familie] = Lesen,
            [Datenkategorie.Foerderung] = LesenErfassen, [Datenkategorie.Fundbuero] = LesenErfassen, [Datenkategorie.Schulprogramm] = Lesen,
            [Datenkategorie.Kinderschutz] = [Taetigkeit.Erfassen], [Datenkategorie.Campus] = LesenErfassen, [Datenkategorie.Mensa] = Pflegen,
        },
        [Rolle.Unterrichtend] = new()
        {
            [Datenkategorie.Klassenbuch] = Pflegen, [Datenkategorie.Anwesenheit] = Pflegen, [Datenkategorie.Kontakt] = Lesen,
            [Datenkategorie.Stammdaten] = Lesen, [Datenkategorie.Nachrichten] = Pflegen, [Datenkategorie.Dokumente] = LesenErfassen,
            [Datenkategorie.Gesundheit] = Lesen, [Datenkategorie.Leistung] = Pflegen, [Datenkategorie.Foerderung] = LesenErfassen,
            [Datenkategorie.Portfolio] = LesenErfassen,
        },
        [Rolle.VertretungInStunde] = new()
        {
            [Datenkategorie.Klassenbuch] = Pflegen, [Datenkategorie.Anwesenheit] = Pflegen, [Datenkategorie.Stammdaten] = Lesen,
            [Datenkategorie.Gesundheit] = Lesen,
        },
        [Rolle.Klassenleitung] = new()
        {
            [Datenkategorie.Klassenbuch] = Alle, [Datenkategorie.Anwesenheit] = Alle, [Datenkategorie.Fehlzeitgruende] = Alle,
            [Datenkategorie.Kontakt] = Lesen, [Datenkategorie.Stammdaten] = Lesen, [Datenkategorie.Nachrichten] = Alle,
            [Datenkategorie.Dokumente] = Pflegen, [Datenkategorie.Einwilligungen] = Lesen, [Datenkategorie.Konten] = LesenErfassen,
            [Datenkategorie.Gesundheit] = Lesen, [Datenkategorie.Ganztag] = Lesen, [Datenkategorie.Leistung] = Pflegen, [Datenkategorie.Foerderung] = Pflegen,
            [Datenkategorie.Termine] = Pflegen, [Datenkategorie.Mitwirkung] = Pflegen, [Datenkategorie.Lernapps] = PflegenExportieren,
            [Datenkategorie.Finanzen] = Pflegen, [Datenkategorie.Kurswahl] = PflegenExportieren, [Datenkategorie.Wohlbefinden] = Pflegen,
            [Datenkategorie.Portfolio] = Pflegen, [Datenkategorie.Sport] = Lesen,
        },
        // Beratungslehrkraft einer Jahrgangsstufe (Oberstufe): berät zu Kurswahlen und Laufbahn, ohne die Rechte der Stufenleitung
        [Rolle.Beratung] = new() { [Datenkategorie.Kurswahl] = Pflegen, [Datenkategorie.Stammdaten] = Lesen, [Datenkategorie.Leistung] = Lesen },
        [Rolle.Schueler] = new() { [Datenkategorie.Stundenplan] = Lesen, [Datenkategorie.Klassenbuch] = Lesen, [Datenkategorie.Nachrichten] = Lesen, [Datenkategorie.Kurswahl] = LesenErfassen,
            [Datenkategorie.Wohlbefinden] = LesenErfassen, [Datenkategorie.Kummerkasten] = [Taetigkeit.Erfassen], [Datenkategorie.Portfolio] = Pflegen },
        // Schulsozialarbeit und Vertrauenslehrkräfte: lesen und beantworten anonyme Meldungen, sehen Stimmungen nur zusammengefasst
        [Rolle.Beratungsteam] = new() { [Datenkategorie.Kummerkasten] = Alle, [Datenkategorie.Wohlbefinden] = Lesen, [Datenkategorie.Beratung] = Alle,
            [Datenkategorie.Kinderschutz] = Alle },
        [Rolle.Sorgeberechtigt] = new()
        {
            [Datenkategorie.Stammdaten] = Lesen, [Datenkategorie.Stundenplan] = Lesen, [Datenkategorie.Vertretung] = Lesen,
            [Datenkategorie.Fehlzeitgruende] = LesenErfassen, [Datenkategorie.Anwesenheit] = Lesen, [Datenkategorie.Nachrichten] = LesenErfassen,
            [Datenkategorie.Einwilligungen] = Pflegen, [Datenkategorie.Kontakt] = LesenErfassen, [Datenkategorie.Klassenbuch] = Lesen,
            [Datenkategorie.Gesundheit] = LesenErfassen, [Datenkategorie.Ganztag] = LesenErfassen, [Datenkategorie.Leistung] = Lesen,
            [Datenkategorie.Foerderung] = LesenErfassen, [Datenkategorie.Termine] = LesenErfassen, [Datenkategorie.Mitwirkung] = Lesen, [Datenkategorie.Kurswahl] = Lesen,
            [Datenkategorie.Portfolio] = Lesen, [Datenkategorie.Sport] = Lesen, [Datenkategorie.Kummerkasten] = [Taetigkeit.Erfassen],
            [Datenkategorie.Mensa] = LesenErfassen,
        },
        [Rolle.Krisenteam] = new()
        {
            [Datenkategorie.Stammdaten] = Lesen, [Datenkategorie.Kontakt] = Lesen, [Datenkategorie.Notfall] = Alle, [Datenkategorie.Unfall] = Lesen,
            [Datenkategorie.Gesundheit] = Lesen,
        },
        [Rolle.Fachschaftsmitglied] = new() { [Datenkategorie.Planung] = Lesen },
        [Rolle.Haustechnik] = new() { [Datenkategorie.Gebaeude] = Alle, [Datenkategorie.Raeume] = Pflegen, [Datenkategorie.Fundbuero] = Pflegen,
            [Datenkategorie.Arbeitsschutz] = LesenErfassen, [Datenkategorie.Campus] = LesenErfassen },
        [Rolle.Foerderverein] = new() { [Datenkategorie.Foerderverein] = Alle },
        [Rolle.Sicherheitsbeauftragte] = new() { [Datenkategorie.Arbeitsschutz] = Alle, [Datenkategorie.Gebaeude] = LesenErfassen },
        [Rolle.Ausbildungsbeauftragte] = new() { [Datenkategorie.Ausbildung] = Alle, [Datenkategorie.Stundenplan] = Lesen, [Datenkategorie.Stammdaten] = Lesen },
        // Schulbegleitung (FA-705): nur das begleitete Kind (Bereich Person), nur lesen, was für die Begleitung nötig ist
        [Rolle.Schulbegleitung] = new()
        {
            [Datenkategorie.Stammdaten] = Lesen, [Datenkategorie.Stundenplan] = Lesen, [Datenkategorie.Vertretung] = Lesen, [Datenkategorie.Gesundheit] = Lesen,
            [Datenkategorie.Foerderung] = Lesen,
        },
        [Rolle.Ersthelfer] = new() { [Datenkategorie.Unfall] = LesenErfassen, [Datenkategorie.Notfall] = Lesen },
        // außerhalb der Schule: nur, was ausdrücklich für sie bestimmt ist (FA-1802, FA-1901); Einzeldaten von Kindern nie
        [Rolle.Schultraeger] = new() { [Datenkategorie.Gebaeude] = Pflegen, [Datenkategorie.Statistik] = Lesen },
        [Rolle.Schulaufsicht] = new() { [Datenkategorie.Statistik] = Lesen },
        [Rolle.Gremienamt] = new() { [Datenkategorie.Nachrichten] = LesenErfassen, [Datenkategorie.Mitwirkung] = Lesen },
        [Rolle.Beschaeftigt] = new()
        {
            [Datenkategorie.Stundenplan] = Lesen, [Datenkategorie.Vertretung] = Lesen, [Datenkategorie.Notfall] = LesenErfassen, [Datenkategorie.Unfall] = LesenErfassen,
            [Datenkategorie.Raeume] = LesenErfassen, [Datenkategorie.Gebaeude] = LesenErfassen, [Datenkategorie.Fundbuero] = LesenErfassen,
            [Datenkategorie.Arbeitsschutz] = Lesen, [Datenkategorie.Schulprogramm] = Lesen, [Datenkategorie.Kinderschutz] = [Taetigkeit.Erfassen],
            [Datenkategorie.Campus] = LesenErfassen,
        },
    };

    public static bool Erlaubt(Rolle rolle, Datenkategorie kategorie, Taetigkeit taetigkeit) =>
        Matrix.TryGetValue(rolle, out var k) && k.TryGetValue(kategorie, out var t) && t.Contains(taetigkeit);

    public static IEnumerable<Rolle> RollenMit(Datenkategorie kategorie, Taetigkeit taetigkeit) =>
        Matrix.Where(m => m.Value.TryGetValue(kategorie, out var t) && t.Contains(taetigkeit)).Select(m => m.Key);

    public static Schutzstufe Schutzstufe(Datenkategorie kategorie) => kategorie switch
    {
        Datenkategorie.Stammdaten or Datenkategorie.Stundenplan or Datenkategorie.Vertretung => Domain.Gemeinsam.Schutzstufe.OeffentlichInDerSchule,
        Datenkategorie.Familie or Datenkategorie.Sperren or Datenkategorie.AbwesenheitsgrundBeschaeftigte or Datenkategorie.Fehlzeitgruende
            or Datenkategorie.Einwilligungen or Datenkategorie.Leistung or Datenkategorie.Foerderung or Datenkategorie.Unfall => Domain.Gemeinsam.Schutzstufe.Sensibel,
        Datenkategorie.Gesundheit or Datenkategorie.Kummerkasten or Datenkategorie.Beratung or Datenkategorie.Kinderschutz => Domain.Gemeinsam.Schutzstufe.Besonders,
        _ => Domain.Gemeinsam.Schutzstufe.Intern,
    };

    /// <summary>Rollen, die Freigaben erteilen, brauchen einen zweiten Faktor (FK-01 R6).</summary>
    public static bool BrauchtZweitenFaktor(Taetigkeit t) => t == Taetigkeit.Freigeben;

    public static string Text(Rolle r) => r switch
    {
        Rolle.Schulleitung => "Schulleitung",
        Rolle.Sekretariat => "Sekretariat",
        Rolle.Vertretungsplanung => "Vertretungsplanung",
        Rolle.Stundenplanung => "Stundenplanung",
        Rolle.Koordination => "Koordination",
        Rolle.Systemverwaltung => "Systemverwaltung",
        Rolle.Datenschutzbeauftragte => "Datenschutzbeauftragte/r",
        Rolle.Krisenteam => "Krisenteam",
        Rolle.Beratungsteam => "Beratungsteam (Schulsozialarbeit, Vertrauenslehrkraft)",
        Rolle.Schultraeger => "Schulträger",
        Rolle.Schulaufsicht => "Schulaufsicht",
        Rolle.Lehrkraft => "Lehrkraft",
        Rolle.Paedagogik => "pädagogische Fachkraft",
        Rolle.Beschaeftigt => "Beschäftigte/r",
        Rolle.Gremienamt => "Gremienamt",
        Rolle.Haustechnik => "Haustechnik",
        Rolle.Unterrichtend => "unterrichtend",
        Rolle.Klassenleitung => "Klassenleitung bzw. Stufenleitung",
        Rolle.Beratung => "Beratungslehrkraft",
        Rolle.VertretungInStunde => "Vertretung in Stunde",
        Rolle.Schueler => "Schüler/in",
        Rolle.Sorgeberechtigt => "Sorgeberechtigte/r",
        Rolle.Ersthelfer => "Ersthelfer/in",
        Rolle.Foerderverein => "Förderverein (Vorstand)",
        Rolle.Sicherheitsbeauftragte => "Sicherheitsbeauftragte/r",
        Rolle.Ausbildungsbeauftragte => "Ausbildungsbeauftragte/r",
        Rolle.Schulbegleitung => "Schulbegleitung",
        _ => "Fachschaftsmitglied",
    };
}

/// <summary>
/// Rechteprüfung im Dienst (FK-01 R1, Ablauf „Rechteprüfung“): Konto aktiv, Zugehörigkeit, Rollen zum Zeitpunkt (vergeben + abgeleitet),
/// Bereich, Berechtigung, Sperren, Ergebnis mit Grundcode. Lesezugriffe ab „sensibel“ werden protokolliert (FK-00 R6).
/// Abgeleitete Rollen werden nie gespeichert (FK-00 R3); Zwischenspeicher nur je Anfrage.
/// </summary>
public sealed class Rechtepruefer(Datenbank db, Ausfuehrung ausfuehrung, Familienmodell familie, IProtokoll protokoll)
{
    private readonly Dictionary<(Guid, Guid, DateOnly), IReadOnlyList<WirksameRolle>> zwischenspeicher = [];

    public async Task<IReadOnlyList<WirksameRolle>> RollenAsync(Guid personId, Guid schuleId, DateOnly tag, CancellationToken abbruch = default)
    {
        if (zwischenspeicher.TryGetValue((personId, schuleId, tag), out var vorhanden))
        {
            return vorhanden;
        }

        var rollen = new List<WirksameRolle>();
        foreach (var v in await db.Gueltig<Rollenvergabe>(tag).Where(r => r.PersonId == personId && r.SchuleId == schuleId).ToListAsync(abbruch))
        {
            rollen.Add(new WirksameRolle(v.Rolle, v.Bereichsart, [v.BereichId], $"vergeben seit {v.GueltigVon:dd.MM.yyyy}", v.GueltigBis?.AddDays(-1)));
        }

        var beschaeftigung = await db.Gueltig<Beschaeftigung>(tag).Where(b => b.PersonId == personId && b.SchuleId == schuleId).SingleOrDefaultAsync(abbruch);
        if (beschaeftigung is not null)
        {
            var rolle = beschaeftigung.Art switch
            {
                Beschaeftigungsart.Lehrkraft => Rolle.Lehrkraft,
                Beschaeftigungsart.Verwaltung or Beschaeftigungsart.Hausmeister => Rolle.Beschaeftigt, // keine pädagogische Aufgabe: keine Gesundheitsdaten
                _ => Rolle.Paedagogik,
            };
            rollen.Add(new WirksameRolle(rolle, Bereichsart.Schule, [schuleId], $"Beschäftigung „{beschaeftigung.Art.Anzeigetext()}“ seit {beschaeftigung.GueltigVon:dd.MM.yyyy}",
                beschaeftigung.GueltigBis?.AddDays(-1)));
            if (beschaeftigung.Art == Beschaeftigungsart.Hausmeister)
            {
                rollen.Add(new WirksameRolle(Rolle.Haustechnik, Bereichsart.Schule, [schuleId], "Beschäftigung „Hausmeister“", beschaeftigung.GueltigBis?.AddDays(-1)));
            }
        }

        var unterrichtete = await (from ul in db.Gueltig<UnterrichtLehrkraft>(tag)
                                   join u in db.Q<Domain.Stundenplan.Unterricht>() on ul.UnterrichtId equals u.Id
                                   join lg in db.Gueltig<UnterrichtLerngruppe>(tag) on u.Id equals lg.UnterrichtId
                                   where ul.PersonId == personId && u.SchuleId == schuleId
                                   select lg.LerngruppeId).Distinct().ToListAsync(abbruch);
        if (unterrichtete.Count > 0)
        {
            rollen.Add(new WirksameRolle(Rolle.Unterrichtend, Bereichsart.Lerngruppe, unterrichtete, "laut Unterrichtsverteilung", null));
        }

        foreach (var kl in await db.Gueltig<Klassenleitung>(tag).Where(k => k.PersonId == personId).ToListAsync(abbruch))
        {
            var angaben = await db.Gueltig<Lerngruppenangaben>(tag).Where(a => a.LerngruppeId == kl.KlasseId).Select(a => new { a.Name, a.Jahrgang }).FirstOrDefaultAsync(abbruch);
            // Jahrgangsstufe der Oberstufe: dieselbe Zuordnung heißt „Stufenleitung“; Beratungslehrkräfte bekommen nur die Beratungsrolle
            var stufe = angaben?.Jahrgang >= 11;
            var art = kl.Funktion switch
            {
                Klassenleitungsfunktion.Leitung => stufe ? "Stufenleitung" : "Klassenleitung",
                Klassenleitungsfunktion.Beratung => "Beratung",
                _ => "Stellvertretung",
            };
            rollen.Add(new WirksameRolle(kl.Funktion == Klassenleitungsfunktion.Beratung ? Rolle.Beratung : Rolle.Klassenleitung, Bereichsart.Lerngruppe, [kl.KlasseId],
                $"{art} {angaben?.Name} laut {(stufe ? "Stufenzuordnung" : "Klassenzuordnung")} seit {kl.GueltigVon:dd.MM.yyyy}", kl.GueltigBis?.AddDays(-1)));
        }

        var vertretungen = await VertretungsgruppenAsync(personId, schuleId, tag, abbruch);
        if (vertretungen.Count > 0)
        {
            rollen.Add(new WirksameRolle(Rolle.VertretungInStunde, Bereichsart.Lerngruppe, vertretungen, $"freigegebene Vertretung am {tag:dd.MM.yyyy}", tag));
        }

        var eigeneGruppen = await db.Gueltig<Lerngruppenmitgliedschaft>(tag).Where(m => m.PersonId == personId).Select(m => m.LerngruppeId).ToListAsync(abbruch);
        if (await db.Gueltig<Zugehoerigkeit>(tag).AnyAsync(z => z.PersonId == personId && z.SchuleId == schuleId && z.Art == Zugehoerigkeitsart.Schueler, abbruch))
        {
            rollen.Add(new WirksameRolle(Rolle.Schueler, Bereichsart.Person, [personId], "Schüler/in laut Zugehörigkeit", null));
        }

        _ = eigeneGruppen;
        // Gewählte Ämter in Klassengremien (FA-3305): Rolle nur für die Amtszeit, nie von Hand vergeben
        var aemter = await (from a in db.Gueltig<Domain.Mitwirkung.Amtsinhabe>(tag).Where(a => a.PersonId == personId)
                            join g in db.Q<Domain.Mitwirkung.Gremium>().Where(g => g.SchuleId == schuleId && g.LerngruppeId != null) on a.GremiumId equals g.Id
                            select new { a.Amt, g.Art, Gruppe = g.LerngruppeId!.Value, a.GueltigBis }).ToListAsync(abbruch);
        foreach (var amt in aemter)
        {
            rollen.Add(new WirksameRolle(Rolle.Gremienamt, Bereichsart.Lerngruppe, [amt.Gruppe], $"{amt.Amt.Anzeigetext()} der {amt.Art.Anzeigetext()} laut Wahl", amt.GueltigBis?.AddDays(-1)));
        }

        var begleitet = await db.Q<Domain.Foerderung.Schulbegleitung>()
            .Where(b => b.BegleitpersonId == personId && b.SchuleId == schuleId && b.Von <= tag && (b.Bis == null || tag <= b.Bis)).Select(b => b.KindId).ToListAsync(abbruch);
        if (begleitet.Count > 0)
        {
            rollen.Add(new WirksameRolle(Rolle.Schulbegleitung, Bereichsart.Person, begleitet, "laut Schulbegleitung", null));
        }

        var kinder = await familie.KinderVonAsync(personId, Befugnis.Auskunft, tag, abbruch);
        var kinderDerSchule = await db.Gueltig<Zugehoerigkeit>(tag)
            .Where(z => kinder.Contains(z.PersonId) && z.SchuleId == schuleId && (z.Art == Zugehoerigkeitsart.Schueler || z.Art == Zugehoerigkeitsart.Angemeldet))
            .Select(z => z.PersonId).Distinct().ToListAsync(abbruch);
        kinderDerSchule.Remove(personId);
        if (kinderDerSchule.Count > 0)
        {
            rollen.Add(new WirksameRolle(Rolle.Sorgeberechtigt, Bereichsart.Person, kinderDerSchule, "laut Familienmodell (Befugnis Auskunft)", null));
        }

        zwischenspeicher[(personId, schuleId, tag)] = rollen;
        return rollen;
    }

    /// <summary>Lerngruppen, die die Person am Tag laut freigegebenem Vertretungsplan vertritt (FK-01 R4, nur dieser Tag).</summary>
    private async Task<List<Guid>> VertretungsgruppenAsync(Guid personId, Guid schuleId, DateOnly tag, CancellationToken abbruch)
    {
        var stand = await db.Q<Vertretungsplanstand>().Where(v => v.SchuleId == schuleId && v.Datum == tag && v.Status == Planstatus.Freigegeben)
            .OrderByDescending(v => v.Nummer).Select(v => (Guid?)v.Id).FirstOrDefaultAsync(abbruch);
        if (stand is null)
        {
            return [];
        }

        return await (from m in db.Q<Massnahme>()
                      join s in db.Q<Stundeninstanz>() on m.StundeninstanzId equals s.Id
                      join lg in db.Gueltig<UnterrichtLerngruppe>(tag) on s.UnterrichtId equals lg.UnterrichtId
                      where m.VertretungsplanstandId == stand && m.LehrkraftId == personId
                      select lg.LerngruppeId).Distinct().ToListAsync(abbruch);
    }

    private async Task<string> NameAsync(Guid personId, DateOnly tag, CancellationToken abbruch) =>
        await db.Gueltig<Personenname>(tag).Where(n => n.PersonId == personId).Select(n => (n.Rufname ?? n.Vorname) + " " + n.Nachname).FirstOrDefaultAsync(abbruch)
        ?? "Der Person";

    public async Task<Rechtepruefung> PruefenMitSchrittenAsync(Guid personId, Taetigkeit taetigkeit, Datenkategorie kategorie, Gegenstandsbereich bereich,
        DateOnly tag, CancellationToken abbruch = default)
    {
        var schritte = new List<Pruefschritt>();
        var konto = await db.Q<Konto>().Where(k => k.PersonId == personId).SingleOrDefaultAsync(abbruch);
        var status = konto is null ? null : await db.Gueltig<KontoStatusVersion>(tag).Where(s => s.KontoId == konto.Id).Select(s => (Kontostatus?)s.Status).SingleOrDefaultAsync(abbruch);
        var aktiv = status is Kontostatus.Aktiv;
        schritte.Add(new(1, aktiv ? "Konto ist aktiv" : "Konto ist nicht aktiv", aktiv));
        if (!aktiv)
        {
            return new(Freigabe.Nein("KONTO_GESPERRT", "Das Konto ist nicht aktiv."), schritte, []);
        }

        var zugehoerig = await db.Gueltig<Zugehoerigkeit>(tag).AnyAsync(z => z.PersonId == personId && z.SchuleId == bereich.SchuleId, abbruch)
                         || (await familie.KinderVonAsync(personId, Befugnis.Auskunft, tag, abbruch)).Count > 0;
        schritte.Add(new(2, zugehoerig ? "Zugehörigkeit zur Schule besteht" : "keine Zugehörigkeit zur Schule", zugehoerig));
        if (!zugehoerig)
        {
            return new(Freigabe.Nein("NICHT_SICHTBAR", "Nicht gefunden."), schritte, []);
        }

        var rollen = await RollenAsync(personId, bereich.SchuleId, tag, abbruch);
        schritte.Add(new(3, $"Rollen zum {tag:dd.MM.yyyy}: {string.Join(", ", rollen.Select(r => Berechtigungen.Text(r.Rolle)))}", rollen.Count > 0));

        var imBereich = rollen.Where(r => ImBereich(r, bereich)).ToList();
        schritte.Add(new(4, imBereich.Count > 0 ? $"im Bereich von: {string.Join(", ", imBereich.Select(r => Berechtigungen.Text(r.Rolle)))}" : "Gegenstand liegt in keinem Bereich", imBereich.Count > 0));

        var erlaubend = imBereich.Where(r => Berechtigungen.Erlaubt(r.Rolle, kategorie, taetigkeit)).ToList();
        schritte.Add(new(5, erlaubend.Count > 0 ? $"erlaubt durch {Berechtigungen.Text(erlaubend[0].Rolle)} ({erlaubend[0].Herkunft})" : $"keine Rolle erlaubt „{taetigkeit.Anzeigetext()}“ für „{kategorie.Anzeigetext()}“", erlaubend.Count > 0));

        // Schritt 6: Sperren gehen vor (R2), nur für die Elternrolle relevant.
        if (bereich.PersonId is { } kind && erlaubend.All(r => r.Rolle == Rolle.Sorgeberechtigt))
        {
            var gesperrt = await db.Gueltig<Sperre>(tag).AnyAsync(s => s.KindId == kind && s.GesperrtePersonId == personId
                                                                       && (s.Art == Sperrart.Auskunftssperre || s.Art == Sperrart.Kontaktsperre), abbruch);
            schritte.Add(new(6, gesperrt ? "Sperre aus dem Familienmodell" : "keine Sperre", !gesperrt));
            if (gesperrt)
            {
                return new(Freigabe.Nein("SPERRE", "Bitte wenden Sie sich an das Sekretariat."), schritte, rollen);
            }
        }
        else
        {
            schritte.Add(new(6, "keine Sperre betroffen", true));
        }

        if (erlaubend.Count == 0)
        {
            var wer = string.Join(" oder ", Berechtigungen.RollenMit(kategorie, taetigkeit).Select(Berechtigungen.Text).Distinct().Take(3));
            var recht = $"{taetigkeit.Anzeigetext()}: {kategorie.Anzeigetext()}";
            var text = personId == ausfuehrung.PersonId
                ? $"Dafür fehlt Ihnen das Recht ({recht})."
                : $"{await NameAsync(personId, tag, abbruch)} fehlt dafür das Recht ({recht}).";
            return new(Freigabe.Nein("KEIN_RECHT", text, wer), schritte, rollen);
        }

        if (Berechtigungen.BrauchtZweitenFaktor(taetigkeit) && !ausfuehrung.ZweiterFaktor && ausfuehrung.PersonId == personId)
        {
            schritte.Add(new(7, "Freigabe braucht Anmeldung mit zweitem Faktor", false));
            return new(Freigabe.Nein("ZWEITER_FAKTOR", "Freigaben brauchen eine Anmeldung mit zweitem Faktor (FK-01 R6).", null,
                new Sprungziel("Zweiten Faktor einrichten", "konto")), schritte, rollen);
        }

        if (taetigkeit == Taetigkeit.Lesen && Berechtigungen.Schutzstufe(kategorie) >= Schutzstufe.Sensibel)
        {
            await protokoll.SchreibenAsync(Protokollart.Lesezugriff, bereich.SchuleId, ausfuehrung.KontoId, kategorie.ToString(), bereich.PersonId,
                $"Lesezugriff {kategorie} durch Rolle {erlaubend[0].Rolle}", abbruch);
        }

        return new(Freigabe.Ja, schritte, rollen);
    }

    private static bool ImBereich(WirksameRolle r, Gegenstandsbereich g) => r.Bereichsart switch
    {
        Bereichsart.Schule or Bereichsart.Standort or Bereichsart.Fachschaft => true,
        Bereichsart.Lerngruppe => g.Lerngruppen is { } lg ? lg.Any(r.Bereich.Contains) : g.PersonId is null,
        Bereichsart.Person => g.PersonId is { } p && r.Bereich.Contains(p),
        Bereichsart.Jahrgang => g.Jahrgang is not null,
        _ => false,
    };

    /// <summary>Prüfung für die angemeldete Person.</summary>
    public async Task<Freigabe> PruefenAsync(Taetigkeit taetigkeit, Datenkategorie kategorie, Gegenstandsbereich bereich, CancellationToken abbruch = default)
    {
        if (ausfuehrung.PersonId is null)
        {
            return ausfuehrung.Kanal == Kanal.Automatik ? Freigabe.Ja : Freigabe.Nein("NICHT_ANGEMELDET", "Bitte zuerst anmelden.");
        }

        return (await PruefenMitSchrittenAsync(ausfuehrung.PersonId.Value, taetigkeit, kategorie, bereich, ausfuehrung.Heute, abbruch)).Ergebnis;
    }

    public async Task SicherstellenAsync(Taetigkeit taetigkeit, Datenkategorie kategorie, Gegenstandsbereich bereich, CancellationToken abbruch = default) =>
        (await PruefenAsync(taetigkeit, kategorie, bereich, abbruch)).Sicherstellen();

    /// <summary>
    /// Leserecht der angemeldeten Person als Filter für viele Gegenstände auf einmal (Alles-Suche, FA-3231): dieselben Schritte wie
    /// <see cref="PruefenMitSchrittenAsync"/> (aktives Konto, Rollen im Bereich, Erlaubnis der Kategorie, Sperren aus dem Familienmodell), aber die
    /// Rollen werden nur einmal gelesen. Nur für Kategorien ohne Protokollpflicht beim Lesen (Schutzstufe unter „sensibel“).
    /// </summary>
    public async Task<Func<Gegenstandsbereich, bool>> LeserechtAsync(Datenkategorie kategorie, CancellationToken abbruch = default)
    {
        if (Berechtigungen.Schutzstufe(kategorie) >= Schutzstufe.Sensibel)
        {
            throw new InvalidOperationException($"Leserecht als Filter nur ohne Protokollpflicht; {kategorie} bitte einzeln prüfen.");
        }

        if (ausfuehrung.PersonId is not { } person || ausfuehrung.SchuleId is not { } schule)
        {
            return _ => false;
        }

        var tag = ausfuehrung.Heute;
        var konto = await db.Q<Konto>().Where(k => k.PersonId == person).SingleOrDefaultAsync(abbruch);
        var aktiv = konto is not null && await db.Gueltig<KontoStatusVersion>(tag).AnyAsync(s => s.KontoId == konto.Id && s.Status == Kontostatus.Aktiv, abbruch);
        if (!aktiv)
        {
            return _ => false;
        }

        var rollen = (await RollenAsync(person, schule, tag, abbruch)).Where(r => Berechtigungen.Erlaubt(r.Rolle, kategorie, Taetigkeit.Lesen)).ToList();
        var gesperrt = (await db.Gueltig<Sperre>(tag).Where(s => s.GesperrtePersonId == person
                && (s.Art == Sperrart.Auskunftssperre || s.Art == Sperrart.Kontaktsperre)).Select(s => s.KindId).ToListAsync(abbruch)).ToHashSet();
        return g =>
        {
            if (g.SchuleId != schule)
            {
                return false;
            }

            var erlaubend = rollen.Where(r => ImBereich(r, g)).ToList();
            return erlaubend.Count > 0
                   && !(g.PersonId is { } kind && gesperrt.Contains(kind) && erlaubend.All(r => r.Rolle == Rolle.Sorgeberechtigt));
        };
    }

    /// <summary>Hat die angemeldete Person eine der Rollen an der Schule?</summary>
    public async Task<bool> HatRolleAsync(params Rolle[] rollen)
    {
        if (ausfuehrung.PersonId is null || ausfuehrung.SchuleId is null)
        {
            return false;
        }

        var eigene = await RollenAsync(ausfuehrung.PersonId.Value, ausfuehrung.SchuleId.Value, ausfuehrung.Heute);
        return eigene.Any(r => rollen.Contains(r.Rolle));
    }

    public async Task<IReadOnlyList<WirksameRolle>> EigeneRollenAsync(CancellationToken abbruch = default) =>
        ausfuehrung.PersonId is { } p && ausfuehrung.SchuleId is { } s ? await RollenAsync(p, s, ausfuehrung.Heute, abbruch) : [];
}
