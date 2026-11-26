using System.Diagnostics;
using SchulPerfekt.Application.Monitore;

namespace SchulPerfekt.Infrastructure.Monitore;

/// <summary>
/// Folienwandler mit LibreOffice (PPTX/ODP → PDF) und Poppler (PDF → PNG, 1920 Pixel breit). Beides muss auf dem Server installiert sein
/// (Docker-Image mit Build-Argument FOLIENWANDLER=1, siehe deploy/Dockerfile); sonst meldet der Wandler „nicht verfügbar“ und die Oberfläche
/// erklärt den Weg über exportierte Folienbilder. Läuft ohne Netz in einem eigenen Arbeitsordner, der danach gelöscht wird.
/// </summary>
public sealed class LibreOfficeFolienwandler : IFolienwandler
{
    private static readonly TimeSpan Zeitgrenze = TimeSpan.FromMinutes(3);
    private readonly string? soffice = Finden("soffice", "/usr/bin/soffice", "/usr/lib/libreoffice/program/soffice", @"C:\Program Files\LibreOffice\program\soffice.exe");
    private readonly string? pdftoppm = Finden("pdftoppm", "/usr/bin/pdftoppm");

    public bool Verfuegbar => pdftoppm is not null;

    public string Beschreibung => pdftoppm is null ? "nicht installiert (Folien als Bilder hochladen)"
        : soffice is null ? "PDF (Poppler); PPTX nur mit LibreOffice" : "PPTX, ODP und PDF (LibreOffice, Poppler)";

    private static string? Finden(string name, params string[] kandidaten)
    {
        foreach (var k in kandidaten.Where(File.Exists))
        {
            return k;
        }

        foreach (var ordner in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var datei in new[] { name, name + ".exe" })
            {
                var pfad = Path.Combine(ordner, datei);
                if (File.Exists(pfad))
                {
                    return pfad;
                }
            }
        }

        return null;
    }

    public async Task<IReadOnlyList<byte[]>> InBilderAsync(byte[] datei, string endung, CancellationToken abbruch)
    {
        if (pdftoppm is null)
        {
            throw new InvalidOperationException("Kein Folienwandler installiert.");
        }

        var ordner = Directory.CreateTempSubdirectory("schulperfekt-folien-").FullName;
        try
        {
            var quelle = Path.Combine(ordner, "praesentation" + endung);
            await File.WriteAllBytesAsync(quelle, datei, abbruch);
            var pdf = quelle;
            if (endung != ".pdf")
            {
                if (soffice is null)
                {
                    throw new Domain.Gemeinsam.FachlicherFehler("WANDLER_FEHLT", "Für PowerPoint-Dateien fehlt LibreOffice auf dem Server. Bitte als PDF oder als Folienbilder hochladen.");
                }

                // eigenes Profil im Arbeitsordner: kein Zugriff auf Einstellungen anderer Läufe, keine Makros
                await AusfuehrenAsync(soffice, ["--headless", "--norestore", $"-env:UserInstallation=file:///{ordner.Replace('\\', '/')}/profil", "--convert-to", "pdf",
                    "--outdir", ordner, quelle], abbruch);
                pdf = Path.Combine(ordner, "praesentation.pdf");
            }

            await AusfuehrenAsync(pdftoppm, ["-png", "-scale-to-x", "1920", "-scale-to-y", "-1", pdf, Path.Combine(ordner, "folie")], abbruch);
            return Directory.GetFiles(ordner, "folie*.png").OrderBy(f => f.Length).ThenBy(f => f, StringComparer.Ordinal)
                .Select(File.ReadAllBytes).ToList();
        }
        finally
        {
            try { Directory.Delete(ordner, true); } catch (IOException) { }
        }
    }

    private static async Task AusfuehrenAsync(string programm, string[] argumente, CancellationToken abbruch)
    {
        var start = new ProcessStartInfo(programm) { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false };
        foreach (var a in argumente)
        {
            start.ArgumentList.Add(a);
        }

        using var p = Process.Start(start) ?? throw new InvalidOperationException(programm + " startet nicht.");
        using var zeit = CancellationTokenSource.CreateLinkedTokenSource(abbruch);
        zeit.CancelAfter(Zeitgrenze);
        try
        {
            await p.WaitForExitAsync(zeit.Token);
        }
        catch (OperationCanceledException)
        {
            p.Kill(true);
            throw new Domain.Gemeinsam.FachlicherFehler("WANDLER_ZEIT", "Die Umwandlung hat zu lange gedauert. Bitte die Folien als Bilder hochladen.");
        }

        if (p.ExitCode != 0)
        {
            throw new Domain.Gemeinsam.FachlicherFehler("WANDLER_FEHLER", "Die Präsentation ließ sich nicht umwandeln. Bitte als PDF oder als Folienbilder hochladen.");
        }
    }
}
