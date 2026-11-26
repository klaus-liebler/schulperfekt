using System.Net;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Mandanten;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Application.Kommunikation;

/// <summary>
/// Darstellung eines Elternbriefs (Klaus, 24.11.2026): bereinigter Rich-Text, Platzhalter je Empfänger ({{Anrede formal}}, {{Vorname Kind}} …) und
/// Gestaltung (Schulbriefkopf, jahreszeitliche Motive) als HTML mit Inline-Stilen, damit App, Portal und Mail gleich aussehen. Die Gestaltung ist
/// ein fester Rahmen aus dem Code; nur der bereinigte Inhalt stammt von der schreibenden Person.
/// </summary>
public sealed class Briefdarstellung(Datenbank db, Ausfuehrung ausfuehrung, Personenverzeichnis verzeichnis)
{
    public static readonly Serienbriefwerte Musterwerte = new("Erika", "Mustermann", Anredegeschlecht.Weiblich, [("Max", "Mustermann", "2b")]);

    /// <summary>Brief für eine empfangende Person und ihre Kinder in diesem Versand; ohne Person mit Musterwerten (Vorschau, Archiv).</summary>
    public async Task<string> HtmlAsync(Nachricht n, Guid? personId, IReadOnlyCollection<Guid> kinder, CancellationToken abbruch = default)
    {
        var werte = personId is { } p ? await WerteAsync(p, kinder, abbruch) : Musterwerte;
        var inhalt = HtmlBereinigung.IstHtml(n.Inhalt) ? HtmlBereinigung.Bereinigen(n.Inhalt) : HtmlBereinigung.AusText(n.Inhalt);
        inhalt = Serienbrief.Einsetzen(inhalt, werte);
        var schule = await db.Gueltig<Schulangaben>(ausfuehrung.Heute).Where(s => s.SchuleId == n.SchuleId).FirstOrDefaultAsync(abbruch);
        var datum = n.Versandzeitpunkt is { } z ? DateOnly.FromDateTime(Domain.Gemeinsam.Schulzeit.Lokal(z)) : ausfuehrung.Heute;
        return Rahmen(n.Gestaltung, n.Titel, inhalt, schule, datum);
    }

    public async Task<Serienbriefwerte> WerteAsync(Guid person, IReadOnlyCollection<Guid> kinder, CancellationToken abbruch = default)
    {
        var heute = ausfuehrung.Heute;
        var name = await db.Gueltig<Personenname>(heute).Where(x => x.PersonId == person).FirstOrDefaultAsync(abbruch);
        var geschlecht = await db.Gueltig<Personenkern>(heute).Where(x => x.PersonId == person).Select(x => (Geschlecht?)x.Geschlecht).FirstOrDefaultAsync(abbruch);
        var k = await verzeichnis.KurzAsync(kinder, heute, abbruch);
        return new Serienbriefwerte(name?.Rufname ?? name?.Vorname ?? "", name?.Nachname ?? "",
            geschlecht switch { Geschlecht.Weiblich => Anredegeschlecht.Weiblich, Geschlecht.Maennlich => Anredegeschlecht.Maennlich, _ => Anredegeschlecht.Neutral },
            kinder.Where(k.ContainsKey).Select(x => (k[x].Vorname, k[x].Nachname, k[x].Klasse)).ToList());
    }

    private static string E(string s) => WebUtility.HtmlEncode(s);

    /// <summary>Fester Rahmen je Gestaltung (Inline-Stile für Mail).</summary>
    public static string Rahmen(Briefgestaltung g, string titel, string inhalt, Schulangaben? s, DateOnly datum)
    {
        var schrift = "font-family: Segoe UI, Arial, sans-serif; font-size: 15px; line-height: 1.5; color: #1f2a24;";
        var kopf = s is null ? "" :
            $"""<div style="display:flex;justify-content:space-between;align-items:flex-end;border-bottom:3px solid #1f6b4f;padding-bottom:8px;margin-bottom:16px"><div><div style="font-size:19px;font-weight:700;color:#1f6b4f">{E(s.Name)}</div><div style="font-size:12px;color:#55625b">{E(s.Strasse)} · {E(s.Postleitzahl)} {E(s.Ort)} · Tel. {E(s.Telefon)} · {E(s.Mail)}</div></div><div style="font-size:12px;color:#55625b">{E(s.Ort)}, {datum:dd.MM.yyyy}</div></div>""";
        var titelHtml = $"""<h2 style="margin:0 0 12px;font-size:20px">{E(titel)}</h2>""";
        return g switch
        {
            Briefgestaltung.Schulbriefkopf => $"""<div style="{schrift}">{kopf}{titelHtml}{inhalt}</div>""",
            Briefgestaltung.Weihnachten => $"""<div style="{schrift};border:3px solid #b3261e;border-radius:12px;padding:18px 22px;background:#fffaf5"><div style="text-align:center;font-size:22px;letter-spacing:8px;color:#1f6b4f">❄ ✦ 🎄 ✦ ❄</div>{(s is null ? "" : $"<div style=\"text-align:center;font-size:12px;color:#8a1c16\">{E(s.Name)}</div>")}<h2 style="margin:10px 0 12px;font-size:21px;color:#b3261e;text-align:center">{E(titel)}</h2>{inhalt}<div style="text-align:center;font-size:20px;letter-spacing:8px;color:#b3261e;margin-top:12px">⭐ 🕯 ⭐</div></div>""",
            Briefgestaltung.Fruehling => $"""<div style="{schrift};border:3px solid #7cb342;border-radius:12px;padding:18px 22px;background:#f7fbef"><div style="text-align:center;font-size:22px;letter-spacing:8px">🌷 🌼 🌱 🌼 🌷</div><h2 style="margin:10px 0 12px;font-size:21px;color:#4e7d1e;text-align:center">{E(titel)}</h2>{inhalt}</div>""",
            Briefgestaltung.Sommer => $"""<div style="{schrift};border:3px solid #f0a500;border-radius:12px;padding:18px 22px;background:#fffbea"><div style="text-align:center;font-size:22px;letter-spacing:8px">☀ 🌻 🍦 🌻 ☀</div><h2 style="margin:10px 0 12px;font-size:21px;color:#a86b00;text-align:center">{E(titel)}</h2>{inhalt}</div>""",
            _ => $"""<div style="{schrift}">{titelHtml}{inhalt}</div>""",
        };
    }
}
