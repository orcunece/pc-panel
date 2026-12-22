using System.Globalization;
using Microsoft.Win32;
using PcPanel.Core;

namespace PcPanel.Desktop;

/// <summary>Reads the values AIDA64 shares in the Registry (Preferences, External Applications).</summary>
public sealed class AidaFeed
{
    private const string Path = @"Software\FinalWire\AIDA64\SensorValues";
    private readonly Freshness freshness = new(Freshness.AidaLimit);
    private readonly Dictionary<string, Sensor> values = [];
    private string? lastBeat;

    public FeedState State => freshness.State;

    /// <summary>Everything AIDA64 shares now, by id; empty while the feed is not live.</summary>
    public IReadOnlyDictionary<string, Sensor> Values => values;

    /// <param name="wanted">False: AIDA64 is turned off in the settings.</param>
    public FeedState Refresh(TimeSpan now, bool wanted = true)
    {
        using RegistryKey? key = !wanted ? null : Registry.CurrentUser.OpenSubKey(Path);
        string? beat = key?.GetValue("Value.STIME") as string;
        FeedState state = freshness.Update(beat, now);
        if (key is null || state != FeedState.Live) { values.Clear(); lastBeat = null; return state; }
        if (beat == lastBeat) return state;
        lastBeat = beat;
        values.Clear();
        foreach (string name in key.GetValueNames())
            if (name.StartsWith("Value.", StringComparison.Ordinal) && key.GetValue(name) is string value)
                values[name[6..]] = new Sensor(key.GetValue("Label." + name[6..]) as string ?? "", value);
        return state;
    }

    public string? this[string? id] => id is not null && values.TryGetValue(id, out Sensor s) ? s.Value : null;

    public double? Number(string? id) => Parse(this[id]);

    public static double? Parse(string? text) =>
        double.TryParse(text?.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : null;
}
