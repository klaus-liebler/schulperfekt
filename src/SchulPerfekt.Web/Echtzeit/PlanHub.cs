using Microsoft.AspNetCore.SignalR;

namespace SchulPerfekt.Web.Echtzeit;

/// <summary>Echtzeit für Vertretungsplan, Tagesplan und Monitore (Querschnitt „Offline und Robustheit“). Clients treten der Gruppe ihrer Schule bei.</summary>
public sealed class PlanHub : Hub
{
    public Task SchuleBeobachten(Guid schuleId) => Groups.AddToGroupAsync(Context.ConnectionId, Gruppe(schuleId));

    public static string Gruppe(Guid schuleId) => $"schule-{schuleId:N}";
}

/// <summary>Meldet Planänderungen an alle Anzeigen der Schule (Blazor-Seiten abonnieren das Ereignis, Monitore und PWA über SignalR).</summary>
public sealed class Planmelder(IHubContext<PlanHub> hub)
{
    public event Action<Guid, DateOnly>? Geaendert;

    public async Task MeldenAsync(Guid schuleId, DateOnly tag)
    {
        Geaendert?.Invoke(schuleId, tag);
        await hub.Clients.Group(PlanHub.Gruppe(schuleId)).SendAsync("planGeaendert", tag.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
    }
}

/// <summary>Port der Anwendung (Vertretung freigegeben, Planänderung) auf den Echtzeit-Melder.</summary>
public sealed class PlanmelderPort(Planmelder melder) : Application.Vertretung.IPlanmelder
{
    public Task MeldenAsync(Guid schuleId, DateOnly tag) => melder.MeldenAsync(schuleId, tag);
}
