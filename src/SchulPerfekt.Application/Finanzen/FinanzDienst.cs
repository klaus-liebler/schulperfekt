using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Finanzen;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Personen;
using CorePerfect.Ressourcen;

namespace SchulPerfekt.Application.Finanzen;

public sealed record Postenvorschau(Guid KindId, string Kind, decimal Betrag, bool Befreit, string Begruendung);

public sealed record Postenstand(Guid KindId, string Kind, decimal Soll, decimal Bezahlt, string Status, string Begruendung);

public sealed record Einsammlungsstand(Einsammlung Einsammlung, IReadOnlyList<Postenstand> Posten)
{
    public decimal Soll => Posten.Sum(p => p.Soll);

    public decimal Eingegangen => Posten.Sum(p => p.Bezahlt);

    public int Offen => Posten.Count(p => p.Status is "offen" or "teilweise");
}

public sealed record Kassenstand(Kassenbuch Kassenbuch, decimal Bestand, IReadOnlyList<Kassenbuchung> Buchungen, IReadOnlyList<Guid> OffeneFreigaben);

public sealed record Auslagenzeile(Guid Id, string Person, DateOnly Belegdatum, decimal Betrag, string Haendler, string Zweck, string Kostenstelle, Auslagenstatus Status, string? Bemerkung);

