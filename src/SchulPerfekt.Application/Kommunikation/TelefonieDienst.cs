using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Vertretung;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Vertretung;
using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Application.Kommunikation;

public sealed record Notizzeile(Guid Id, DateTimeOffset Zeitpunkt, string Rufnummer, string? Person, string Zusammenfassung, bool Rueckruf, bool VomSprachagenten, bool Erledigt);

/// <summary>Anruferkennung (FA-3108): nur bei eindeutig zugeordneter Nummer, nur für Berechtigte.</summary>
public sealed record Anruferkennung(Guid PersonId, string Name, bool Beschaeftigt, IReadOnlyList<string> Kinder, int OffeneNotizen);

/// <summary>
/// Telefonie (Modul 31, erste Version): Telefonnotizen und Rückrufbitten im Sekretariat, Anruferkennung über hinterlegte Rufnummern und der
/// Sprachagent mit festem Ablauf (<see cref="Sprachagent"/>): Er trägt Krankmeldungen von Kindern (über das Elternteil mit Befugnis) und
/// Beschäftigten ein – erst nach Identifikation und Bestätigung –, alles andere wird Rückrufbitte. Eingetragen wird im Namen der anrufenden Person
/// über den Kanal „Sprachagent“; die SIP-Anbindung (FA-3101) ist ein Adapter, im Pilot simuliert die Seite „Telefon“ das Gespräch.
/// </summary>
public sealed class TelefonieDienst(Datenbank db, Ausfuehrung ausfuehrung, Rechtepruefer rechte, Personenverzeichnis verzeichnis, Familienmodell familie,
    KommunikationDienst kommunikation, VertretungDienst vertretung)
{
    /// <summary>Zusammenfassungen des Sprachagenten werden nach so vielen Tagen gelöscht ⚑.</summary>
    public const int Loeschfrist = 30;

    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    /// <summary>Nur Ziffern, „+49“ bzw. „0049“ als führende 0.</summary>
    public static string Normalisieren(string nummer)
    {
        var ziffern = new string((nummer ?? "").Where(char.IsDigit).ToArray());
        return ziffern.StartsWith("0049", StringComparison.Ordinal) ? "0" + ziffern[4..] : ziffern.StartsWith("49", StringComparison.Ordinal) && nummer!.TrimStart().StartsWith('+') ? "0" + ziffern[2..] : ziffern;
    }

    /// <summary>Personen der Schule mit dieser Rufnummer (Kontaktwege); mehrdeutig = leer.</summary>
    private async Task<Guid?> PersonZurNummerAsync(string nummer, CancellationToken abbruch)
    {
        var n = Normalisieren(nummer);
        if (n.Length < 6)
        {
            return null;
        }

        var tag = ausfuehrung.Heute;
        var kandidaten = (await db.Gueltig<Kontaktweg>(tag).Where(k => k.Art != Kontaktart.Mail).Select(k => new { k.PersonId, k.Wert }).ToListAsync(abbruch))
            .Where(k => Normalisieren(k.Wert) == n).Select(k => k.PersonId).Distinct().ToList();
        if (kandidaten.Count != 1)
        {
            return null;
        }

        // nur Personen mit Bezug zu dieser Schule (Zugehörigkeit oder Kind an der Schule)
        var p = kandidaten[0];
        var zugehoerig = await db.Gueltig<Zugehoerigkeit>(tag).AnyAsync(z => z.PersonId == p && z.SchuleId == ausfuehrung.Schule, abbruch)
                         || (await familie.KinderVonAsync(p, Befugnis.Auskunft, tag, abbruch)).Count > 0;
        return zugehoerig ? p : null;
    }

    private async Task<Anrufer?> AnruferAsync(string nummer, CancellationToken abbruch)
    {
        if (await PersonZurNummerAsync(nummer, abbruch) is not { } p)
        {
            return null;
        }

        var tag = ausfuehrung.Heute;
        var kinderIds = await familie.KinderVonAsync(p, Befugnis.Krankmeldung, tag, abbruch);
        var kurz = await verzeichnis.KurzAsync(kinderIds.Append(p), tag, abbruch);
        var beschaeftigt = await db.Gueltig<Beschaeftigung>(tag).AnyAsync(b => b.PersonId == p && b.SchuleId == ausfuehrung.Schule, abbruch);
        return new Anrufer(p, kurz[p].Anzeigename, beschaeftigt, kurz[p].Geburtsdatum,
            kinderIds.Select(k => new Anrufkind(k, kurz[k].Vorname, kurz[k].Geburtsdatum)).ToList());
    }

    // ---------- Sprachagent ----------

    /// <summary>Gesprächsbeginn: Anrufer über die Rufnummer zuordnen (ohne ihn zu nennen) und begrüßen.</summary>
    public async Task<(Anrufzustand Zustand, string Ansage)> AnrufAsync(string rufnummer, CancellationToken abbruch = default) =>
        (Anrufzustand.Neu(await AnruferAsync(rufnummer, abbruch)) with { Verlauf = [$"Agent: {Sprachagent.Begruessung}"] }, Sprachagent.Begruessung);

    /// <summary>Ein Schritt des Gesprächs; trägt bei Bestätigung ein und legt bei Bedarf die Notiz bzw. Rückrufbitte an.</summary>
    public async Task<Agentenantwort> SchrittAsync(string rufnummer, Anrufzustand zustand, string eingabe, CancellationToken abbruch = default)
    {
        var antwort = Sprachagent.Weiter(zustand, eingabe, ausfuehrung.Heute);
        var z = antwort.Zustand;
        if (antwort.Eintragen && z is { Identifiziert: true, KindId: { } wer, Bis: { } bis, Anrufer: { } anrufer })
        {
            // im Namen der anrufenden Person über den Kanal Sprachagent (FA-3104)
            var vorher = (ausfuehrung.PersonId, ausfuehrung.KontoId, ausfuehrung.Kanal);
            ausfuehrung.PersonId = anrufer.PersonId;
            ausfuehrung.KontoId = await db.Q<Domain.Identitaet.Konto>().Where(k => k.PersonId == anrufer.PersonId).Select(k => (Guid?)k.Id).FirstOrDefaultAsync(abbruch);
            ausfuehrung.Kanal = Kanal.Sprachagent;
            try
            {
                if (z.Anliegen == Anrufanliegen.KrankmeldungSelbst)
                {
                    await vertretung.MeldenAsync(anrufer.PersonId, Abwesenheitsart.Krank, ausfuehrung.Heute, bis, null, "telefonisch über den Sprachagenten", abbruch);
                }
                else
                {
                    await kommunikation.KrankmeldenAsync([wer], ausfuehrung.Heute, bis, null, "telefonisch über den Sprachagenten", abbruch: abbruch);
                }
            }
            finally
            {
                (ausfuehrung.PersonId, ausfuehrung.KontoId, ausfuehrung.Kanal) = vorher;
            }
        }

        if (z.Schritt is Anrufschritt.Fertig or Anrufschritt.Weiterleitung)
        {
            db.Add(new Telefonnotiz
            {
                SchuleId = ausfuehrung.Schule, Rufnummer = Normalisieren(rufnummer), PersonId = z.Anrufer?.PersonId,
                Zusammenfassung = Zusammenfassen(z, antwort.Eintragen), Rueckruf = antwort.RueckrufAnlegen || z.Schritt == Anrufschritt.Weiterleitung,
                VomSprachagenten = true, Zeitpunkt = ausfuehrung.Jetzt, LoeschenAb = ausfuehrung.Heute.AddDays(Loeschfrist),
            });
            await db.SaveChangesAsync(abbruch);
        }

        return antwort;
    }

    private static string Zusammenfassen(Anrufzustand z, bool eingetragen) => z.Anliegen switch
    {
        Anrufanliegen.Notfall => "NOTFALL-Stichwort – an einen Menschen weitergeleitet, Hinweis auf 110/112 gegeben.",
        Anrufanliegen.KrankmeldungKind when eingetragen => $"Krankmeldung {z.KindName} bis {z.Bis:dd.MM.} eingetragen (identifiziert, bestätigt).",
        Anrufanliegen.KrankmeldungSelbst when eingetragen => $"Krankmeldung (Beschäftigte/r) bis {z.Bis:dd.MM.} eingetragen; Vertretungsvorschlag folgt.",
        _ => "Rückrufbitte: " + string.Join(" / ", z.Verlauf.Where(v => v.StartsWith("Anrufer:", StringComparison.Ordinal)).Select(v => v[9..]).TakeLast(3)),
    };

    // ---------- Sekretariat ----------

    public async Task<Anruferkennung?> ErkennenAsync(string rufnummer, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Telefonie, Schulbereich, abbruch);
        if (await AnruferAsync(rufnummer, abbruch) is not { } a)
        {
            return null;
        }

        var offen = await db.Q<Telefonnotiz>().CountAsync(n => n.SchuleId == ausfuehrung.Schule && n.PersonId == a.PersonId && n.Rueckruf && n.ErledigtUm == null, abbruch);
        var kinder = await verzeichnis.KurzAsync(a.Kinder.Select(k => k.Id), ausfuehrung.Heute, abbruch);
        return new Anruferkennung(a.PersonId, a.Name, a.Beschaeftigt, kinder.Values.Select(k => $"{k.Anzeigename}{(k.Klasse is { } kl ? $" ({kl})" : "")}").ToList(), offen);
    }

    public async Task<Guid> NotizAsync(string rufnummer, string zusammenfassung, bool rueckruf, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Telefonie, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(zusammenfassung))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte kurz notieren, worum es ging.");
        }

        var n = new Telefonnotiz
        {
            SchuleId = ausfuehrung.Schule, Rufnummer = Normalisieren(rufnummer), PersonId = await PersonZurNummerAsync(rufnummer, abbruch), Zusammenfassung = zusammenfassung.Trim(),
            Rueckruf = rueckruf, Zeitpunkt = ausfuehrung.Jetzt, LoeschenAb = ausfuehrung.Heute.AddYears(1),
        };
        db.Add(n);
        await db.SaveChangesAsync(abbruch);
        return n.Id;
    }

    public async Task ErledigtAsync(Guid id, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Telefonie, Schulbereich, abbruch);
        var n = await db.Q<Telefonnotiz>().SingleOrDefaultAsync(x => x.Id == id && x.SchuleId == ausfuehrung.Schule && x.ErledigtUm == null, abbruch)
                ?? throw new FachlicherFehler("NICHT_OFFEN", "Schon erledigt.");
        n.ErledigtUm = ausfuehrung.Jetzt;
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Notizen der letzten 14 Tage und alle offenen Rückrufe; abgelaufene Zusammenfassungen des Agenten erscheinen nicht mehr.</summary>
    public async Task<IReadOnlyList<Notizzeile>> NotizenAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Telefonie, Schulbereich, abbruch);
        var seit = ausfuehrung.Jetzt.AddDays(-14);
        var heute = ausfuehrung.Heute;
        var liste = await db.Q<Telefonnotiz>().Where(n => n.SchuleId == ausfuehrung.Schule && n.LoeschenAb > heute && (n.Zeitpunkt >= seit || (n.Rueckruf && n.ErledigtUm == null)))
            .OrderByDescending(n => n.Zeitpunkt).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(liste.Where(n => n.PersonId is not null).Select(n => n.PersonId!.Value), heute, abbruch);
        return liste.Select(n => new Notizzeile(n.Id, n.Zeitpunkt, n.Rufnummer, n.PersonId is { } p ? namen[p].Anzeigename : null, n.Zusammenfassung, n.Rueckruf,
            n.VomSprachagenten, n.ErledigtUm is not null)).ToList();
    }
}
