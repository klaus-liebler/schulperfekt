using Microsoft.JSInterop;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Web.Sicherheit;

/// <summary>
/// Signieren im Browser (FK-09 R12): der Prüfwert wird mit dem nicht exportierbaren Schlüssel des Geräts signiert (signatur.js).
/// Fehlt der Schlüssel, gibt es eine erklärte Sperre mit Abhilfe statt eines Fehlers (R14).
/// </summary>
public sealed class BrowserSignatur(IJSRuntime js, Arbeitsbereich arbeit)
{
    private sealed record Signiert(string ZertifikatId, string Signatur);

    public async Task<Freigabe> BereitAsync()
    {
        var person = Anspruch.Wert(await arbeit.NutzerAsync(), Anspruch.PersonId);
        var id = person is null ? null : await js.InvokeAsync<string?>("scSignatur.vorhanden", person.ToString());
        return id is null
            ? Freigabe.Nein("ZERTIFIKAT_FEHLT", "Senden ist erst nach dem Signieren möglich. Bitte zuerst auf diesem Gerät ein Signaturzertifikat erzeugen – 1 Minute.", null,
                new Sprungziel("Zertifikat erzeugen", "signatur"))
            : Freigabe.Ja;
    }

    public async Task<(Guid Zertifikat, byte[] Signatur)> SignierenAsync(string pruefwert)
    {
        var person = Anspruch.Wert(await arbeit.NutzerAsync(), Anspruch.PersonId);
        var s = await js.InvokeAsync<Signiert?>("scSignatur.signieren", person.ToString(), pruefwert)
                ?? throw new FachlicherFehler("ZERTIFIKAT_FEHLT", "Bitte zuerst auf diesem Gerät ein Signaturzertifikat erzeugen – 1 Minute.", null, new Sprungziel("Zertifikat erzeugen", "signatur"));
        return (Guid.Parse(s.ZertifikatId), Convert.FromBase64String(s.Signatur));
    }
}
