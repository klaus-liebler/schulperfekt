using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Dokumente;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Mandanten;

namespace SchulPerfekt.Application.Dokumente;

/// <summary>Was im Trockenlauf bzw. in der Übung versendet worden wäre (für Bericht und Übungs-Postbox, F5).</summary>
public sealed class Postsammler
{
    private readonly List<Postausgangseintrag> eintraege = [];

    public IReadOnlyList<Postausgangseintrag> Eintraege => eintraege;

    public void Hinzufuegen(Postausgangseintrag e) => eintraege.Add(e);

    public void Leeren() => eintraege.Clear();
}

/// <summary>
/// Der Postausgang: die einzige Stelle, über die etwas das System verlässt (FK-00 R10). Dokumente (PDF, Bescheide, Zeugnisse, Meldungen) nimmt er nur
/// signiert an, die Signatur muss zum Dokument passen; Benachrichtigungen zu Nachrichten innerhalb von SchulPerfekt sind unsigniert (Klaus, 23.11.2026). Im Echtbetrieb wird nach dem Abschluss der Transaktion versendet (Hintergrunddienst), im Trockenlauf
/// und in der Übung nur gesammelt.
/// </summary>
public sealed class Postausgang(Datenbank db, Ausfuehrung ausfuehrung, Postsammler sammler)
{
    public async Task<Postausgangseintrag> SendenAsync(Vorgang vorgang, Ausgangskanal kanal, Guid? empfaengerPersonId, string adresse, string betreff,
        string inhalt, Signatur? signatur, Guid? dokumentId = null, CancellationToken abbruch = default, DateTimeOffset? versandAb = null)
    {
        if (dokumentId is not null && signatur is null)
        {
            throw new FachlicherFehler("NICHT_SIGNIERT", "Dokumente verlassen das System nur signiert.");
        }

        if (signatur is not null)
        {
            var erwartet = dokumentId is { } d ? await DokumentPruefwertAsync(d, abbruch) : Pruefwerte.VonText(betreff, inhalt);
            if (!string.Equals(erwartet, signatur.Pruefwert, StringComparison.OrdinalIgnoreCase))
            {
                throw new FachlicherFehler("NICHT_SIGNIERT", "Die Signatur passt nicht zum Inhalt.");
            }
        }

        var echt = ausfuehrung.Kontext == Ausfuehrungskontext.Echtbetrieb;
        var e = new Postausgangseintrag
        {
            SchuleId = vorgang.SchuleId,
            VorgangId = vorgang.Id,
            Kontext = ausfuehrung.Kontext,
            Kanal = kanal,
            EmpfaengerPersonId = empfaengerPersonId,
            Adresse = adresse,
            Betreff = betreff,
            Inhalt = inhalt,
            DokumentId = dokumentId,
            SignaturId = signatur?.Id,
            Status = echt ? Ausgangsstatus.Wartend : Ausgangsstatus.Gesammelt,
            Zeitpunkt = versandAb ?? ausfuehrung.Jetzt,
            TrockenlaufId = ausfuehrung.TrockenlaufId,
        };
        db.Add(e);
        if (!echt)
        {
            sammler.Hinzufuegen(e);
        }

        return e;
    }

    private async Task<string> DokumentPruefwertAsync(Guid dokumentId, CancellationToken abbruch) =>
        db.ChangeTracker.Entries<Dokument>().FirstOrDefault(x => x.Entity.Id == dokumentId)?.Entity.Pruefsumme
        ?? await db.Q<Dokument>().Where(x => x.Id == dokumentId).Select(x => x.Pruefsumme).SingleAsync(abbruch);
}

/// <summary>Erzeugt eingefrorene Dokumente (FK-09 R5–R7): Text zum Stichtag, PDF mit Briefkopf, QR-Code zur Prüf- und Übersetzungsseite.</summary>
public sealed class Dokumentdienst(Datenbank db, Ausfuehrung ausfuehrung, IPdfErzeuger pdf, Oberflaechenadresse adresse, Signaturdienst signatur)
{
    /// <summary>Briefkopf der Schule zum Stichtag (versioniert, R7: Nachdrucke zeigen die damalige Leitung).</summary>
    public async Task<string> BriefkopfAsync(Guid schuleId, DateOnly stichtag, CancellationToken abbruch = default)
    {
        var a = await db.Gueltig<Schulangaben>(stichtag).Where(x => x.SchuleId == schuleId).SingleOrDefaultAsync(abbruch)
                ?? await db.Q<Schulangaben>().Where(x => x.SchuleId == schuleId && x.ErsetztDurchId == null).OrderBy(x => x.GueltigVon).FirstAsync(abbruch);
        return $"{a.Name}\n{a.Strasse} · {a.Postleitzahl} {a.Ort}\nTelefon {a.Telefon} · {a.Mail}\nSchulleitung: {a.Schulleitung}";
    }

