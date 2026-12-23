using System.Net.Http;
using PcPanel.Core;

namespace PcPanel.Desktop;

public enum UpdateState { NotAsked, Asking, Current, Newer, NothingToSee, NoAnswer }

/// <summary>Asks once a day for the newest version. Only the page of the releases is opened; nothing about this PC is sent.</summary>
public sealed class UpdateService(string current) : IDisposable
{
    private readonly HttpClient http = new(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(20), DefaultRequestHeaders = { { "User-Agent", "PcPanel" } } };
    // Not in the first minute after the start: the network may not be ready.
    private DateTimeOffset next = DateTimeOffset.UtcNow + TimeSpan.FromMinutes(1);
    private bool tell = true;

    /// <summary>The newer version that was found, such as 0.7.0, or null. Pictures set it.</summary>
    public string? Found { get; set; }
    /// <summary>The same for the panel and its menus: null when the person does not want to be told.</summary>
    public string? Newer => tell ? Found : null;
    public UpdateState State { get; set; }
    /// <summary>Time of the last answer, or of the last try without one.</summary>
    public DateTime Asked { get; set; }

    public event Action? Changed;

    /// <summary>Called every second by the panel.</summary>
    public void Tick(bool wanted)
    {
        if (wanted != tell) { tell = wanted; if (Found is not null) Changed?.Invoke(); }
        if (!wanted) next = DateTimeOffset.UtcNow;
        else if (DateTimeOffset.UtcNow >= next) _ = Look();
    }

    /// <summary>Asks now. Runs on the window thread except for the wait itself.</summary>
    public async Task Look()
    {
        if (State == UpdateState.Asking) return;
        State = UpdateState.Asking;
        Changed?.Invoke();
        TimeSpan again = TimeSpan.FromHours(24);
        UpdateState result = UpdateState.NoAnswer;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, Updates.PageUrl);
            using HttpResponseMessage answer = await http.SendAsync(request);
            Found = Updates.Newer(answer.Headers.Location, current);
            // GitHub answers 404 for a private repository too, so this does not say that there is no release.
            result = Found is not null ? UpdateState.Newer : Updates.Latest(answer.Headers.Location) is not null ? UpdateState.Current : answer.IsSuccessStatusCode || (int)answer.StatusCode is 404 or (>= 300 and < 400) ? UpdateState.NothingToSee : UpdateState.NoAnswer;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { again = TimeSpan.FromHours(1); }
        finally
        {
            (State, Asked, next) = (result, DateTime.Now, DateTimeOffset.UtcNow + again);
            Changed?.Invoke();
        }
    }

    public void Dispose() => http.Dispose();
}
