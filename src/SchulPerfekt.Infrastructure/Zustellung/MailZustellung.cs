using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MimeKit;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Dokumente;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Mandanten;
using SchulPerfekt.Domain.Personen;

namespace SchulPerfekt.Infrastructure.Zustellung;

public enum Mailsicherheit
{
    StartTls,
    Tls,
    Keine,
}

/// <summary>Einstellungen „Zustellung:Mail“. Das Kennwort kommt nur aus der Umgebung (/opt/schulperfekt/.env), nie aus dem Repository.</summary>
public sealed class Mailoptionen
{
    public string? Host { get; set; }

    public int Port { get; set; } = 587;

    public Mailsicherheit Sicherheit { get; set; } = Mailsicherheit.StartTls;

    public string? Benutzer { get; set; }

    public string? Kennwort { get; set; }

    /// <summary>Absenderadresse; leer: Mailadresse der Schule aus den Schulangaben.</summary>
    public string? Absender { get; set; }

    /// <summary>Testsystem: alle Mails an diese eine Adresse umleiten (Betreff nennt das Empfänger-Pseudonym).</summary>
    public string? Umleitung { get; set; }

    public bool Aktiv => !string.IsNullOrWhiteSpace(Host);
}

/// <summary>
/// Mailversand über SMTP (Fahrplan I6 „Echte Anbindungen“). Der Postausgang speichert nur das Pseudonym des Empfängers; die Adresse wird erst
/// beim Versand aus dem gültigen Kontaktweg gelesen (Zustellung vor Allgemein). Dokumente gehen als versiegeltes PDF im Anhang mit.
/// Im Log stehen nur Ausgangs-Id und Pseudonym, nie Adresse oder Inhalt.
/// </summary>
public sealed class MailZustellung(Mailoptionen optionen, IServiceScopeFactory bereiche, TimeProvider zeit, ILogger<MailZustellung> log) : IZustellkanal
{
    public Ausgangskanal Kanal => Ausgangskanal.Mail;

    public string Beschreibung => $"SMTP {optionen.Host}:{optionen.Port} ({optionen.Sicherheit}){(optionen.Umleitung is { Length: > 0 } ? ", umgeleitet (Testsystem)" : "")}";

    public bool Echt => true;

    public async Task SendenAsync(Postausgangseintrag eintrag, CancellationToken abbruch)
    {
        var nachricht = await NachrichtAsync(eintrag, abbruch);
        using var smtp = new SmtpClient();
        await smtp.ConnectAsync(optionen.Host!, optionen.Port, optionen.Sicherheit switch
        {
            Mailsicherheit.Tls => SecureSocketOptions.SslOnConnect,
            Mailsicherheit.Keine => SecureSocketOptions.None,
            _ => SecureSocketOptions.StartTls,
        }, abbruch);
        if (!string.IsNullOrEmpty(optionen.Benutzer))
        {
            await smtp.AuthenticateAsync(optionen.Benutzer, optionen.Kennwort ?? "", abbruch);
        }

        await smtp.SendAsync(new SendRequest(nachricht), abbruch);
        await smtp.DisconnectAsync(true, abbruch);
        log.LogInformation("Mail: Ausgang {Id} an {Empfaenger} übergeben", eintrag.Id, eintrag.Adresse);
    }

    /// <summary>Baut die Mail; wirft, wenn die Person keine gültige Mailadresse hat (der Ausgang wird dann „fehlgeschlagen“).</summary>
    public async Task<MimeMessage> NachrichtAsync(Postausgangseintrag eintrag, CancellationToken abbruch)
    {
        await using var scope = bereiche.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
        var heute = Schulzeit.Heute(zeit);
        string adresse;
        if (eintrag.EmpfaengerPersonId is { } person)
        {
            adresse = await db.Gueltig<Kontaktweg>(heute).Where(k => k.PersonId == person && k.Art == Kontaktart.Mail && k.Verwendung != Kontaktverwendung.Notfall)
                          .OrderBy(k => k.Verwendung == Kontaktverwendung.Zustellung ? 0 : 1).ThenBy(k => k.Reihenfolge).Select(k => k.Wert).FirstOrDefaultAsync(abbruch)
                      ?? throw new InvalidOperationException($"Keine gültige Mailadresse für {eintrag.Adresse}");
        }
        else
        {
            adresse = eintrag.Adresse.Contains('@', StringComparison.Ordinal) ? eintrag.Adresse : throw new InvalidOperationException("Ausgang ohne Empfänger");
        }

        var schule = eintrag.SchuleId is { } s
            ? await db.Q<Schulangaben>().Where(a => a.SchuleId == s && a.ErsetztDurchId == null).OrderByDescending(a => a.GueltigVon).FirstOrDefaultAsync(abbruch)
            : null;
        var absender = optionen.Absender is { Length: > 0 } a2 ? a2 : schule?.Mail ?? throw new InvalidOperationException("Absender fehlt (Zustellung:Mail:Absender)");
        var m = new MimeMessage();
        m.From.Add(new MailboxAddress(schule?.Name ?? "SchulPerfekt", absender));
        var umgeleitet = optionen.Umleitung is { Length: > 0 } u;
        m.To.Add(MailboxAddress.Parse(umgeleitet ? optionen.Umleitung! : adresse));
        m.Subject = umgeleitet ? $"[Test, an {eintrag.Adresse}] {eintrag.Betreff}" : eintrag.Betreff;
        m.MessageId = $"{eintrag.Id:N}@schulperfekt";
        m.Headers.Add("Auto-Submitted", "auto-generated");
        const string Fuss = "Diese Nachricht wurde von SchulPerfekt versendet und mit dem Schulsiegel signiert. Bitte nicht auf diese Mail antworten, "
                            + "sondern die Schule über das Elternportal oder telefonisch erreichen.";
        var html = Fachregeln.HtmlBereinigung.IstHtml(eintrag.Inhalt);
        var koerper = new BodyBuilder
        {
            TextBody = (html ? Fachregeln.HtmlBereinigung.AlsText(eintrag.Inhalt) : eintrag.Inhalt) + "\n\n--\n" + Fuss,
            // Elternbriefe mit Gestaltung zusätzlich als HTML (der Inhalt ist serverseitig bereinigt, der Rahmen kommt aus dem Code)
            HtmlBody = html ? eintrag.Inhalt + $"<hr><p style=\"font-size:12px;color:#55625b\">{System.Net.WebUtility.HtmlEncode(Fuss)}</p>" : null,
        };
        if (eintrag.DokumentId is { } dokument)
        {
            var d = await db.Q<Dokument>().Where(x => x.Id == dokument).Select(x => new { x.Titel, x.Pdf }).SingleAsync(abbruch);
            koerper.Attachments.Add(Dateiname(d.Titel) + ".pdf", d.Pdf, new ContentType("application", "pdf"));
        }

        m.Body = koerper.ToMessageBody();
        return m;
    }

    private static string Dateiname(string titel) =>
        new string(titel.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '-').ToArray()).Trim('-') is { Length: > 0 } n ? n : "Dokument";
}