    public async Task<Dokument> ErzeugenAsync(Vorgang vorgang, Dokumentart art, string bezugsart, Guid bezugId, DateOnly stichtag, string titel, string text,
        string? signaturvermerk = null, Guid? neuausstellungVon = null, CancellationToken abbruch = default)
    {
        var schule = vorgang.SchuleId ?? ausfuehrung.Schule;
        var code = Pruefwerte.Code();
        var wasserzeichen = ausfuehrung.Kontext switch
        {
            Ausfuehrungskontext.Trockenlauf => "TROCKENLAUF – nicht gültig",
            Ausfuehrungskontext.Uebung => "ÜBUNG – nicht gültig",
            _ => null,
        };
        if (neuausstellungVon is { } alt)
        {
            var altesDatum = await db.Q<Dokument>().Where(d => d.Id == alt).Join(db.Q<Vorgang>(), d => d.VorgangId, v => v.Id, (d, v) => v.Zeitpunkt).SingleAsync(abbruch);
            text += $"\n\nNeuausstellung vom {Schulzeit.Lokal(ausfuehrung.Jetzt):dd.MM.yyyy} (ersetzt das Dokument vom {Schulzeit.Lokal(altesDatum):dd.MM.yyyy}).";
        }

        var bytes = pdf.Erzeugen(new PdfInhalt(await BriefkopfAsync(schule, stichtag, abbruch), titel, text, adresse.Absolut($"pruefen/{code}"), wasserzeichen,
            signaturvermerk ?? "Signiert mit dem Schulsiegel. Keine qualifizierte elektronische Signatur, kein Ersatz der Schriftform (FA-2113)."));

        // Schulsiegel als eingebettete PDF-Signatur (PAdES): jedes Programm erkennt Änderungen; persönliche Signaturen kommen zusätzlich dazu
        var (siegel, _) = await signatur.SiegelzertifikatAsync(schule, abbruch);
        using (siegel)
        {
            var ort = await db.Q<Schulangaben>().Where(a => a.SchuleId == schule && a.ErsetztDurchId == null).Select(a => a.Ort).FirstOrDefaultAsync(abbruch) ?? "";
            bytes = pdf.Versiegeln(bytes, siegel, wasserzeichen ?? titel, ort);
        }
        var d = new Dokument
        {
            SchuleId = schule,
            Art = art,
            Bezugsart = bezugsart,
            BezugId = bezugId,
            Stichtag = stichtag,
            Titel = titel,
            Inhalt = text,
            Pdf = bytes,
            Pruefsumme = Pruefwerte.Von(bytes),
            Pruefcode = code,
            Archivfrist = stichtag.AddYears(art is Dokumentart.Zugangsbrief or Dokumentart.Probesignatur ? 1 : 10),
            NeuausstellungVonId = neuausstellungVon,
            Kontext = ausfuehrung.Kontext,
            VorgangId = vorgang.Id,
        };
        db.Add(d);
        return d;
    }

    /// <summary>Ersetzt Platzhalter {Name} durch Werte (Werte sind zum Stichtag aufgelöst, R7).</summary>
    public static string Ausfuellen(string vorlage, IReadOnlyDictionary<string, string> werte)
    {
        var sb = new StringBuilder(vorlage);
        foreach (var (k, v) in werte)
        {
            sb.Replace("{" + k + "}", v);
        }

        return sb.ToString();
    }
}

/// <summary>Öffentliche Adresse der Anwendung (für QR-Codes und Links in Mails).</summary>
public sealed class Oberflaechenadresse(Uri basis)
{
    public Uri Basis { get; } = basis;

    public string Absolut(string pfad) => new Uri(Basis, pfad).ToString();
}
