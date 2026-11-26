using System.Reflection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Architekturtests (architektur.md „Tests“): Zeitlichkeit je Tabelle, Fremdschlüssel, Schichten, keine Listen in Spalten.</summary>
public sealed class ArchitekturTests
{
    private static readonly Assembly Fachmodell = typeof(Vorgang).Assembly;

    [Fact]
    public void Jede_Entitaet_weist_genau_eine_Zeitlichkeit_aus()
    {
        var ohne = Fachmodell.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, IsPublic: true } && t.GetProperty("Id") is not null && t.GetCustomAttribute<ZeitlichkeitAttribute>() is null)
            .Select(t => t.FullName).ToList();
        ohne.ShouldBeEmpty();
    }

    [Fact]
    public void Bitemporale_Tabellen_erben_von_BitemporaleVersion_und_nennen_ihren_Gegenstand()
    {
        foreach (var t in Datenbank.Entitaetstypen)
        {
            var art = t.GetCustomAttribute<ZeitlichkeitAttribute>()!;
            (art.Art == Zeitlichkeitsart.Bitemporal).ShouldBe(typeof(BitemporaleVersion).IsAssignableFrom(t), t.Name);
            if (art.Art == Zeitlichkeitsart.Bitemporal)
            {
                art.Schluessel.ShouldNotBeEmpty($"{t.Name}: Schlüssel für die Ausschlussbedingung fehlt");
                foreach (var s in art.Schluessel)
                {
                    t.GetProperty(s).ShouldNotBeNull($"{t.Name}.{s}");
                }
            }
        }
    }

    [Fact]
    public void Jede_Id_Spalte_hat_einen_Fremdschluessel_oder_ist_bewusst_polymorph()
    {
        var offen = Datenbank.Entitaetstypen
            .SelectMany(t => t.GetProperties().Where(p => p.CanWrite && (p.PropertyType == typeof(Guid) || p.PropertyType == typeof(Guid?))
                                                          && p.Name.EndsWith("Id", StringComparison.Ordinal) && p.Name != "Id"
                                                          && p.Name is not ("ErfasstDurchId" or "ErsetztDurchId"))
                .Where(p => Fremdschluessel.Ziel(t, p.Name) is null && !Fremdschluessel.Polymorph.Contains(p.Name))
                .Select(p => $"{t.Name}.{p.Name}"))
            .ToList();
        offen.ShouldBeEmpty();
    }

    [Fact]
    public void Keine_Listen_oder_JSON_in_Spalten()
    {
        var listen = Datenbank.Entitaetstypen
            .SelectMany(t => t.GetProperties().Where(p => p.CanWrite && p.PropertyType != typeof(string) && p.PropertyType != typeof(byte[])
                                                          && typeof(System.Collections.IEnumerable).IsAssignableFrom(p.PropertyType))
                .Select(p => $"{t.Name}.{p.Name}"))
            .ToList();
        listen.ShouldBeEmpty();
    }

    [Fact]
    public void Fachmodell_haengt_von_nichts_ab()
    {
        Fachmodell.GetReferencedAssemblies().Select(a => a.Name)
            .Where(n => n!.StartsWith("SchulPerfekt", StringComparison.Ordinal) || n.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal))
            .ShouldBeEmpty();
    }
}
