using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Mandanten;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Stundenplan;

namespace SchulPerfekt.Infrastructure.Startdaten;

/// <summary>
/// Zweite Demoschule für die gymnasiale Oberstufe (FA-308 ff.): fiktives „Städtisches Gymnasium Lindenbrück“ mit Kollegium, den
/// Jahrgangsstufen EF und Q1 (je eine Lerngruppe mit Stufenleitung und Beratungslehrkraft) und erfundenen Schülerinnen und Schülern ohne
/// Familien (Volljährigkeit und Familienmodell sind in der Grundschule gezeigt). Kurswahlen, Kurse und Wahlen entstehen danach über die echten
/// Dienste (Web/Startdaten). Kein Stundenplan der Sekundarstufe I.
/// </summary>
public sealed partial class Demoschule
{
    public async Task<Demoschuldaten> ErzeugenGymnasiumAsync(string name, string schulnummer, CancellationToken abbruch = default)
    {
        beginn = SchuljahrBeginn;
        v = new Vorgang { Art = "Startdaten (erfundene Demodaten, Gymnasium)", Zeitpunkt = zeit.GetUtcNow().AddDays(-120), Kanal = Kanal.Import, Regel = "Startdaten",
            Kontext = Ausfuehrungskontext.Echtbetrieb, Umkehrbarkeit = Umkehrbarkeit.NurKorrigierbar };
        var schule = new Schule { Schulnummer = schulnummer, Landesprofil = profil.Kuerzel, Schulform = "GY", Kontext = Ausfuehrungskontext.Echtbetrieb };
        schuleId = schule.Id;
        v.SchuleId = schule.Id;
        db.AddRange(schule, v);
        db.Add(Erf(new Schulangaben
        {
            SchuleId = schule.Id, Name = name, Strasse = "Schlossallee 3", Postleitzahl = "59999", Ort = "Lindenbrück", Telefon = "02999 4712-0",
            Mail = "sekretariat@gymnasium-lindenbrueck.example", Schulleitung = "Oberstudiendirektor Dr. Henrik Albrecht",
        }));
        var standort = new Standort { SchuleId = schule.Id, Name = "Schlossallee" };
        db.Add(standort);
        SchulregelnUndMerkmale();
        var schuljahr = new Schuljahr { SchuleId = schule.Id, Name = "2026/27", Beginn = beginn, Ende = new DateOnly(2027, 7, 31) };
        db.Add(schuljahr);
        db.Add(new Schuljahresabschnitt { SchuljahrId = schuljahr.Id, Name = "1. Halbjahr", Beginn = beginn, Ende = new DateOnly(2027, 1, 31) });
        db.Add(new Schuljahresabschnitt { SchuljahrId = schuljahr.Id, Name = "2. Halbjahr", Beginn = new DateOnly(2027, 2, 1), Ende = schuljahr.Ende });
        // Folgejahr für die Kurswahl der EF (Qualifikationsphase 2027/28)
        db.Add(new Schuljahr { SchuleId = schule.Id, Name = "2027/28", Beginn = new DateOnly(2027, 8, 1), Ende = new DateOnly(2028, 7, 31) });
        Kalender(schuljahr);
        db.Add(Erf(new Rasterzuordnung { SchuleId = schule.Id, ZeitrasterId = Zeitraster() }));
        foreach (var fach in profil.Faecher.Where(x => x.Kuerzel is not ("SU" or "FÖ")))
        {
            var fa = new Fach { SchuleId = schule.Id };
            db.Add(fa);
            db.Add(Erf(new Fachangaben { FachId = fa.Id, Kuerzel = fach.Kuerzel, Name = fach.Name, Landesschluessel = fach.Landesschluessel }));
            faecher[fach.Kuerzel] = fa.Id;
        }

        var leitung = Beschaeftigte("Henrik", "Albrecht", "ALH", Beschaeftigungsart.Lehrkraft, 25.5m, new DateOnly(1969, 3, 8), Geschlecht.Maennlich, "gy-schulleitung");
        Rolle(leitung, Domain.Identitaet.Rolle.Schulleitung);
        var kollegium = new (string V, string N, string K, Geschlecht G, string[] Faecher, string Schluessel)[]
        {
            ("Sabine", "Oberhaus", "OBE", Geschlecht.Weiblich, ["M", "PH"], "gy-stufe-q1"),
            ("Jan", "Kowalski", "KOW", Geschlecht.Maennlich, ["D", "GE"], "gy-stufe-ef"),
            ("Elif", "Arslan", "ARS", Geschlecht.Weiblich, ["E", "F"], "gy-beratung"),
            ("Thomas", "Reinhardt", "REI", Geschlecht.Maennlich, ["BI", "CH"], "gy-lehrkraft-rei"),
            ("Monika", "Lange", "LAN", Geschlecht.Weiblich, ["D", "KU"], "gy-lehrkraft-lan"),
            ("Stefan", "Graf", "GRF", Geschlecht.Maennlich, ["M", "IF"], "gy-lehrkraft-grf"),
            ("Lena", "Horst", "HOR", Geschlecht.Weiblich, ["E", "SW"], "gy-lehrkraft-hor"),
            ("Mehmet", "Yildiz", "YLD", Geschlecht.Maennlich, ["CH", "PH"], "gy-lehrkraft-yld"),
            ("Claudia", "Brandes", "BRD", Geschlecht.Weiblich, ["EK", "SP"], "gy-lehrkraft-brd"),
            ("Paul", "Winkler", "WIN", Geschlecht.Maennlich, ["MU", "PL"], "gy-lehrkraft-win"),
            ("Ute", "Seidel", "SEI", Geschlecht.Weiblich, ["ER", "PP", "PA"], "gy-lehrkraft-sei"),
            ("Andreas", "Klein", "KLE", Geschlecht.Maennlich, ["KR", "L"], "gy-lehrkraft-kle"),
            ("Nora", "Vogt", "VGT", Geschlecht.Weiblich, ["BI", "SP"], "gy-lehrkraft-vgt"),
            ("Felix", "Bauer", "BAU", Geschlecht.Maennlich, ["GE", "SW"], "gy-lehrkraft-bau"),
        };
        var personen2 = new Dictionary<string, Guid>();
        for (var i = 0; i < kollegium.Length; i++)
        {
            var k = kollegium[i];
            var p = Beschaeftigte(k.V, k.N, k.K, Beschaeftigungsart.Lehrkraft, i % 4 == 3 ? 19 : 25.5m, new DateOnly(1972 + i, 1 + i % 12, 3 + i), k.G, k.Schluessel);
            personen2[k.K] = p;
            foreach (var fach in k.Faecher)
            {
                db.Add(Erf(new Lehrbefaehigung { PersonId = p, FachId = faecher[fach], Art = Lehrbefaehigungsart.Fakultas }));
            }
        }

        db.Add(Erf(new Lehrbefaehigung { PersonId = leitung, FachId = faecher["M"], Art = Lehrbefaehigungsart.Fakultas }));
        Rolle(personen2["OBE"], Domain.Identitaet.Rolle.Koordination);
        var sekretariat = Beschaeftigte("Gabriele", "Funke", "FUN", Beschaeftigungsart.Verwaltung, 30, new DateOnly(1970, 4, 4), Geschlecht.Weiblich, "gy-sekretariat");
        Rolle(sekretariat, Domain.Identitaet.Rolle.Sekretariat);

        // Jahrgangsstufen als Lerngruppen mit Stufenleitung und Beratung
        foreach (var (stufe, jahrgang, leiter, anzahl) in new[] { ("EF", 11, "KOW", 48), ("Q1", 12, "OBE", 44) })
        {
            var lg = new Lerngruppe { SchuleId = schule.Id, SchuljahrId = schuljahr.Id, Art = Lerngruppenart.Klasse };
            db.Add(lg);
            db.Add(Erf(new Lerngruppenangaben { LerngruppeId = lg.Id, Name = stufe, Jahrgang = jahrgang, StandortId = standort.Id }));
            db.Add(Erf(new Klassenleitung { KlasseId = lg.Id, PersonId = personen2[leiter], Funktion = Klassenleitungsfunktion.Leitung }));
            db.Add(Erf(new Klassenleitung { KlasseId = lg.Id, PersonId = personen2["ARS"], Funktion = Klassenleitungsfunktion.Beratung }));
            klassen[stufe] = lg.Id;
            for (var i = 0; i < anzahl; i++)
            {
                var g = f.Random.Bool() ? Geschlecht.Weiblich : Geschlecht.Maennlich;
                var vorname = f.Name.FirstName(g == Geschlecht.Weiblich ? Bogus.DataSets.Name.Gender.Female : Bogus.DataSets.Name.Gender.Male);
                var nachname = f.Name.LastName();
                var geburt = new DateOnly(2026 - 5 - jahrgang, 1, 1).AddDays(f.Random.Int(-120, 300));
                var p = Person(vorname, nachname, geburt, g);
                db.Add(Erf(new Zugehoerigkeit { PersonId = p, SchuleId = schule.Id, Art = Zugehoerigkeitsart.Schueler }, beginn.AddYears(-(jahrgang - 5))));
                db.Add(Erf(new Lerngruppenmitgliedschaft { LerngruppeId = lg.Id, PersonId = p, Anlass = Mitgliedschaftsanlass.Versetzung }));
                if (i == 0)
                {
                    Konto(p, vorname, nachname, Kontoart.Schueler, $"gy-schueler-{stufe.ToLowerInvariant()}");
                    personen[$"gy-schueler-{stufe.ToLowerInvariant()}"] = p;
                }
            }
        }

        var planstand = new Planstand { SchuleId = schule.Id, SchuljahrId = schuljahr.Id, Nummer = 1, GueltigAb = beginn, Status = Planstatus.Freigegeben,
            Herkunft = Planherkunft.Startdaten, ErstelltDurchId = v.Id, FreigegebenDurchId = v.Id };
        db.Add(planstand);
        await db.SaveChangesAsync(abbruch);
        return new Demoschuldaten(schule.Id, schuljahr.Id, planstand.Id, konten, klassen, personen);
    }
}
