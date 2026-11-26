using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Betrieb;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Geraete;
using SchulPerfekt.Application.Identitaet;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Domain.Aufgaben;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Geraete;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Mandanten;
using SchulPerfekt.Infrastructure.Persistenz;
using SchulPerfekt.Infrastructure.Zustellung;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Betrieb (Fahrplan I6): Mandantentrennung in der Datenbank, Sicherungsstand, Mail über SMTP, Web-Push, Gerätezertifikat.</summary>
[Collection("Demoschule")]
public sealed class BetriebTests(Testumgebung umgebung)
{
    private PostgresDatenbank Ohne() => umgebung.Dienste.GetRequiredService<IDbContextFactory<PostgresDatenbank>>().CreateDbContext();

    [Fact]
    public async Task Mandantentrennung_zeigt_und_schreibt_nur_Zeilen_der_eigenen_Schule()
    {
        // zweite Schule mit einem Vorgang, angelegt ohne Ausführung (wie Startdaten)
        var fremd = new Schule { Schulnummer = "999999", Schulform = "GS" };
        var fremderVorgang = new Vorgang { Id = Ids.Neu(), SchuleId = fremd.Id, Art = "Test", Zeitpunkt = umgebung.Zeit.GetUtcNow(), Regel = "Test" };
        var systemvorgang = new Vorgang { Id = Ids.Neu(), Art = "Systemlauf", Zeitpunkt = umgebung.Zeit.GetUtcNow(), Regel = "Test" };
        await using (var db = Ohne())
        {
            db.Add(fremd);
            db.Add(fremderVorgang);
            db.Add(systemvorgang);
            await db.SaveChangesAsync();
        }

        await using (var s = umgebung.Als("sekretariat"))
        {
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            (await db.Q<Vorgang>().AnyAsync(v => v.Id == fremderVorgang.Id)).ShouldBeFalse("fremde Schule unsichtbar, auch ohne Filter im Code");
            (await db.Q<Vorgang>().AnyAsync(v => v.SchuleId == umgebung.Demo.SchuleId)).ShouldBeTrue();
            (await db.Q<Vorgang>().AnyAsync(v => v.Id == systemvorgang.Id)).ShouldBeTrue("schulunabhängige Zeilen bleiben sichtbar");

            db.Add(new Vorgang { Id = Ids.Neu(), SchuleId = fremd.Id, Art = "Übergriff", Zeitpunkt = umgebung.Zeit.GetUtcNow(), Regel = "Test" });
            var fehler = await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync());
            (fehler.InnerException as PostgresException)?.SqlState.ShouldBe("42501", "Row-Level Security lehnt das Schreiben für eine fremde Schule ab");
        }

        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            // ohne Schule (Systemlauf): alles sichtbar
            (await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Vorgang>().AnyAsync(v => v.Id == fremderVorgang.Id)).ShouldBeTrue();
        }

        Mandantentrennung.Tabellen.Select(t => t.Name).ShouldContain("Aufgabe");
        Mandantentrennung.Tabellen.Select(t => t.Name).ShouldContain("Zugehoerigkeit");
        Mandantentrennung.Tabellen.Select(t => t.Name).ShouldNotContain("Personenname", "Personen haben keine Schule (eine Person, mehrere Schulen)");
    }

    [Fact]
    public async Task Sicherungsstand_erklaert_Luecken_und_meldet_sie_der_Systemverwaltung()
    {
        await using var s = umgebung.Als("schulleitung");
        var sp = s.ServiceProvider;
        var dienst = ActivatorUtilities.CreateInstance<BetriebDienst>(sp, new BetriebOptionen(SicherungUeberwachen: true));
        var jetzt = umgebung.Zeit.GetUtcNow();

        // ohne Sicherung: erklärt, Aufgabe für die Systemverwaltung (einmal je Tag)
        var stand = await dienst.StandAsync();
        stand.Sicherungslage.Grundcode.ShouldBe("KEINE_SICHERUNG");
        stand.Kanaele.Single(k => k.Kanal == Ausgangskanal.Mail).Echt.ShouldBeFalse("im Test ist Mail ein Mock");
        (await dienst.SicherungPruefenAsync(umgebung.Demo.SchuleId)).ShouldBe(1);
        await sp.GetRequiredService<Datenbank>().SaveChangesAsync();
        (await dienst.SicherungPruefenAsync(umgebung.Demo.SchuleId)).ShouldBe(0, "Schlüssel je Tag verhindert Doppelanlage");
        (await sp.GetRequiredService<Datenbank>().Q<Aufgabe>().AnyAsync(a => a.Regel == "SicherungFehlt" && a.KorbRolle == Rolle.Systemverwaltung)).ShouldBeTrue();

        // Sicherung ohne Probe zählt nicht (NFA-12: nur geprüfte Sicherungen)
        var db = sp.GetRequiredService<Datenbank>();
        db.Add(new Sicherungslauf { Art = Sicherungsart.Sicherung, Beginn = jetzt.AddHours(-5), Ende = jetzt.AddHours(-5), Erfolgreich = true, Groesse = 1000, Hinweis = "a.dump" });
        await db.SaveChangesAsync();
        (await dienst.StandAsync()).Sicherungslage.Grundcode.ShouldBe("PROBE_FEHLT");
        db.Add(new Sicherungslauf { Art = Sicherungsart.Rueckprobe, Beginn = jetzt.AddHours(-5), Ende = jetzt.AddHours(-4), Erfolgreich = true, Groesse = 1000, Hinweis = "a.dump: 170 Tabellen" });
        await db.SaveChangesAsync();
        (await dienst.StandAsync()).Sicherungslage.Erlaubt.ShouldBeTrue();

        // Eltern sehen den Betriebsstand nicht
        await using var e = umgebung.Als(umgebung.Demo.Konten.Keys.First(k => k.StartsWith("eltern-", StringComparison.Ordinal)));
        (await Should.ThrowAsync<FachlicherFehler>(() => e.ServiceProvider.GetRequiredService<BetriebDienst>().StandAsync())).Grundcode.ShouldBe("KEIN_RECHT");
    }

    [Fact]
    public async Task Mail_geht_per_SMTP_an_die_Zustelladresse_und_der_Ausgang_kennt_nur_das_Pseudonym()
    {
        using var smtp = new SmtpAttrappe();
        var optionen = new Mailoptionen { Host = "127.0.0.1", Port = smtp.Port, Sicherheit = Mailsicherheit.Keine, Absender = "sekretariat@lindenhof.example" };
        var kanal = new MailZustellung(optionen, umgebung.Dienste.GetRequiredService<IServiceScopeFactory>(), umgebung.Zeit, NullLogger<MailZustellung>.Instance);
        Guid person;
        await using (var db = Ohne())
        {
            person = await db.Q<Domain.Personen.Kontaktweg>().Where(k => k.Art == Domain.Personen.Kontaktart.Mail && k.ErsetztDurchId == null).Select(k => k.PersonId).FirstAsync();
        }

        var eintrag = new Postausgangseintrag
        {
            SchuleId = umgebung.Demo.SchuleId, Kanal = Ausgangskanal.Mail, EmpfaengerPersonId = person, Adresse = Pseudonym.Person(person),
            Betreff = "Elternbrief", Inhalt = "Liebe Eltern,\nbitte beachten Sie …",
        };
        await kanal.SendenAsync(eintrag, TestContext.Current.CancellationToken);
        var mail = smtp.Empfangen.ShouldHaveSingleItem();
        mail.ShouldContain("RCPT TO:<");
        mail.ShouldContain(".example>");
        mail.ShouldContain("Subject: Elternbrief");
        mail.ShouldContain("Auto-Submitted: auto-generated");
        eintrag.Adresse.ShouldNotContain("@", Case.Sensitive, "der Postausgang kennt nur das Pseudonym");

        // Testsystem: Umleitung an eine Adresse, Empfänger nur als Pseudonym im Betreff
        optionen.Umleitung = "test@schule.example";
        await kanal.SendenAsync(eintrag, TestContext.Current.CancellationToken);
        smtp.Empfangen[1].ShouldContain("RCPT TO:<test@schule.example>");
        smtp.Empfangen[1].ShouldContain($"[Test, an {eintrag.Adresse}]");

        // ohne Mailadresse: Fehler (Ausgang wird „fehlgeschlagen“), nichts versendet
        await Should.ThrowAsync<InvalidOperationException>(() => kanal.SendenAsync(new Postausgangseintrag { EmpfaengerPersonId = Guid.NewGuid(), Adresse = "P-0" }, default));
        smtp.Empfangen.Count.ShouldBe(2);
    }

    [Fact]
    public void Web_Push_verschluesselt_nach_RFC_8291_und_signiert_nach_RFC_8292()
    {
        using var browser = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var q = browser.ExportParameters(false).Q;
        byte[] browserOeffentlich = [0x04, .. q.X!, .. q.Y!];
        var auth = RandomNumberGenerator.GetBytes(16);
        var nachricht = Encoding.UTF8.GetBytes("""{"titel":"Grundschule am Lindenhof","text":"Neue Mitteilung"}""");

        var verschluesselt = Webpush.Verschluesseln(nachricht, browserOeffentlich, auth);
        verschluesselt.Length.ShouldBe(86 + nachricht.Length + 1 + 16, "Kopf (Salz, Satzgröße, Schlüssel-Id) + Klartext + Trenner + Tag");
        Webpush.Entschluesseln(verschluesselt, browser, auth).ShouldBe(nachricht);
        Should.Throw<CryptographicException>(() => Webpush.Entschluesseln(verschluesselt, browser, RandomNumberGenerator.GetBytes(16)));

        using var vapid = new VapidSchluessel(ECDsa.Create(ECCurve.NamedCurves.nistP256));
        var token = vapid.Token(new Uri("https://push.example.org/abc/def"), "mailto:betrieb@schule.example", umgebung.Zeit.GetUtcNow());
        vapid.TokenPruefen(token).ShouldBeTrue();
        var inhalt = JsonDocument.Parse(PushDienst.Base64Url(token.Split('.')[1])!).RootElement;
        inhalt.GetProperty("aud").GetString().ShouldBe("https://push.example.org");
        vapid.Oeffentlich.Length.ShouldBe(65);
        PushDienst.Pruefen("http://unsicher.example/x", Webpush.B64(browserOeffentlich), Webpush.B64(auth)).Grundcode.ShouldBe("ENDPUNKT_UNGUELTIG");
        PushDienst.Pruefen("https://push.example.org/x", Webpush.B64(browserOeffentlich), Webpush.B64(auth)).Erlaubt.ShouldBeTrue();
    }

    [Fact]
    public async Task Push_an_alle_Abos_des_Empfaengers_abgelaufene_Abos_enden()
    {
        using var browser = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var q = browser.ExportParameters(false).Q;
        var p256 = Webpush.B64([0x04, .. q.X!, .. q.Y!]);
        var auth = RandomNumberGenerator.GetBytes(16);
        var kontoSchluessel = umgebung.Demo.Konten.Keys.First(k => k.StartsWith("eltern-", StringComparison.Ordinal));
        Guid person;
        await using (var s = umgebung.Als(kontoSchluessel))
        {
            var push = s.ServiceProvider.GetRequiredService<PushDienst>();
            await push.AbonnierenAsync("https://push.example.org/gut", p256, Webpush.B64(auth));
            await push.AbonnierenAsync("https://push.example.org/weg", p256, Webpush.B64(auth));
            await push.AbonnierenAsync("https://push.example.org/gut", p256, Webpush.B64(auth)); // doppelt: kein zweites Abo
            (await push.AnzahlAsync()).ShouldBe(2);
            person = s.ServiceProvider.GetRequiredService<Ausfuehrung>().Person;
        }

        var dienst = new PushDienstAttrappe(browser, auth);
        var kanal = new PushZustellung(new Pushoptionen { Kontakt = "mailto:betrieb@schule.example" }, new VapidSchluessel(ECDsa.Create(ECCurve.NamedCurves.nistP256)),
            new Fabrik(dienst), umgebung.Dienste.GetRequiredService<IServiceScopeFactory>(), umgebung.Zeit, NullLogger<PushZustellung>.Instance);
        await kanal.SendenAsync(new Postausgangseintrag { SchuleId = umgebung.Demo.SchuleId, EmpfaengerPersonId = person, Adresse = Pseudonym.Person(person), Betreff = "Krankmeldung Mia" },
            TestContext.Current.CancellationToken);

        dienst.Anfragen.Count.ShouldBe(2);
        dienst.Klartexte.ShouldAllBe(t => t.Contains("Lindenhof") && !t.Contains("Mia"), "auf dem Sperrbildschirm nur Schule und „Neue Mitteilung“");
        dienst.Anfragen.ShouldAllBe(a => a.StartsWith("vapid t=", StringComparison.Ordinal));
        await using var db = Ohne();
        var abos = await db.Q<Pushabonnement>().Where(a => a.Endpunkt.StartsWith("https://push.example.org/")).ToListAsync();
        abos.Single(a => a.Endpunkt.EndsWith("/weg", StringComparison.Ordinal)).Endegrund.ShouldBe("vom Push-Dienst nicht mehr gekannt");
        abos.Single(a => a.Endpunkt.EndsWith("/gut", StringComparison.Ordinal)).BeendetUm.ShouldBeNull();
    }

    [Fact]
    public async Task Geraet_meldet_sich_nur_mit_seinem_eigenen_Zertifikat_an()
    {
        var eigenes = RandomNumberGenerator.GetBytes(300);
        var g = new Geraet { SchuleId = umgebung.Demo.SchuleId, Bezeichnung = "Tablet 99", Zertifikat = eigenes, TokenPruefwert = Pruefwerte.Von(Encoding.UTF8.GetBytes("geheim")) };
        await using (var db = Ohne())
        {
            db.Add(g);
            await db.SaveChangesAsync();
        }

        var token = $"{g.Id:N}.geheim";
        await using var s = umgebung.Dienste.CreateAsyncScope();
        var dienst = s.ServiceProvider.GetRequiredService<GeraeteDienst>();
        (await dienst.AnmeldenAsync(token)).Id.ShouldBe(g.Id, "ohne Zertifikatpflicht reicht das Token (Übergang, Emulator ohne TLS)");
        (await dienst.AnmeldenAsync(token, eigenes)).Id.ShouldBe(g.Id);
        (await Should.ThrowAsync<FachlicherFehler>(() => dienst.AnmeldenAsync(token, RandomNumberGenerator.GetBytes(300)))).Grundcode.ShouldBe("ZERTIFIKAT_FREMD");

        var streng = ActivatorUtilities.CreateInstance<GeraeteDienst>(s.ServiceProvider, new GeraeteApp(ZertifikatPflicht: true));
        (await Should.ThrowAsync<FachlicherFehler>(() => streng.AnmeldenAsync(token))).Grundcode.ShouldBe("ZERTIFIKAT_FEHLT");
        (await streng.AnmeldenAsync(token, eigenes)).Id.ShouldBe(g.Id);

        // Vertrauensanker für nginx: CA jeder Schule als PEM, öffentlich und ohne Schlüssel
        var buendel = await dienst.CaBuendelAsync();
        buendel.ShouldStartWith("-----BEGIN CERTIFICATE-----");
        buendel.ShouldNotContain("PRIVATE KEY");
    }

    /// <summary>Minimaler SMTP-Server für den Test (ohne TLS): nimmt Mails an und merkt sich das Gespräch.</summary>
    private sealed class SmtpAttrappe : IDisposable
    {
        private readonly TcpListener horcher = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource ende = new();

        public SmtpAttrappe()
        {
            horcher.Start();
            _ = Task.Run(SchleifeAsync);
        }

        public int Port => ((IPEndPoint)horcher.LocalEndpoint).Port;

        public List<string> Empfangen { get; } = [];

        private async Task SchleifeAsync()
        {
            while (!ende.IsCancellationRequested)
            {
                using var c = await horcher.AcceptTcpClientAsync(ende.Token);
                await using var strom = c.GetStream();
                using var leser = new StreamReader(strom, Encoding.ASCII);
                await using var schreiber = new StreamWriter(strom, Encoding.ASCII) { NewLine = "\r\n", AutoFlush = true };
                var gespraech = new StringBuilder();
                await schreiber.WriteLineAsync("220 attrappe ESMTP");
                var daten = false;
                while (await leser.ReadLineAsync() is { } zeile)
                {
                    gespraech.AppendLine(zeile);
                    if (daten)
                    {
                        if (zeile == ".")
                        {
                            daten = false;
                            await schreiber.WriteLineAsync("250 angenommen");
                        }

                        continue;
                    }

                    var befehl = zeile.Split(' ')[0].ToUpperInvariant();
                    switch (befehl)
                    {
                        case "EHLO":
                            await schreiber.WriteLineAsync("250-attrappe");
                            await schreiber.WriteLineAsync("250 8BITMIME");
                            break;
                        case "DATA":
                            daten = true;
                            await schreiber.WriteLineAsync("354 weiter");
                            break;
                        case "QUIT":
                            await schreiber.WriteLineAsync("221 tschuess");
                            lock (Empfangen)
                            {
                                Empfangen.Add(gespraech.ToString());
                            }

                            goto fertig;
                        default:
                            await schreiber.WriteLineAsync("250 ok");
                            break;
                    }
                }

                fertig:;
            }
        }

        public void Dispose()
        {
            ende.Cancel();
            horcher.Stop();
        }
    }

    /// <summary>Push-Dienst des Browsers als Attrappe: „/weg“ ist abgelaufen (410), sonst 201; entschlüsselt mit dem Browserschlüssel.</summary>
    private sealed class PushDienstAttrappe(ECDiffieHellman browser, byte[] auth) : HttpMessageHandler
    {
        public List<string> Anfragen { get; } = [];

        public List<string> Klartexte { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken abbruch)
        {
            Anfragen.Add(anfrage.Headers.GetValues("Authorization").Single());
            anfrage.Content!.Headers.ContentEncoding.ShouldContain("aes128gcm");
            Klartexte.Add(Encoding.UTF8.GetString(Webpush.Entschluesseln(await anfrage.Content.ReadAsByteArrayAsync(abbruch), browser, auth)));
            return new HttpResponseMessage(anfrage.RequestUri!.AbsolutePath.EndsWith("/weg", StringComparison.Ordinal) ? HttpStatusCode.Gone : HttpStatusCode.Created);
        }
    }

    private sealed class Fabrik(HttpMessageHandler h) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(h, false);
    }
}