/// <summary>
/// Schulfinanzen (Modul 16, Phase 3): Einsammlungsaktionen mit Preisregeln und Vorschau je Kind (FA-1606 bis FA-1609, FA-1612), Kassenbuch mit
/// Vier-Augen-Freigabe (FA-1611), Auslagenabrechnung mit Beleg, Dublettenprüfung, Freigabe und Bestätigung des Geldeingangs (FA-1613 bis FA-1618).
/// Familienangaben (Ermäßigung, Befreiung) sieht nur, wer die Aktion verwaltet, und die eigene Familie (FA-1608).
/// </summary>
public sealed class FinanzDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis,
    StundenplanDienst plan, Familienmodell familie, KommunikationDienst kommunikation, Dokumentdienst dokumente, AufgabenDienst aufgaben)
{
    /// <summary>Ausgaben ab diesem Betrag brauchen eine zweite Person (FA-1611 ⚑ schulisch festlegen).</summary>
    public const decimal VierAugenAb = 50m;

    /// <summary>Auslagen sind binnen sechs Monaten einzureichen ⚑ prüfen.</summary>
    public const int EinreichungsfristMonate = 6;

    private Gegenstandsbereich Gruppe(Guid lerngruppe) => new(ausfuehrung.Schule, [lerngruppe]);

    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    // ---------- Einsammlungen ----------

    /// <summary>Preisregeln in fester Reihenfolge (FA-1607): Befreiung, sonst Grundbetrag, Geschwisterermäßigung ab dem zweiten Kind einer Familie in der Aktion.</summary>
    public async Task<IReadOnlyList<Postenvorschau>> VorschauAsync(Guid lerngruppe, decimal grundbetrag, int geschwisterProzent, IReadOnlyCollection<Guid> befreit,
        CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Finanzen, Gruppe(lerngruppe), abbruch);
        if (grundbetrag <= 0 || geschwisterProzent is < 0 or > 100)
        {
            throw new FachlicherFehler("BETRAG", "Grundbetrag über 0 € und Ermäßigung zwischen 0 und 100 %.");
        }

        var kinder = await plan.MitgliederAsync(lerngruppe, ausfuehrung.Heute, abbruch);
        var namen = await verzeichnis.KurzAsync(kinder, ausfuehrung.Heute, abbruch);
        // Familie = Menge der Sorgeberechtigten; Kinder mit gemeinsamen Sorgeberechtigten sind Geschwister in dieser Aktion
        var sorge = new Dictionary<Guid, HashSet<Guid>>();
        foreach (var k in kinder)
        {
            sorge[k] = (await familie.SorgeAsync(k, ausfuehrung.Heute, abbruch)).Where(s => s.PersonId is not null).Select(s => s.PersonId!.Value).ToHashSet();
        }

        var bereitsGezaehlt = new List<Guid>();
        var ergebnis = new List<Postenvorschau>();
        foreach (var k in kinder.OrderBy(k => namen[k].Geburtsdatum))
        {
            if (befreit.Contains(k))
            {
                ergebnis.Add(new Postenvorschau(k, namen[k].Anzeigename, 0m, true, "befreit (z. B. Bildung und Teilhabe ⚑)"));
                continue;
            }

            var geschwister = bereitsGezaehlt.Any(g => sorge[g].Overlaps(sorge[k]));
            bereitsGezaehlt.Add(k);
            var betrag = geschwister && geschwisterProzent > 0 ? Math.Round(grundbetrag * (100 - geschwisterProzent) / 100m, 2) : grundbetrag;
            ergebnis.Add(new Postenvorschau(k, namen[k].Anzeigename, betrag, false,
                geschwister && geschwisterProzent > 0 ? $"Grundbetrag {grundbetrag:0.00} € − {geschwisterProzent} % Geschwisterermäßigung" : $"Grundbetrag {grundbetrag:0.00} €"));
        }

        return ergebnis.OrderBy(e => e.Kind, StringComparer.CurrentCulture).ToList();
    }

    public async Task<Guid> AnlegenAsync(Guid lerngruppe, string zweck, decimal grundbetrag, int geschwisterProzent, DateOnly frist, IReadOnlyCollection<Guid> befreit,
        Guid? veranstaltung = null, CancellationToken abbruch = default)
    {
        var vorschau = await VorschauAsync(lerngruppe, grundbetrag, geschwisterProzent, befreit, abbruch);
        if (string.IsNullOrWhiteSpace(zweck) || frist < ausfuehrung.Heute)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Zweck und eine Frist ab heute angeben.");
        }

        var v = vorgaenge.Neu($"Einsammlung angelegt: {zweck.Trim()}");
        var e = new Einsammlung
        {
            SchuleId = ausfuehrung.Schule, Zweck = zweck.Trim(), LerngruppeId = lerngruppe, VeranstaltungId = veranstaltung, Grundbetrag = grundbetrag,
            GeschwisterProzent = geschwisterProzent, Frist = frist, ErstelltDurchId = v.Id,
        };
        db.Add(e);
        foreach (var p in vorschau)
        {
            db.Add(Zeitachse.Erfassen(new Einsammlungsposten { EinsammlungId = e.Id, KindId = p.KindId, Betrag = p.Betrag, Befreit = p.Befreit, Begruendung = p.Begruendung },
                ausfuehrung.Heute, null, v));
        }

        vorgaenge.Bezug(v, "Einsammlung", e.Id);
        await db.SaveChangesAsync(abbruch);
        return e.Id;
    }

    private async Task<Einsammlung> EinsammlungAsync(Guid id, CancellationToken abbruch) =>
        await db.Q<Einsammlung>().SingleOrDefaultAsync(x => x.Id == id && x.SchuleId == ausfuehrung.Schule, abbruch)
        ?? throw new FachlicherFehler("UNBEKANNT", "Diese Einsammlung gibt es nicht.");

    /// <summary>Start: Zahlungsaufforderung an die Eltern der Lerngruppe (ohne Beträge anderer Familien; den eigenen sehen Eltern in der App).</summary>
    public async Task<NaechsteSchritte> StartenAsync(Guid id, CancellationToken abbruch = default)
    {
        var e = await EinsammlungAsync(id, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Finanzen, Gruppe(e.LerngruppeId), abbruch);
        if (e.GestartetUm is not null)
        {
            return NaechsteSchritte.Mit("Bereits gestartet.");
        }

        e.GestartetUm = ausfuehrung.Jetzt;
        e.NachrichtId = await kommunikation.EntwurfAsync($"Zahlung: {e.Zweck}",
            $"Für „{e.Zweck}“ sammeln wir bis zum {e.Frist:dd.MM.yyyy} Geld ein. Den Betrag für Ihr Kind und den Stand sehen Sie in der SchulPerfekt-App unter „Zahlungen“. " +
            "Bitte bar in einem Umschlag mit Namen abgeben oder überweisen (Verwendungszweck: Name des Kindes und Zweck). Wenn die Zahlung schwerfällt, sprechen Sie die Klassenleitung " +
            "vertraulich an – niemand sonst erfährt davon.",
            [new Nachrichtenziel { Art = Zielart.Lerngruppe, LerngruppeId = e.LerngruppeId }], Wichtigkeit.Wichtig, Bestaetigungsregel.MindestensEinSorgeberechtigter,
            Bestaetigungsart.Gelesen, e.Frist, 3, abbruch: abbruch);
        await db.SaveChangesAsync(abbruch);
        var (konto, person, kanal, regel) = (ausfuehrung.KontoId, ausfuehrung.PersonId, ausfuehrung.Kanal, ausfuehrung.Regel);
        ausfuehrung.AlsAutomatik(ausfuehrung.Schule, "Einsammlung gestartet", ausfuehrung.Kontext);
        try
        {
            await kommunikation.VersendenAsync(e.NachrichtId.Value, abbruch);
        }
        finally
        {
            (ausfuehrung.KontoId, ausfuehrung.PersonId, ausfuehrung.Kanal, ausfuehrung.Regel) = (konto, person, kanal, regel);
        }

        return NaechsteSchritte.Mit("Zahlungsaufforderung verschickt (mit Schulsiegel).");
    }

    public async Task ZahlungAsync(Guid id, Guid kind, decimal betrag, Zahlungsart art, string? quittung, CancellationToken abbruch = default)
    {
        var e = await EinsammlungAsync(id, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Finanzen, Gruppe(e.LerngruppeId), abbruch);
        if (e.AbgeschlossenUm is not null)
        {
            throw new FachlicherFehler("ABGESCHLOSSEN", "Die Einsammlung ist abgeschlossen.");
        }

        if (betrag == 0 || (art != Zahlungsart.Erstattung && betrag < 0) || (art == Zahlungsart.Bar && string.IsNullOrWhiteSpace(quittung)))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Betrag angeben; Barzahlungen brauchen eine Quittungsnummer.");
        }

        if (!await db.Gueltig<Einsammlungsposten>(ausfuehrung.Heute).AnyAsync(p => p.EinsammlungId == id && p.KindId == kind, abbruch))
        {
            throw new FachlicherFehler("KEIN_POSTEN", "Für dieses Kind gibt es in der Aktion keinen Betrag.");
        }

        var v = vorgaenge.Neu(art == Zahlungsart.Erstattung ? "Erstattung" : "Zahlung erfasst", Umkehrbarkeit.NurKorrigierbar, quittung);
        vorgaenge.Bezug(v, "Person", kind);
        db.Add(new Zahlung { EinsammlungId = id, KindId = kind, Betrag = art == Zahlungsart.Erstattung ? -Math.Abs(betrag) : betrag, Art = art, Quittung = quittung?.Trim(),
            Zeitpunkt = ausfuehrung.Jetzt, VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
    }

    public static string Status(decimal soll, decimal bezahlt, bool befreit) =>
        befreit ? "befreit" : bezahlt <= 0 ? "offen" : bezahlt < soll ? "teilweise" : bezahlt > soll ? "Überzahlung" : "bezahlt";

    public async Task<Einsammlungsstand> StandAsync(Guid id, CancellationToken abbruch = default)
    {
        var e = await EinsammlungAsync(id, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Finanzen, Gruppe(e.LerngruppeId), abbruch);
        return await StandOhneRechteAsync(e, null, abbruch);
    }

    private async Task<Einsammlungsstand> StandOhneRechteAsync(Einsammlung e, IReadOnlyCollection<Guid>? nurKinder, CancellationToken abbruch)
    {
        var posten = await db.Gueltig<Einsammlungsposten>(ausfuehrung.Heute).Where(p => p.EinsammlungId == e.Id && (nurKinder == null || nurKinder.Contains(p.KindId))).ToListAsync(abbruch);
        var zahlungen = await db.Q<Zahlung>().Where(z => z.EinsammlungId == e.Id).GroupBy(z => z.KindId).Select(g => new { g.Key, Summe = g.Sum(z => z.Betrag) })
            .ToDictionaryAsync(x => x.Key, x => x.Summe, abbruch);
        var namen = await verzeichnis.KurzAsync(posten.Select(p => p.KindId), ausfuehrung.Heute, abbruch);
        return new Einsammlungsstand(e, posten.Select(p => new Postenstand(p.KindId, namen[p.KindId].Anzeigename, p.Betrag, zahlungen.GetValueOrDefault(p.KindId),
            Status(p.Betrag, zahlungen.GetValueOrDefault(p.KindId), p.Befreit), p.Begruendung)).OrderBy(p => p.Kind, StringComparer.CurrentCulture).ToList());
    }

    /// <summary>Für Eltern: Posten der eigenen Kinder in laufenden Aktionen (FA-1608: nur die eigene Familie).</summary>
    public async Task<IReadOnlyList<(string Zweck, DateOnly Frist, Postenstand Posten)>> EigeneAsync(CancellationToken abbruch = default)
    {
        var kinder = await familie.KinderVonAsync(ausfuehrung.Person, Befugnis.Zahlung, ausfuehrung.Heute, abbruch);
        var aktionen = await db.Q<Einsammlung>().Where(e => e.SchuleId == ausfuehrung.Schule && e.GestartetUm != null && e.AbgeschlossenUm == null).ToListAsync(abbruch);
        var liste = new List<(string, DateOnly, Postenstand)>();
        foreach (var e in aktionen)
        {
            liste.AddRange((await StandOhneRechteAsync(e, kinder, abbruch)).Posten.Select(p => (e.Zweck, e.Frist, p)));
        }

        return liste;
    }

    /// <summary>Abschluss (FA-1612): Summen, Überzahlungen erstatten, Abrechnung für die Eltern ohne Namen als versiegeltes Dokument.</summary>
    public async Task<NaechsteSchritte> AbschliessenAsync(Guid id, decimal ausgaben, CancellationToken abbruch = default)
    {
        var e = await EinsammlungAsync(id, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Finanzen, Gruppe(e.LerngruppeId), abbruch);
        var stand = await StandOhneRechteAsync(e, null, abbruch);
        if (stand.Posten.Any(p => p.Status == "Überzahlung"))
        {
            throw new FachlicherFehler("UEBERZAHLUNG", $"Bitte zuerst Überzahlungen erstatten: {string.Join(", ", stand.Posten.Where(p => p.Status == "Überzahlung").Select(p => p.Kind))}.");
        }

        var v = vorgaenge.Neu("Einsammlung abgeschlossen", Umkehrbarkeit.NurKorrigierbar);
        vorgaenge.Bezug(v, "Einsammlung", e.Id);
        e.AbgeschlossenUm = ausfuehrung.Jetzt;
        var saldo = stand.Eingegangen - ausgaben;
        var text = $"""
            Abrechnung „{e.Zweck}“
            Erwartet: {stand.Soll:0.00} € · eingegangen: {stand.Eingegangen:0.00} € · noch offen: {stand.Posten.Count(p => p.Status is "offen" or "teilweise")} Kinder
            Ausgaben: {ausgaben:0.00} € · {(saldo >= 0 ? $"Überschuss {saldo:0.00} € (Erstattung bzw. Klassenkasse nach Beschluss)" : $"Fehlbetrag {-saldo:0.00} €")}
            Befreiungen und Ermäßigungen sind berücksichtigt; einzelne Familien werden nicht genannt.
            """;
        var d = await dokumente.ErzeugenAsync(v, Domain.Dokumente.Dokumentart.Elternbrief, "Einsammlung", e.Id, ausfuehrung.Heute, $"Abrechnung {e.Zweck}", text, abbruch: abbruch);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit(saldo >= 0 ? $"Abgeschlossen, Überschuss {saldo:0.00} €." : $"Abgeschlossen, Fehlbetrag {-saldo:0.00} €.",
            new Folgeschritt("Abrechnung ansehen", $"pruefen/{d.Pruefcode}", true));
    }

    public async Task<IReadOnlyList<Einsammlung>> EinsammlungenAsync(CancellationToken abbruch = default)
    {
        var rollen = await rechte.EigeneRollenAsync(abbruch);
        var alle = rollen.Any(r => r.Rolle is Rolle.Schulleitung or Rolle.Sekretariat);
        var gruppen = rollen.Where(r => r.Rolle == Rolle.Klassenleitung).SelectMany(r => r.Bereich).ToList();
        return await db.Q<Einsammlung>().Where(e => e.SchuleId == ausfuehrung.Schule && (alle || gruppen.Contains(e.LerngruppeId))).OrderByDescending(e => e.Frist).ToListAsync(abbruch);
    }

    // ---------- Kassenbuch ----------

    public async Task<Guid> KassenbuchAsync(string bezeichnung, Guid? lerngruppe, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Finanzen, lerngruppe is { } g ? Gruppe(g) : Schulbereich, abbruch);
        var k = new Kassenbuch { SchuleId = ausfuehrung.Schule, Bezeichnung = bezeichnung.Trim(), LerngruppeId = lerngruppe, VerantwortlichId = ausfuehrung.Person };
        db.Add(k);
        vorgaenge.Neu("Kassenbuch angelegt");
        await db.SaveChangesAsync(abbruch);
        return k.Id;
    }

    public async Task<Guid> BuchenAsync(Guid kassenbuch, DateOnly datum, decimal betrag, string text, string? beleg, CancellationToken abbruch = default)
    {
        var k = await db.Q<Kassenbuch>().SingleOrDefaultAsync(x => x.Id == kassenbuch && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Dieses Kassenbuch gibt es nicht.");
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Finanzen, k.LerngruppeId is { } g ? Gruppe(g) : Schulbereich, abbruch);
        if (betrag == 0 || string.IsNullOrWhiteSpace(text) || (betrag < 0 && string.IsNullOrWhiteSpace(beleg)))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Betrag und Text angeben; jede Ausgabe braucht eine Belegnummer.");
        }

        var stand = await KassenstandOhneRechteAsync(k, abbruch);
        if (betrag < 0 && stand.Bestand + betrag < 0)
        {
            throw new FachlicherFehler("KASSE_LEER", $"Die Kasse hat nur {stand.Bestand:0.00} €.");
        }

        var v = vorgaenge.Neu(betrag > 0 ? "Einnahme gebucht" : "Ausgabe gebucht");
        var b = new Kassenbuchung { KassenbuchId = k.Id, Datum = datum, Betrag = betrag, Text = text.Trim(), Belegnummer = beleg?.Trim(), GebuchtVonId = ausfuehrung.Person, VorgangId = v.Id };
        db.Add(b);
        if (betrag <= -VierAugenAb)
        {
            await aufgaben.AnlegenAsync(v, "Kassenfreigabe", $"Kasse:{b.Id:N}", "Kassenbuchung", b.Id, Rolle.Schulleitung, null,
                $"Ausgabe {-betrag:0.00} € aus „{k.Bezeichnung}“ bestätigen (Vier-Augen-Prinzip)", ausfuehrung.Jetzt.AddDays(3), "finanzen", abbruch: abbruch);
        }

        await db.SaveChangesAsync(abbruch);
        return b.Id;
    }

    /// <summary>Zweite Person bestätigt eine Ausgabe ab der Grenze; die buchende Person selbst kann das nicht.</summary>
    public async Task FreigebenAsync(Guid buchung, CancellationToken abbruch = default)
    {
        var b = await db.Q<Kassenbuchung>().SingleOrDefaultAsync(x => x.Id == buchung, abbruch) ?? throw new FachlicherFehler("UNBEKANNT", "Diese Buchung gibt es nicht.");
        var k = await db.Q<Kassenbuch>().SingleAsync(x => x.Id == b.KassenbuchId && x.SchuleId == ausfuehrung.Schule, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Finanzen, k.LerngruppeId is { } g ? Gruppe(g) : Schulbereich, abbruch);
        if (b.GebuchtVonId == ausfuehrung.Person)
        {
            throw new FachlicherFehler("VIER_AUGEN", "Die buchende Person kann ihre eigene Ausgabe nicht bestätigen – bitte eine zweite Person.");
        }

        b.FreigegebenVonId = ausfuehrung.Person;
        var v = vorgaenge.Neu("Ausgabe bestätigt (Vier-Augen)");
        await aufgaben.AutomatischSchliessenAsync(v, "Kassenfreigabe", b.Id, abbruch);
        await db.SaveChangesAsync(abbruch);
    }

    public async Task<Kassenstand> KassenstandAsync(Guid kassenbuch, CancellationToken abbruch = default)
    {
        var k = await db.Q<Kassenbuch>().SingleOrDefaultAsync(x => x.Id == kassenbuch && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Dieses Kassenbuch gibt es nicht.");
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Finanzen, k.LerngruppeId is { } g ? Gruppe(g) : Schulbereich, abbruch);
        return await KassenstandOhneRechteAsync(k, abbruch);
    }

    private async Task<Kassenstand> KassenstandOhneRechteAsync(Kassenbuch k, CancellationToken abbruch)
    {
        var buchungen = await db.Q<Kassenbuchung>().Where(b => b.KassenbuchId == k.Id).OrderBy(b => b.Datum).ThenBy(b => b.Id).ToListAsync(abbruch);
        return new Kassenstand(k, buchungen.Sum(b => b.Betrag), buchungen, buchungen.Where(b => b.Betrag <= -VierAugenAb && b.FreigegebenVonId == null).Select(b => b.Id).ToList());
    }

    public async Task<IReadOnlyList<Kassenbuch>> KassenbuecherAsync(CancellationToken abbruch = default) =>
        await db.Q<Kassenbuch>().Where(k => k.SchuleId == ausfuehrung.Schule).OrderBy(k => k.Bezeichnung).ToListAsync(abbruch);

    // ---------- Auslagen ----------

    public async Task<Guid> AuslageEinreichenAsync(DateOnly belegdatum, decimal betrag, string haendler, string zweck, string kostenstelle, byte[] beleg, string belegArt,
        CancellationToken abbruch = default)
    {
        if (betrag <= 0 || string.IsNullOrWhiteSpace(zweck) || string.IsNullOrWhiteSpace(kostenstelle) || beleg.Length == 0)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Betrag, Zweck, Kostenstelle und Beleg (Foto oder PDF) sind nötig.");
        }

        if (belegdatum > ausfuehrung.Heute || belegdatum < ausfuehrung.Heute.AddMonths(-EinreichungsfristMonate))
        {
            throw new FachlicherFehler("FRIST", $"Belege werden binnen {EinreichungsfristMonate} Monaten eingereicht ⚑; dieser ist vom {belegdatum:dd.MM.yyyy}.");
        }

        if (beleg.Length > 10_000_000)
        {
            throw new FachlicherFehler("BELEG_ZU_GROSS", "Der Beleg ist größer als 10 MB.");
        }

        // Fotografierte Belege ohne Standort speichern; PDF bleibt, wie es ist
        if (belegArt.StartsWith("image/", StringComparison.OrdinalIgnoreCase) || Fotos.Erkennen(beleg) is not null)
        {
            beleg = Fotoannahme.Bereinigt(beleg);
        }

        var pruefsumme = Pruefwerte.Von(beleg);
        if (await db.Q<Auslage>().AnyAsync(a => a.SchuleId == ausfuehrung.Schule && (a.BelegPruefsumme == pruefsumme
                                                                                     || (a.PersonId == ausfuehrung.Person && a.Belegdatum == belegdatum && a.Betrag == betrag && a.Haendler == haendler.Trim())), abbruch))
        {
            throw new FachlicherFehler("DUBLETTE", "Dieser Beleg wurde schon eingereicht (gleiche Datei bzw. gleiches Datum, Betrag und Händler).");
        }

        var v = vorgaenge.Neu("Auslage eingereicht");
        var a2 = new Auslage
        {
            SchuleId = ausfuehrung.Schule, PersonId = ausfuehrung.Person, Belegdatum = belegdatum, Betrag = betrag, Haendler = haendler.Trim(), Zweck = zweck.Trim(),
            Kostenstelle = kostenstelle.Trim(), Beleg = beleg, BelegArt = belegArt, BelegPruefsumme = pruefsumme,
        };
        db.Add(a2);
        db.Add(new Auslagenstatuswechsel { AuslageId = a2.Id, Status = Auslagenstatus.Eingereicht, Zeitpunkt = ausfuehrung.Jetzt, VorgangId = v.Id });
        vorgaenge.Bezug(v, "Auslage", a2.Id);
        var name = await verzeichnis.NameAsync(ausfuehrung.Person, ausfuehrung.Heute, abbruch);
        await aufgaben.AnlegenAsync(v, "Auslage", $"Auslage:{a2.Id:N}", "Auslage", a2.Id, Rolle.Schulleitung, null, $"Auslage {betrag:0.00} € von {name} ({a2.Kostenstelle}) prüfen",
            ausfuehrung.Jetzt.AddDays(5), "finanzen", abbruch: abbruch);
        await db.SaveChangesAsync(abbruch);
        return a2.Id;
    }

    /// <summary>Statuswechsel: Schulleitung gibt frei bzw. lehnt ab bzw. fragt nach; Sekretariat weist an; die Person bestätigt den Geldeingang.</summary>
    public async Task AuslageStatusAsync(Guid auslage, Auslagenstatus status, string? bemerkung, CancellationToken abbruch = default)
    {
        var a = await db.Q<Auslage>().SingleOrDefaultAsync(x => x.Id == auslage && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Auslage gibt es nicht.");
        var bisher = await db.Q<Auslagenstatuswechsel>().Where(s => s.AuslageId == a.Id).OrderBy(s => s.Zeitpunkt).ThenBy(s => s.Id).Select(s => s.Status).LastAsync(abbruch);
        var erlaubt = (bisher, status) switch
        {
            (Auslagenstatus.Eingereicht or Auslagenstatus.Rueckfrage, Auslagenstatus.Freigegeben or Auslagenstatus.Abgelehnt or Auslagenstatus.Rueckfrage) => Taetigkeit.Freigeben,
            (Auslagenstatus.Rueckfrage, Auslagenstatus.Eingereicht) => (Taetigkeit?)null, // Antwort der Person
            (Auslagenstatus.Freigegeben, Auslagenstatus.Angewiesen) => Taetigkeit.Aendern,
            (Auslagenstatus.Angewiesen, Auslagenstatus.Erstattet) => null, // nur die Person selbst
            _ => throw new FachlicherFehler("STATUS", $"Von „{bisher.Anzeigetext()}“ geht es nicht zu „{status.Anzeigetext()}“."),
        };
        if (erlaubt is { } t)
        {
            await rechte.SicherstellenAsync(t, Datenkategorie.Finanzen, Schulbereich, abbruch);
            if (t == Taetigkeit.Freigeben && a.PersonId == ausfuehrung.Person)
            {
                throw new FachlicherFehler("VIER_AUGEN", "Eigene Auslagen gibt eine andere Person frei.");
            }
        }
        else if (a.PersonId != ausfuehrung.Person)
        {
            throw new FachlicherFehler("KEIN_RECHT", "Das bestätigt die Person, die die Auslage eingereicht hat.");
        }

        if (status is Auslagenstatus.Abgelehnt or Auslagenstatus.Rueckfrage && string.IsNullOrWhiteSpace(bemerkung))
        {
            throw new FachlicherFehler("BEMERKUNG_FEHLT", "Bitte den Grund bzw. die Frage angeben.");
        }

        var v = vorgaenge.Neu($"Auslage: {status.Anzeigetext()}", Umkehrbarkeit.NurKorrigierbar, bemerkung);
        vorgaenge.Bezug(v, "Auslage", a.Id);
        db.Add(new Auslagenstatuswechsel { AuslageId = a.Id, Status = status, Bemerkung = bemerkung?.Trim(), Zeitpunkt = ausfuehrung.Jetzt, VorgangId = v.Id });
        if (status is Auslagenstatus.Freigegeben or Auslagenstatus.Abgelehnt)
        {
            await aufgaben.AutomatischSchliessenAsync(v, "Auslage", a.Id, abbruch);
        }

        await db.SaveChangesAsync(abbruch);
    }

    public async Task<IReadOnlyList<Auslagenzeile>> AuslagenAsync(bool nurEigene, CancellationToken abbruch = default)
    {
        if (!nurEigene)
        {
            await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Finanzen, Schulbereich, abbruch);
        }

        var liste = await db.Q<Auslage>().Where(a => a.SchuleId == ausfuehrung.Schule && (!nurEigene || a.PersonId == ausfuehrung.PersonId)).OrderByDescending(a => a.Belegdatum)
            .Select(a => new { a.Id, a.PersonId, a.Belegdatum, a.Betrag, a.Haendler, a.Zweck, a.Kostenstelle }).Take(300).ToListAsync(abbruch);
        var ids = liste.Select(a => a.Id).ToList();
        var status = (await db.Q<Auslagenstatuswechsel>().Where(s => ids.Contains(s.AuslageId)).OrderBy(s => s.Zeitpunkt).ThenBy(s => s.Id).ToListAsync(abbruch)).GroupBy(s => s.AuslageId)
            .ToDictionary(g => g.Key, g => g.Last());
        var namen = await verzeichnis.KurzAsync(liste.Select(a => a.PersonId), ausfuehrung.Heute, abbruch);
        return liste.Select(a => new Auslagenzeile(a.Id, namen[a.PersonId].Anzeigename, a.Belegdatum, a.Betrag, a.Haendler, a.Zweck, a.Kostenstelle, status[a.Id].Status,
            status[a.Id].Bemerkung)).ToList();
    }

    /// <summary>Sammelexport freigegebener Auslagen für den Träger bzw. die Kasse (FA-1618), ohne Bankverbindung; protokolliert über die Rechteprüfung.</summary>
    public async Task<string> AuslagenExportAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Exportieren, Datenkategorie.Finanzen, Schulbereich, abbruch);
        var sb = new StringBuilder("Belegdatum;Betrag;Händler;Zweck;Kostenstelle;Person;Status\n");
        foreach (var a in (await AuslagenAsync(false, abbruch)).Where(a => a.Status is Auslagenstatus.Freigegeben or Auslagenstatus.Angewiesen))
        {
            sb.AppendLine(string.Join(';', a.Belegdatum.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture), a.Betrag.ToString("0.00", CultureInfo.GetCultureInfo("de-DE")), a.Haendler,
                a.Zweck, a.Kostenstelle, a.Person, a.Status.Anzeigetext()));
        }

        return sb.ToString();
    }
}
