using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Aufgaben;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;

namespace SchulPerfekt.Application.Betrieb;

/// <summary>Einstellungen des Betriebs: Sicherungen überwachen nur dort, wo die Server-Skripte laufen (nicht in der Entwicklung).</summary>
public sealed record BetriebOptionen(bool SicherungUeberwachen = false, int SicherungHoechstalterStunden = 26);

public sealed record Kanalstand(Ausgangskanal Kanal, string Beschreibung, bool Echt, int Wartend, int FehlgeschlagenWoche, int VersendetWoche);

public sealed record Betriebsstand(
    Sicherungslauf? LetzteSicherung,
    Sicherungslauf? LetzteErfolgreicheSicherung,
    Sicherungslauf? LetzteProbe,
    Sicherungslauf? LetzteErfolgreicheProbe,
    IReadOnlyList<Sicherungslauf> Verlauf,
    IReadOnlyList<Zeitplanerlauf> Laeufe,
    IReadOnlyList<Kanalstand> Kanaele,
    bool SicherungUeberwacht,
    Freigabe Sicherungslage);

/// <summary>
/// Betriebsstand für die Systemverwaltung (Fahrplan I6, NFA-12): letzte Sicherung und Rücksicherungsprobe, Zeitplanerläufe, Zustellkanäle.
/// Fehlt eine erfolgreiche Sicherung oder Probe länger als erlaubt, legt der Zeitplaner eine Aufgabe für die Systemverwaltung an.
/// </summary>
public sealed class BetriebDienst(Datenbank db, Ausfuehrung ausfuehrung, Rechtepruefer rechte, Vorgaenge vorgaenge, AufgabenDienst aufgaben,
    IKanaluebersicht kanaele, BetriebOptionen optionen)
{
    public async Task<Betriebsstand> StandAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Betrieb, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        var verlauf = await db.Q<Sicherungslauf>().OrderByDescending(s => s.Beginn).Take(30).ToListAsync(abbruch);
        Sicherungslauf? Letzte(Sicherungsart art, bool nurErfolg) => verlauf.FirstOrDefault(s => s.Art == art && (!nurErfolg || s.Erfolgreich));
        var laeufe = await db.Q<Zeitplanerlauf>().OrderByDescending(l => l.Start).Take(20).ToListAsync(abbruch);
        var woche = ausfuehrung.Jetzt.AddDays(-7);
        var zaehlung = await db.Q<Postausgangseintrag>()
            .Where(p => p.SchuleId == ausfuehrung.Schule && (p.Status == Ausgangsstatus.Wartend || p.Zeitpunkt >= woche))
            .GroupBy(p => new { p.Kanal, p.Status }).Select(g => new { g.Key.Kanal, g.Key.Status, Anzahl = g.Count() }).ToListAsync(abbruch);
        int Zahl(Ausgangskanal k, Ausgangsstatus s) => zaehlung.Where(z => z.Kanal == k && z.Status == s).Sum(z => z.Anzahl);
        var nachKanal = kanaele.Kanaele.ToDictionary(k => k.Kanal);
        var stand = Enum.GetValues<Ausgangskanal>().Select(k => new Kanalstand(k,
            nachKanal.TryGetValue(k, out var z) ? z.Beschreibung : "nicht angebunden", nachKanal.TryGetValue(k, out var e) && e.Echt,
            Zahl(k, Ausgangsstatus.Wartend), Zahl(k, Ausgangsstatus.Fehlgeschlagen), Zahl(k, Ausgangsstatus.Versendet))).ToList();
        return new Betriebsstand(Letzte(Sicherungsart.Sicherung, false), Letzte(Sicherungsart.Sicherung, true), Letzte(Sicherungsart.Rueckprobe, false),
            Letzte(Sicherungsart.Rueckprobe, true), verlauf, laeufe, stand, optionen.SicherungUeberwachen, Lage(verlauf));
    }

    /// <summary>Ist die Sicherung in Ordnung? Erklärt, was fehlt (gesperrte Aktionen und Zustände werden immer erklärt).</summary>
    public Freigabe Lage(IReadOnlyList<Sicherungslauf> verlauf)
    {
        var grenze = ausfuehrung.Jetzt.AddHours(-optionen.SicherungHoechstalterStunden);
        var sicherung = verlauf.FirstOrDefault(s => s.Art == Sicherungsart.Sicherung && s.Erfolgreich);
        var probe = verlauf.FirstOrDefault(s => s.Art == Sicherungsart.Rueckprobe && s.Erfolgreich);
        if (sicherung is null)
        {
            return Freigabe.Nein("KEINE_SICHERUNG", optionen.SicherungUeberwachen
                ? "Es gibt noch keine erfolgreiche Sicherung. Schritt 04 der Bereitstellung einrichten bzw. „systemctl start schulperfekt-sicherung“."
                : "Keine Sicherung vermerkt – auf diesem System laufen die Server-Skripte nicht (Entwicklung).");
        }

        if (sicherung.Ende < grenze)
        {
            return Freigabe.Nein("SICHERUNG_ALT", $"Letzte erfolgreiche Sicherung am {Schulzeit.Lokal(sicherung.Ende):dd.MM.yyyy HH:mm} – älter als {optionen.SicherungHoechstalterStunden} Stunden.");
        }

        if (probe is null || probe.Ende < grenze)
        {
            return Freigabe.Nein("PROBE_FEHLT", "Die Sicherung ist aktuell, aber ihre Rücksicherungsprobe fehlt oder ist zu alt (NFA-12: nur geprüfte Sicherungen zählen).");
        }

        return Freigabe.Ja;
    }

    /// <summary>Zeitplaner: fehlt eine aktuelle, geprüfte Sicherung, bekommt die Systemverwaltung eine Aufgabe (einmal je Tag und Schule).</summary>
    public async Task<int> SicherungPruefenAsync(Guid schule, CancellationToken abbruch = default)
    {
        if (!optionen.SicherungUeberwachen)
        {
            return 0;
        }

        var verlauf = await db.Q<Sicherungslauf>().OrderByDescending(s => s.Beginn).Take(30).ToListAsync(abbruch);
        var lage = Lage(verlauf);
        if (lage.Erlaubt)
        {
            return 0;
        }

        var v = vorgaenge.Neu("Sicherung nicht in Ordnung", Umkehrbarkeit.NurKorrigierbar, lage.Text, schule);
        var a = await aufgaben.AnlegenAsync(v, "SicherungFehlt", $"Sicherung:{ausfuehrung.Heute:yyyyMMdd}", "Schule", schule, Rolle.Systemverwaltung, null,
            $"Sicherung prüfen: {lage.Text}", ausfuehrung.Jetzt, "betrieb", abbruch: abbruch);
        return a is null ? 0 : 1;
    }
}
