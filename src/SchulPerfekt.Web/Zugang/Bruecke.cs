using System.Security.Claims;

namespace SchulPerfekt.Web.Zugang;

/// <summary>Ein Konto aus Sicht des Fachmodells (Person bzw. Benutzerkonto): wer es ist und ob ein zweiter Faktor Pflicht ist.</summary>
/// <param name="Id">Id im Fachmodell – zugleich Id des Anmeldekontos.</param>
/// <param name="Kennung">Anmeldename (klein geschrieben).</param>
/// <param name="Rollen">Anzeigenamen der Rollen (nur zur Anzeige).</param>
/// <param name="ZweiterFaktorPflicht">Rolle mit Verwaltungs- oder Freigaberechten: zweiter Faktor Pflicht.</param>
public sealed record Fachkonto(Guid Id, string Kennung, string Name, string? Email, IReadOnlyList<string> Rollen, bool Aktiv, bool ZweiterFaktorPflicht);

/// <summary>
/// Brücke vom gemeinsamen Baustein „Anmeldung“ zum Fachmodell des jeweiligen Systems: Konten finden, Claims der Sitzung bilden
/// (Rollen, aktive Rolle …), Rechte für die Verwaltung der Zugänge, Protokoll. Die EINZIGE systemeigene Datei des Bausteins.
/// </summary>
public interface IAnmeldeBruecke
{
    /// <summary>Name des Systems (Seitentitel, Passkey-Anzeige, Authenticator-App).</summary>
    string Produkt { get; }

    Task<Fachkonto?> KontoAsync(Guid id, CancellationToken abbruch = default);

    Task<Fachkonto?> KontoNachKennungAsync(string kennung, CancellationToken abbruch = default);

    /// <summary>Konto zu einer Mailadresse (nur für <see cref="AnmeldeOptionen.SsoPerMailZuordnen"/>); <c>null</c>, wenn keins oder mehrere.</summary>
    Task<Fachkonto?> KontoNachMailAsync(string email, CancellationToken abbruch = default);

    /// <summary>Alle Konten mit Zugang (Übersicht der Zugänge, Testanmeldung).</summary>
    Task<IReadOnlyList<Fachkonto>> KontenAsync(CancellationToken abbruch = default);

    /// <summary>Claims der Sitzung, wie sie der Rest der Anwendung liest (Kennung, Name, Rollen, aktive Rolle …).</summary>
    IEnumerable<Claim> Claims(Fachkonto konto);

    /// <summary>Klick-Anmeldung ohne Passwort – nur in Übungs- bzw. Lerninstanzen (und in der Entwicklung).</summary>
    bool TestanmeldungErlaubt { get; }

    /// <summary>Darf Zugänge verwalten (Zugangslinks, zweiten Faktor zurücksetzen, sperren)?</summary>
    bool IstVerwaltung(ClaimsPrincipal benutzer);

    /// <summary>Eintrag im Protokoll der Anwendung (ohne Personendaten im Text).</summary>
    Task ProtokollierenAsync(string art, Guid? konto, string text, CancellationToken abbruch = default);
}
