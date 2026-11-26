using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Stundenplan;

namespace SchulPerfekt.Application.Personen;

/// <summary>Angaben für eine Neuaufnahme am Tresen (UC-201).</summary>
public sealed record Neuaufnahme(
    string Vorname,
    string Nachname,
    DateOnly Geburtsdatum,
    Geschlecht Geschlecht,
    DateOnly AufnahmeAb,
    Zugehoerigkeitsart Art = Zugehoerigkeitsart.Schueler,
    Guid? DieselbePersonId = null,
    IReadOnlyList<Guid>? AndereAusgeschlossen = null,
    string? AusschlussGrund = null,
    Guid? AufnahmeverfahrenId = null);

/// <summary>Treffer der Dublettenprüfung (FA-205); Treffer anderer Schulen ohne deren Schuldaten.</summary>
public sealed record Dublettentreffer(Guid PersonId, string Name, DateOnly? Geburtsdatum, string Grund, bool AnDieserSchule);

/// <summary>Wirkung einer Sorgerechtsänderung vorab (UC-210 Schritt 2).</summary>
public sealed record Sorgerechtswirkung(IReadOnlyList<string> Punkte);

/// <summary>Personen, Familienmodell und Schullaufbahn pflegen (FK-02).</summary>
public sealed class PersonenDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Familienmodell familie,
    AufgabenDienst aufgaben)
{
    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    /// <summary>Dublettenprüfung (FA-205): gleicher Name + Geburtsdatum, ähnlicher Name (Kölner Phonetik) + Geburtsdatum.</summary>
    public async Task<IReadOnlyList<Dublettentreffer>> DublettenAsync(string vorname, string nachname, DateOnly geburtsdatum, CancellationToken abbruch = default)
    {
        var kandidaten = await (from k in db.Q<Personenkern>().Where(k => k.ErsetztDurchId == null && k.Geburtsdatum == geburtsdatum)
                                join n in db.Q<Personenname>().Where(n => n.ErsetztDurchId == null) on k.PersonId equals n.PersonId
                                select new { k.PersonId, n.Vorname, n.Nachname, k.Geburtsdatum }).ToListAsync(abbruch);
        var ausgeschlossen = await db.Q<Dublettenausschluss>().Select(d => new { d.PersonAId, d.PersonBId }).ToListAsync(abbruch);
        var anSchule = await db.Gueltig<Zugehoerigkeit>(ausfuehrung.Heute).Where(z => z.SchuleId == ausfuehrung.Schule).Select(z => z.PersonId).ToListAsync(abbruch);
        var pv = KoelnerPhonetik.Code(vorname);
        var pn = KoelnerPhonetik.Code(nachname);
        return kandidaten
            .Select(k =>
            {
                var gleich = string.Equals(k.Vorname, vorname.Trim(), StringComparison.CurrentCultureIgnoreCase) && string.Equals(k.Nachname, nachname.Trim(), StringComparison.CurrentCultureIgnoreCase);
                var aehnlich = KoelnerPhonetik.Code(k.Vorname) == pv && KoelnerPhonetik.Code(k.Nachname) == pn;
                return (k, grund: gleich ? "gleicher Name und Geburtsdatum" : aehnlich ? "ähnlicher Name (phonetisch) und gleiches Geburtsdatum" : null);
            })
            .Where(x => x.grund is not null)
            .GroupBy(x => x.k.PersonId).Select(g => g.First())
            .Select(x =>
            {
                var hier = anSchule.Contains(x.k.PersonId);
                return new Dublettentreffer(x.k.PersonId, hier ? $"{x.k.Vorname} {x.k.Nachname}" : "Person existiert in der Installation", hier ? x.k.Geburtsdatum : null, x.grund!, hier);
            })
            .ToList();
    }

    /// <summary>Neuaufnahme (UC-201) inkl. Dublettenentscheidung, Zugehörigkeit, Pflichtmerkmal-Aufgaben. Ereignis „Zugehörigkeit begonnen“ legt das Konto an.</summary>
    public async Task<Ergebnis<Guid>> AufnehmenAsync(Neuaufnahme a, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Stammdaten, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(a.Vorname) || string.IsNullOrWhiteSpace(a.Nachname))
        {
            throw new FachlicherFehler("PFLICHTFELD", "Bitte Vor- und Nachnamen angeben.");
        }

        var treffer = await DublettenAsync(a.Vorname, a.Nachname, a.Geburtsdatum, abbruch);
        var ungeklaert = treffer.Where(t => t.PersonId != a.DieselbePersonId && !(a.AndereAusgeschlossen ?? []).Contains(t.PersonId)).ToList();
        if (a.DieselbePersonId is null && ungeklaert.Count > 0)
        {
            throw new FachlicherFehler("DUBLETTE_UNGEKLAERT", $"Mögliche Dublette: {ungeklaert[0].Grund}. Bitte „dieselbe Person“ oder „andere Person“ wählen.");
        }

        var v = vorgaenge.Neu(a.Art == Zugehoerigkeitsart.Angemeldet ? "Anmeldung erfasst" : "Neuaufnahme", Umkehrbarkeit.Umkehrbar, a.AusschlussGrund);
        Guid personId;
        if (a.DieselbePersonId is { } bestehend)
        {
            personId = bestehend;
        }
        else
        {
            var p = new Person();
            db.Add(p);
            personId = p.Id;
            db.Add(Zeitachse.Erfassen(new Personenname { PersonId = p.Id, Vorname = a.Vorname.Trim(), Nachname = a.Nachname.Trim() }, a.Geburtsdatum, null, v));
            db.Add(Zeitachse.Erfassen(new Personenkern { PersonId = p.Id, Geburtsdatum = a.Geburtsdatum, Geschlecht = a.Geschlecht }, a.Geburtsdatum, null, v));
            foreach (var andere in a.AndereAusgeschlossen ?? [])
            {
                if (string.IsNullOrWhiteSpace(a.AusschlussGrund))
                {
                    throw new FachlicherFehler("GRUND_FEHLT", "Bitte begründen, warum es eine andere Person ist.");
                }

                db.Add(new Dublettenausschluss { PersonAId = p.Id, PersonBId = andere, VorgangId = v.Id });
            }
        }

        db.Add(Zeitachse.Erfassen(new Zugehoerigkeit { PersonId = personId, SchuleId = ausfuehrung.Schule, Art = a.Art, AufnahmeverfahrenId = a.AufnahmeverfahrenId },
            a.AufnahmeAb, null, v));
        vorgaenge.Bezug(v, "Person", personId);
        vorgaenge.Ereignis(v, Ereignisarten.ZugehoerigkeitBegonnen, "Person", personId, a.AufnahmeAb);
        if (a.Art == Zugehoerigkeitsart.Schueler)
        {
            await PflichtmerkmaleAsync(v, personId, abbruch);
        }

        await db.SaveChangesAsync(abbruch);
        return new(personId, NaechsteSchritte.Mit("Person aufgenommen.",
            new Folgeschritt("Klasse zuordnen", $"personen/{personId}?tab=laufbahn", true),
            new Folgeschritt("Familie erfassen", $"personen/{personId}?tab=familie"),
            new Folgeschritt("Einladungscodes für Eltern erzeugen", $"personen/{personId}?tab=familie")));
    }

    /// <summary>Fehlende Pflichtmerkmale werden Aufgaben mit Frist, keine Blocker (UC-201 Schritt 5).</summary>
    public async Task PflichtmerkmaleAsync(Vorgang v, Guid personId, CancellationToken abbruch = default)
    {
        var pflicht = await db.Q<Merkmalart>().Where(m => m.PflichtFuerSchueler).ToListAsync(abbruch);
        var vorhanden = await db.Gueltig<Merkmal>(ausfuehrung.Heute).Where(m => m.PersonId == personId).Select(m => m.MerkmalartId).ToListAsync(abbruch);
        foreach (var m in pflicht.Where(m => !vorhanden.Contains(m.Id)))
        {
            await aufgaben.AnlegenAsync(v, Aufgabenregeln.Pflichtmerkmal, $"Pflichtmerkmal:{personId:N}:{m.Schluessel}", "Person", personId, Rolle.Sekretariat, null,
                $"Pflichtangabe fehlt: {m.Name}", ausfuehrung.Jetzt.AddDays(14), $"personen/{personId}?tab=merkmale", TimeSpan.FromDays(14), abbruch: abbruch);
        }
    }

    /// <summary>Name ändern ab Datum oder korrigieren (UC-203).</summary>
    public async Task<NaechsteSchritte> NameAendernAsync(Guid personId, string vorname, string? rufname, string nachname, DateOnly ab, bool korrektur, string? grund,
        CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Stammdaten, new Gegenstandsbereich(ausfuehrung.Schule, PersonId: personId), abbruch);
        var v = vorgaenge.Neu(korrektur ? "Name korrigiert" : "Name geändert ab Datum", Umkehrbarkeit.Umkehrbar, grund);
        var alle = await db.Q<Personenname>().Where(n => n.PersonId == personId).ToListAsync(abbruch);
        var von = korrektur ? alle.Where(n => n.IstAktuell).Min(n => n.GueltigVon) : ab;
        db.Anwenden(Zeitachse.Setzen(alle, new Personenname { PersonId = personId, Vorname = vorname, Rufname = string.IsNullOrWhiteSpace(rufname) ? null : rufname, Nachname = nachname },
            von, null, v, korrektur ? Erfassungsart.Korrektur : Erfassungsart.AenderungAbDatum));
        vorgaenge.Bezug(v, "Person", personId);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit(korrektur ? "Name korrigiert." : $"Name gilt ab {ab:dd.MM.yyyy}.", new Folgeschritt("Datenhistorie ansehen", $"personen/{personId}?tab=historie", true));
    }

    /// <summary>Kontaktweg setzen ab Datum (Telefon/Mail), wirkt an allen Schulen der Person (F1).</summary>
    public async Task<NaechsteSchritte> KontaktSetzenAsync(Guid personId, Kontaktart art, int reihenfolge, string? wert, Kontaktverwendung verwendung, DateOnly ab,
        CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Kontakt, new Gegenstandsbereich(ausfuehrung.Schule, PersonId: personId), abbruch);
        var v = vorgaenge.Neu(string.IsNullOrWhiteSpace(wert) ? "Kontaktweg beendet" : "Kontaktweg geändert ab Datum");
        var alle = await db.Q<Kontaktweg>().Where(k => k.PersonId == personId && k.Art == art && k.Reihenfolge == reihenfolge).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen(alle, string.IsNullOrWhiteSpace(wert) ? null : new Kontaktweg { PersonId = personId, Art = art, Reihenfolge = reihenfolge, Wert = wert.Trim(), Verwendung = verwendung },
            ab, null, v, Erfassungsart.AenderungAbDatum));
        vorgaenge.Bezug(v, "Person", personId);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Kontaktweg gespeichert.", new Folgeschritt("Zur Person", $"personen/{personId}", true));
    }

    public async Task<NaechsteSchritte> MerkmalSetzenAsync(Guid personId, Guid merkmalartId, string? wert, string? nachweis, DateOnly ab, CancellationToken abbruch = default)
    {
        var art = await db.Q<Merkmalart>().SingleAsync(m => m.Id == merkmalartId, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, art.Schutzstufe == Schutzstufe.Besonders ? Datenkategorie.Gesundheit : Datenkategorie.Stammdaten,
            new Gegenstandsbereich(ausfuehrung.Schule, PersonId: personId), abbruch);
        var v = vorgaenge.Neu($"Merkmal „{art.Name}“ gesetzt");
        var alle = await db.Q<Merkmal>().Where(m => m.PersonId == personId && m.MerkmalartId == merkmalartId).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen(alle, string.IsNullOrWhiteSpace(wert) ? null : new Merkmal { PersonId = personId, MerkmalartId = merkmalartId, Wert = wert, Nachweis = nachweis },
            ab, null, v, Erfassungsart.AenderungAbDatum));
        vorgaenge.Bezug(v, "Person", personId);
        await aufgaben.AutomatischSchliessenAsync(v, Aufgabenregeln.Pflichtmerkmal, personId, abbruch);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"„{art.Name}“ gespeichert.", new Folgeschritt("Zur Person", $"personen/{personId}", true));
    }

    /// <summary>Sorgebeziehung anlegen (zu Person oder Organisation).</summary>
    public async Task<Guid> SorgebeziehungAnlegenAsync(Guid kindId, Guid? personId, Guid? organisationId, Sorgeart art, DateOnly ab, string? nachweis,
        CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Familie, new Gegenstandsbereich(ausfuehrung.Schule, PersonId: kindId), abbruch);
        var v = vorgaenge.Neu("Sorgebeziehung erfasst");
        var s = new Sorgebeziehung { KindId = kindId, PersonId = personId, OrganisationId = organisationId };
        db.Add(s);
        db.Add(Zeitachse.Erfassen(new Sorgebeziehungsversion { SorgebeziehungId = s.Id, Art = art, Nachweis = nachweis }, ab, null, v));
        vorgaenge.Bezug(v, "Person", kindId);
        vorgaenge.Ereignis(v, Ereignisarten.FamilienbeziehungGeaendert, "Person", kindId, ab);
        await db.SaveChangesAsync(abbruch);
        return s.Id;
    }

    /// <summary>Wirkung einer Sorgerechtsänderung vorab zeigen (UC-210 Schritt 2): offene Bestätigungen, Zustellwege, Abholung, Kontozugriff.</summary>
    public async Task<Sorgerechtswirkung> SorgerechtWirkungAsync(Guid sorgebeziehungId, Sorgeart? neueArt, DateOnly ab, CancellationToken abbruch = default)
    {
        var s = await db.Q<Sorgebeziehung>().SingleAsync(x => x.Id == sorgebeziehungId, abbruch);
        var vorher = (await familie.SorgeAsync(s.KindId, ab, abbruch)).SingleOrDefault(x => x.SorgebeziehungId == sorgebeziehungId);
        var nachher = neueArt is { } n
            ? Enum.GetValues<Befugnis>().Where(b => Fachregeln.Befugnisregel.Standard((Fachregeln.SorgeartRegel)n, (Fachregeln.BefugnisRegel)b)).ToHashSet()
            : [];
        var punkte = new List<string>();
        foreach (var b in vorher?.Befugnisse.Except(nachher) ?? [])
        {
            punkte.Add(b switch
            {
                Befugnis.Zustellung => "erhält ab dann keine Elternbriefe mehr; offene Bestätigungspflichten entfallen (FK-08 R8)",
                Befugnis.Auskunft => "verliert den Zugriff im Elternportal auf dieses Kind",
                Befugnis.Abholung => "ist nicht mehr abholberechtigt",
                Befugnis.Krankmeldung => "kann das Kind nicht mehr krankmelden",
                Befugnis.Einwilligung => "kann keine Einwilligungen mehr erteilen",
                _ => $"verliert die Befugnis {b}",
            });
        }

        var offene = await db.Q<Domain.Kommunikation.Empfaengerzuordnung>().CountAsync(e => e.KindId == s.KindId && e.PersonId == s.PersonId && e.Pflichtig && e.EntfallenDurchId == null, abbruch);
        if (offene > 0 && punkte.Count > 0)
        {
            punkte.Add($"{offene} Bestätigungspflicht(en) werden neu berechnet; erteilte Bestätigungen bleiben belegt");
        }

        return new Sorgerechtswirkung(punkte.Count > 0 ? punkte : ["keine Änderung der Befugnisse"]);
    }

    /// <summary>Sorgerechtsänderung ab Datum mit Nachweis (UC-210); Ereignis „Familienbeziehung geändert“ (offene Bestätigungen, Rechte).</summary>
    public async Task<NaechsteSchritte> SorgerechtAendernAsync(Guid sorgebeziehungId, Sorgeart? neueArt, DateOnly ab, string nachweis, CancellationToken abbruch = default)
    {
        var s = await db.Q<Sorgebeziehung>().SingleAsync(x => x.Id == sorgebeziehungId, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Familie, new Gegenstandsbereich(ausfuehrung.Schule, PersonId: s.KindId), abbruch);
        if (string.IsNullOrWhiteSpace(nachweis))
        {
            throw new FachlicherFehler("NACHWEIS_FEHLT", "Bitte den Nachweis angeben (z. B. Beschluss des Familiengerichts vom …).");
        }

        var v = vorgaenge.Neu(neueArt is null ? "Sorgebeziehung beendet" : "Sorgerecht geändert ab Datum", Umkehrbarkeit.Umkehrbar, nachweis);
        var alle = await db.Q<Sorgebeziehungsversion>().Where(x => x.SorgebeziehungId == s.Id).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen(alle, neueArt is { } n ? new Sorgebeziehungsversion { SorgebeziehungId = s.Id, Art = n, Nachweis = nachweis } : null, ab, null, v,
            Erfassungsart.AenderungAbDatum));
        vorgaenge.Bezug(v, "Person", s.KindId);
        vorgaenge.Ereignis(v, Ereignisarten.FamilienbeziehungGeaendert, "Person", s.KindId, ab);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"Sorgerecht ab {ab:dd.MM.yyyy} gespeichert. Klassenleitung erhält einen Hinweis ohne Details.",
            new Folgeschritt("Familie ansehen", $"personen/{s.KindId}?tab=familie", true));
    }

    public async Task<NaechsteSchritte> SperreErfassenAsync(Guid kindId, Guid gesperrtePersonId, Sperrart art, DateOnly ab, DateOnly? bis, string aktenzeichen,
        CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Sperren, new Gegenstandsbereich(ausfuehrung.Schule, PersonId: kindId), abbruch);
        var v = vorgaenge.Neu("Sperre erfasst", Umkehrbarkeit.Umkehrbar, aktenzeichen);
        var alle = await db.Q<Sperre>().Where(x => x.KindId == kindId && x.GesperrtePersonId == gesperrtePersonId && x.Art == art).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen(alle, new Sperre { KindId = kindId, GesperrtePersonId = gesperrtePersonId, Art = art, Aktenzeichen = aktenzeichen }, ab,
            bis?.AddDays(1), v, Erfassungsart.AenderungAbDatum));
        vorgaenge.Bezug(v, "Person", kindId);
        vorgaenge.Ereignis(v, Ereignisarten.FamilienbeziehungGeaendert, "Person", kindId, ab);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Sperre gespeichert. Überall erscheint nur „Besonderheit beim Sorgerecht“.", new Folgeschritt("Familie ansehen", $"personen/{kindId}?tab=familie", true));
    }

    /// <summary>Geschwistervorschlag bestätigen (R3: wirkt erst nach Bestätigung, Art wird gewählt).</summary>
    public async Task<NaechsteSchritte> GeschwisterBestaetigenAsync(Guid kindA, Guid kindB, Geschwisterart art, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Familie, new Gegenstandsbereich(ausfuehrung.Schule, PersonId: kindA), abbruch);
        var (a, b) = kindA.CompareTo(kindB) < 0 ? (kindA, kindB) : (kindB, kindA);
        var v = vorgaenge.Neu("Geschwister bestätigt");
        var alle = await db.Q<Geschwisterbeziehung>().Where(g => g.KindAId == a && g.KindBId == b).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen(alle, new Geschwisterbeziehung { KindAId = a, KindBId = b, Art = art, Herkunft = Geschwisterherkunft.Bestaetigt }, ausfuehrung.Heute, null, v,
            Erfassungsart.AenderungAbDatum));
        vorgaenge.Bezug(v, "Person", kindA);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Geschwister bestätigt.", new Folgeschritt("Familie ansehen", $"personen/{kindA}?tab=familie", true));
    }

    /// <summary>Klassenwechsel, Wiederholung, Überspringen ab Datum (UC-204); höchstens eine Klasse je Stichtag.</summary>
    public async Task<NaechsteSchritte> KlasseZuordnenAsync(Guid personId, Guid klasseId, DateOnly ab, Mitgliedschaftsanlass anlass, string? grund, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Stammdaten, new Gegenstandsbereich(ausfuehrung.Schule, PersonId: personId), abbruch);
        var klassen = db.Q<Lerngruppe>().Where(g => g.Art == Lerngruppenart.Klasse).Select(g => g.Id);
        var bisher = await db.Q<Lerngruppenmitgliedschaft>().Where(m => m.PersonId == personId && klassen.Contains(m.LerngruppeId)).ToListAsync(abbruch);
        var v = vorgaenge.Neu(anlass switch { Mitgliedschaftsanlass.Wiederholung => "Wiederholung", Mitgliedschaftsanlass.Ueberspringen => "Überspringen", _ => "Klassenzuordnung ab Datum" },
            Umkehrbarkeit.Umkehrbar, grund);
        foreach (var gruppe in bisher.Where(m => m.IstAktuell).GroupBy(m => m.LerngruppeId))
        {
            db.Anwenden(Zeitachse.Setzen(gruppe.ToList(), null, ab, null, v, Erfassungsart.AenderungAbDatum));
        }

        var ziel = bisher.Where(m => m.LerngruppeId == klasseId).ToList();
        db.Anwenden(Zeitachse.Setzen(ziel.Where(z => z.IstAktuell), new Lerngruppenmitgliedschaft { LerngruppeId = klasseId, PersonId = personId, Anlass = anlass }, ab, null, v,
            Erfassungsart.AenderungAbDatum));
        vorgaenge.Bezug(v, "Person", personId);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"Klasse gilt ab {ab:dd.MM.yyyy}. Gruppen und Rechte folgen automatisch.",
            new Folgeschritt("Stundenplan der Person prüfen", $"stundenplan?person={personId}", true));
    }

    /// <summary>Abgang zum Datum mit Grund (UC-106): Zugehörigkeit endet; Konto folgt nach Übergangsfrist.</summary>
    public async Task<NaechsteSchritte> AbgangAsync(Guid personId, DateOnly letzterTag, string abgangsgrund, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Stammdaten, new Gegenstandsbereich(ausfuehrung.Schule, PersonId: personId), abbruch);
        var v = vorgaenge.Neu("Abgang", Umkehrbarkeit.Umkehrbar, abgangsgrund);
        var alle = await db.Q<Zugehoerigkeit>().Where(z => z.PersonId == personId && z.SchuleId == ausfuehrung.Schule && z.Art == Zugehoerigkeitsart.Schueler).ToListAsync(abbruch);
        var aenderung = Zeitachse.Setzen(alle, null, letzterTag.AddDays(1), null, v, Erfassungsart.AenderungAbDatum);
        foreach (var n in aenderung.Neu)
        {
            n.Abgangsgrund = abgangsgrund;
        }

        db.Anwenden(aenderung);
        var mitglied = await db.Q<Lerngruppenmitgliedschaft>().Where(m => m.PersonId == personId).ToListAsync(abbruch);
        foreach (var g in mitglied.Where(m => m.IstAktuell).GroupBy(m => m.LerngruppeId))
        {
            db.Anwenden(Zeitachse.Setzen(g.ToList(), null, letzterTag.AddDays(1), null, v, Erfassungsart.AenderungAbDatum));
        }

        vorgaenge.Bezug(v, "Person", personId);
        vorgaenge.Ereignis(v, Ereignisarten.ZugehoerigkeitBeendet, "Person", personId, letzterTag);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"Abgang zum {letzterTag:dd.MM.yyyy} gespeichert.", new Folgeschritt("Schulbescheinigung erzeugen", $"dokumente/neu?art=Schulbescheinigung&person={personId}", true));
    }

    /// <summary>Alle Versionen einer Person für die Datenhistorie (beide Zeitachsen).</summary>
    public async Task<IReadOnlyList<(string Art, string Wert, BitemporaleVersion Version)>> HistorieAsync(Guid personId, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Stammdaten, new Gegenstandsbereich(ausfuehrung.Schule, PersonId: personId), abbruch);
        var liste = new List<(string, string, BitemporaleVersion)>();
        liste.AddRange((await db.Q<Personenname>().Include(n => n.ErfasstDurch).Include(n => n.ErsetztDurch).Where(n => n.PersonId == personId).ToListAsync(abbruch))
            .Select(n => ("Name", $"{n.Vorname} {n.Nachname}", (BitemporaleVersion)n)));
        liste.AddRange((await db.Q<Kontaktweg>().Include(n => n.ErfasstDurch).Include(n => n.ErsetztDurch).Where(n => n.PersonId == personId).ToListAsync(abbruch))
            .Select(n => ("Kontakt", $"{n.Art}: {n.Wert}", (BitemporaleVersion)n)));
        liste.AddRange((await db.Q<Zugehoerigkeit>().Include(n => n.ErfasstDurch).Include(n => n.ErsetztDurch).Where(n => n.PersonId == personId && n.SchuleId == ausfuehrung.Schule).ToListAsync(abbruch))
            .Select(n => ("Zugehörigkeit", $"{n.Art}{(n.Abgangsgrund is null ? "" : " – Abgang: " + n.Abgangsgrund)}", (BitemporaleVersion)n)));
        var klassen = await (from m in db.Q<Lerngruppenmitgliedschaft>().Include(n => n.ErfasstDurch).Include(n => n.ErsetztDurch)
                             join a in db.Q<Lerngruppenangaben>().Where(a => a.ErsetztDurchId == null) on m.LerngruppeId equals a.LerngruppeId
                             where m.PersonId == personId
                             select new { m, a.Name }).ToListAsync(abbruch);
        liste.AddRange(klassen.Select(k => ("Lerngruppe", k.Name, (BitemporaleVersion)k.m)));
        return liste.OrderBy(x => x.Item1).ThenBy(x => x.Item3.GueltigVon).ThenBy(x => x.Item3.ErfasstDurch.Zeitpunkt).ToList();
    }
}

