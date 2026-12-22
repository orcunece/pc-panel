using System.Net.Http;
using PcPanel.Core;

namespace PcPanel.Desktop;

/// <summary>Asks once a day for the newest version. Only the page of the releases is opened; nothing about this PC is sent.</summary>
public sealed class UpdateService(string current) : IDisposable
{
    private readonly HttpClient http = new(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(20), DefaultRequestHeaders = { { "User-Agent", "PcPanel" } } };
    // Not in the first minute after the start: the network may not be ready.
    private DateTimeOffset next = DateTimeOffset.UtcNow + TimeSpan.FromMinutes(1);
    private bool busy;

    /// <summary>The newer version, such as 0.7.0, or null. Pictures set it.</summary>
    public string? Newer { get; set; }

    public event Action? Changed;

    /// <summary>Called every second by the panel.</summary>
    public void Tick(bool wanted)
    {
        if (!wanted) { if (Newer is not null) { Newer = null; Changed?.Invoke(); } next = DateTimeOffset.UtcNow; return; }
        if (!busy && DateTimeOffset.UtcNow >= next) _ = Look();
    }

    // Runs on the window thread except for the wait itself.
    private async Task Look()
    {
        busy = true;
        TimeSpan again = TimeSpan.FromHours(24);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, Updates.PageUrl);
            using HttpResponseMessage answer = await http.SendAsync(request);
            string? found = Updates.Newer(answer.Headers.Location, current);
            if (found != Newer) { Newer = found; Changed?.Invoke(); }
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { again = TimeSpan.FromHours(1); }
        finally { busy = false; next = DateTimeOffset.UtcNow + again; }
    }

    public void Dispose() => http.Dispose();
}
