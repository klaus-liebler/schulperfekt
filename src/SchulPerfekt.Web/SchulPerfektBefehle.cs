using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Web.Components.Layout;
using SchulPerfekt.Web.Sicherheit;

using Webkern.Oberflaeche.Befehle;

namespace SchulPerfekt.Web;

/// <summary>
/// Befehle für die Alles-Suche (Gruppe „Befehle“) und die Tastaturbefehle (webkern): alle Menüpunkte mit derselben Freigabe wie im Menü
/// (eigene Rollen, <see cref="Hauptmenue"/>), dazu Unterseiten ohne eigenen Menüpunkt. Alt+1 … Alt+9, Alt+0 = die ersten zehn Menüpunkte
/// in Menü-Reihenfolge; Strg+K oder „/“ springen wie bisher in die Alles-Suche (FA-3231).
/// </summary>
public static class SchulPerfektBefehle
{
    public const string Suchfeld = "#alles-suche";

    private static readonly Dictionary<string, string> Stichwoerter = new(StringComparer.Ordinal)
    {
        [""] = "start startseite übersicht heute",
        ["aufgaben"] = "todo erledigen offen",
        ["tagesplan"] = "heute stunden plan tag",
        ["vertretung"] = "vertretungsplan ausfall krank",
        ["klassenbuch"] = "anwesenheit fehlzeiten eintrag",
        ["krankmeldungen"] = "krank krankmeldung entschuldigung abwesend",
        ["leistung"] = "noten kompetenzen bewertung",
        ["zeugnisse"] = "zeugnis halbjahr",
        ["raeume"] = "raum buchen buchung",
        ["maengel"] = "mangel defekt reparatur prüffrist",
        ["schluessel"] = "schlüssel schließanlage",
        ["personen"] = "schüler schülerinnen eltern lehrkräfte akte",
        ["personen/neu"] = "neuaufnahme anmelden aufnahme neu",
        ["termine"] = "kalender termin",
        ["nachrichten"] = "nachricht mitteilung eltern",
        ["stundenplan"] = "stunden plan",
        ["einstellungen"] = "konfiguration schule",
        ["hilfe"] = "anleitung touren tastenkürzel",
    };

    /// <summary>Registrierung im Betrieb: Rollen der angemeldeten Person aus dem Rechteprüfer (einmal je Filterlauf).</summary>
    public static void Registrieren(BefehlsBauer b) => Registrieren(b, RollenAusDatenbankAsync);

    /// <summary>Registrierung mit eigener Rollenquelle (Tests).</summary>
    public static void Registrieren(BefehlsBauer b, Func<BefehlsKontext, ValueTask<IReadOnlySet<Rolle>>> rollen)
    {
        ArgumentNullException.ThrowIfNull(b);
        ArgumentNullException.ThrowIfNull(rollen);
        b.Suchfeld(Suchfeld, "Strg+K", "/");
        b.Hinweis("F8", "Schnellauswahl für Anrufe und Anliegen am Tresen (Sekretariat, Schulleitung)");

        // Freigabe wie im Menü: derselbe Punkt, berechnet mit den eigenen Rollen
        Func<BefehlsKontext, ValueTask<bool>> WieMenue(string ziel) => async k =>
        {
            var eigene = await rollen(k);
            var test = k.Dienste.GetService<IConfiguration>()?.GetValue("Anmeldung:Testanmeldung", false) ?? false;
            return Hauptmenue.Punkte(r => r.Any(eigene.Contains), test).FirstOrDefault(p => p.Ziel == ziel) is { Gesperrt: null };
        };
        Func<BefehlsKontext, ValueTask<bool>> Hat(params Rolle[] r) => async k => r.Any((await rollen(k)).Contains);

        var platz = 0;
        foreach (var p in Hauptmenue.InMenueReihenfolge(Hauptmenue.Punkte(_ => true, testanmeldung: true)))
        {
            platz++;
            b.Ansicht(p.Titel, p.Ziel, Stichwoerter.GetValueOrDefault(p.Ziel), p.Gruppe, pruefung: WieMenue(p.Ziel),
                kuerzel: platz <= 10 ? Tastenkuerzel.AltZiffer(platz).ToString() : null);
        }

        // Unterseiten ohne eigenen Menüpunkt (früher Zusatz-Funktionen der Alles-Suche)
        b.Bereich("Unterricht", g => g
            .Ansicht("Quiz und Abstimmung (Podium)", "quiz", "quiz umfrage abstimmung podium", pruefung: Hat(Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Schulleitung))
            .Ansicht("Werkzeuge: GeoGebra, H5P, Zeichenfläche", "werkzeuge", "geogebra h5p zeichnen tafel", pruefung: Hat(Rolle.Lehrkraft, Rolle.Paedagogik, Rolle.Schulleitung))
            .Ansicht("App-Katalog (Lern-Apps)", "lernapps", "apps lernapps katalog", pruefung: Hat(Rolle.Lehrkraft, Rolle.Schulleitung, Rolle.Systemverwaltung)));
        b.Bereich("Heute", g => g
            .Ansicht("Entschuldigungen im Klassenbuch", "klassenbuch/entschuldigungen", "entschuldigung fehlzeit", pruefung: WieMenue("krankmeldungen"))
            .Ansicht("Kontaktänderungen", "kontaktaenderungen", "adresse telefon änderung eltern", pruefung: WieMenue("krankmeldungen")));
        b.Bereich("Haus", g => g.Ansicht("Prüffristen", "pruefungen", "prüfung frist wartung", pruefung: WieMenue("maengel")));
        b.Bereich("Schule", g => g
            .Formular("Dokument erstellen", "dokumente/neu", "dokument neu brief bescheinigung", pruefung: WieMenue("dokumente"))
            .Ansicht("Kalender", "kalender", "schuljahr ferien termine", pruefung: WieMenue("stundenplan")));
        b.Bereich("Persönlich", g => g
            .Ansicht("Meine Rechte", "rechte", "rollen berechtigung zugriff")
            .Ansicht("Anmeldung und Sicherheit", "konto/sicherheit", "passwort zweiter faktor passkey")
            .Ansicht("Zugänge verwalten", "verwaltung/zugaenge", "zugangslink sperren zweiter faktor", pruefung: Hat(Rolle.Systemverwaltung)));
        b.Aktion("Tastenkürzel anzeigen", "webkern:kuerzel", "hilfe tastatur kürzel tastenkürzel", "Hilfe");

        b.Ausnehmen("/anmelden", "Anmeldeseite")
            .Ausnehmen("/anmelden/zweiter-faktor", "Schritt innerhalb der Anmeldung")
            .Ausnehmen("/registrieren", "Zugang einrichten, nur über den Einladungslink")
            .Ausnehmen("/zugang", "nur über den Zugangslink mit Token")
            .Ausnehmen("/nicht-gefunden", "Seite für unbekannte Adressen")
            .Ausnehmen("/spielzeit", "Schulungsbetrieb, erreichbar über die Spielzeitleiste");
    }

    private static ValueTask<IReadOnlySet<Rolle>> RollenAusDatenbankAsync(BefehlsKontext k) => k.EinmalAsync<IReadOnlySet<Rolle>>("rollen", async () =>
    {
        await using var bereich = k.Dienste.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        Anspruch.Uebertragen(k.Benutzer, bereich.ServiceProvider.GetRequiredService<Ausfuehrung>(), Kanal.Verwaltung);
        var eigene = await bereich.ServiceProvider.GetRequiredService<Rechtepruefer>().EigeneRollenAsync();
        return eigene.Select(r => r.Rolle).ToHashSet();
    });
}