/// <summary>Kölner Phonetik für die Dublettenprüfung „ähnlicher Name“ (FA-205).</summary>
public static class KoelnerPhonetik
{
    public static string Code(string wort)
    {
        var w = wort.ToUpperInvariant().Replace("Ä", "A", StringComparison.Ordinal).Replace("Ö", "O", StringComparison.Ordinal)
            .Replace("Ü", "U", StringComparison.Ordinal).Replace("ß", "S", StringComparison.Ordinal);
        w = new string(w.Where(char.IsLetter).ToArray());
        var sb = new StringBuilder();
        for (var i = 0; i < w.Length; i++)
        {
            var c = w[i];
            var vor = i > 0 ? w[i - 1] : '\0';
            var nach = i + 1 < w.Length ? w[i + 1] : '\0';
            var code = c switch
            {
                'A' or 'E' or 'I' or 'J' or 'O' or 'U' or 'Y' => "0",
                'H' => "",
                'B' => "1",
                'P' => nach == 'H' ? "3" : "1",
                'D' or 'T' => nach is 'C' or 'S' or 'Z' ? "8" : "2",
                'F' or 'V' or 'W' => "3",
                'G' or 'K' or 'Q' => "4",
                'C' => i == 0 ? (nach is 'A' or 'H' or 'K' or 'L' or 'O' or 'Q' or 'R' or 'U' or 'X' ? "4" : "8")
                    : vor is 'S' or 'Z' ? "8" : nach is 'A' or 'H' or 'K' or 'O' or 'Q' or 'U' or 'X' ? "4" : "8",
                'X' => vor is 'C' or 'K' or 'Q' ? "8" : "48",
                'L' => "5",
                'M' or 'N' => "6",
                'R' => "7",
                'S' or 'Z' => "8",
                _ => "",
            };
            sb.Append(code);
        }

        var roh = sb.ToString();
        var ohneDoppel = new StringBuilder();
        foreach (var c in roh)
        {
            if (ohneDoppel.Length == 0 || ohneDoppel[^1] != c)
            {
                ohneDoppel.Append(c);
            }
        }

        var ergebnis = ohneDoppel.ToString();
        return ergebnis.Length == 0 ? ergebnis : ergebnis[0] + ergebnis[1..].Replace("0", "", StringComparison.Ordinal);
    }
}
