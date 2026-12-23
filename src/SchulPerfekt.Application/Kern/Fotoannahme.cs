using SchulPerfekt.Domain.Gemeinsam;
using CorePerfect.Ressourcen;

namespace SchulPerfekt.Application.Kern;

/// <summary>Hochgeladene Bilder vor dem Speichern prüfen und von Standort, Gerätedaten und Anhängseln befreien (NFA-30). Jeder Dienst, der Bilder ablegt, geht hier durch.</summary>
public static class Fotoannahme
{
    public static byte[]? Optional(byte[]? foto) => foto is { Length: > 0 } ? Bereinigt(foto) : null;

    public static byte[] Bereinigt(byte[] bild) => Fotos.BildBereinigen(bild)
        ?? throw new FachlicherFehler("FORMAT", "Das Bild lässt sich nicht lesen. Bitte ein Bild als PNG, JPEG, GIF oder WebP wählen.");
}
