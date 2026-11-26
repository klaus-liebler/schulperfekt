using Radzen;

namespace SchulPerfekt.Web;

/// <summary>
/// Einheitliche Rückfragen (FA-3230): Löschen, Entfernen, Zurücknehmen und alles Unumkehrbare erst nach ausdrücklicher Bestätigung –
/// mit dem Namen dessen, was betroffen ist, und einer Schaltfläche, die die Folge nennt („Löschen“, nicht „OK“).
/// </summary>
public static class Rueckfragen
{
    public static async Task<bool> BestaetigenAsync(this DialogService dialoge, string frage, string titel, string ja = "Ja", string nein = "Abbrechen") =>
        await dialoge.Confirm(frage, titel, new ConfirmOptions { OkButtonText = ja, CancelButtonText = nein, CloseDialogOnOverlayClick = false, Width = "480px" }) == true;

    /// <summary>„„Was“ löschen?“ mit Hinweis, ob es rückgängig zu machen ist.</summary>
    public static Task<bool> LoeschenAsync(this DialogService dialoge, string was, string? folge = null) =>
        dialoge.BestaetigenAsync($"{was} wird gelöscht.{(folge is null ? "" : " " + folge)}", $"{was} löschen?", "Löschen");
}
