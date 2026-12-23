using System.Net.Http;
using PcPanel.Core;

namespace PcPanel.Desktop;

/// <summary>Fetches the weather every 30 minutes per city and keeps the last good report.</summary>
public sealed class WeatherService : IDisposable
{
    /// <param name="Tried">Last try, successful or not.</param>
    public sealed record State(WeatherReport? Report, bool Failed, DateTimeOffset? Tried = null);

    private sealed class Entry { public WeatherReport? Report; public bool Failed, Busy; public DateTimeOffset NextTry; public DateTimeOffset? Tried; }

    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 1 << 20 };
    private readonly Dictionary<string, Entry> entries = [];

    public event Action? Changed;

    private static string Key(City c) => FormattableString.Invariant($"{c.Latitude:0.###},{c.Longitude:0.###}");

    public State Get(City city)
    {
        if (!entries.TryGetValue(Key(city), out Entry? e)) entries[Key(city)] = e = new Entry();
        if (!e.Busy && DateTimeOffset.UtcNow >= e.NextTry) _ = Fetch(city, e);
        return new State(e.Report, e.Failed, e.Tried);
    }

    public void RefreshAll()
    {
        foreach (Entry e in entries.Values) e.NextTry = default;
    }

    // Runs on the window thread except for the wait itself.
    private async Task Fetch(City city, Entry e)
    {
        e.Busy = true;
        try
        {
            string json = await http.GetStringAsync(OpenMeteo.ForecastUrl(city));
            WeatherReport? report = OpenMeteo.ParseForecast(json, DateTimeOffset.Now);
            e.Failed = report is null;
            if (report is not null) e.Report = report;
        }
        catch (Exception x) when (x is HttpRequestException or TaskCanceledException) { e.Failed = true; }
        finally
        {
            e.Busy = false;
            e.Tried = DateTimeOffset.Now;
            e.NextTry = DateTimeOffset.UtcNow + (e.Failed ? TimeSpan.FromMinutes(5) : TimeSpan.FromMinutes(30));
        }
        Changed?.Invoke();
    }

    public async Task<IReadOnlyList<(City City, string Place)>?> Search(string name, string language, CancellationToken stop)
    {
        try { return OpenMeteo.ParseSearch(await http.GetStringAsync(OpenMeteo.SearchUrl(name, language), stop)); }
        catch (Exception x) when (x is HttpRequestException or TaskCanceledException) { return null; }
    }

    public void Dispose() => http.Dispose();
}
