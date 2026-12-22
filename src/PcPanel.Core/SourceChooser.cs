namespace PcPanel.Core;

/// <summary>
/// Keeps one source per value. Two programs never read exactly the same number, so jumping between
/// them would look like a change: another source takes over only after 16 s.
/// </summary>
public sealed class SourceChooser
{
    private sealed class Entry { public string Source = ""; public TimeSpan Seen; public TimeSpan? BetterSince; }

    public static readonly TimeSpan Hold = TimeSpan.FromSeconds(16);
    private readonly Dictionary<string, Entry> entries = [];

    /// <summary>Told when a value gets another source: value, old source, new source.</summary>
    public Action<string, string?, string>? Changed { get; set; }

    public string? SourceOf(string value) => entries.GetValueOrDefault(value)?.Source;

    /// <param name="candidates">All sources of this value, the best first. A program that is closed is left out: waiting for it makes no sense.</param>
    public double? Pick(string value, TimeSpan now, params (string Source, double? Value)[] candidates)
    {
        int first = Array.FindIndex(candidates, c => c.Value is not null);
        if (!entries.TryGetValue(value, out Entry? e) || !candidates.Any(c => c.Source == e.Source))
            return first < 0 ? null : Take(candidates[first]);
        int current = Array.FindIndex(candidates, c => c.Source == e.Source);
        if (candidates[current].Value is double v)
        {
            e.Seen = now;
            e.BetterSince = first < current ? e.BetterSince ?? now : null;
            return e.BetterSince is TimeSpan since && now - since >= Hold ? Take(candidates[first]) : v;
        }
        return first < 0 || now - e.Seen < Hold ? null : Take(candidates[first]);

        double? Take((string Source, double? Value) c)
        {
            string? before = SourceOf(value);
            entries[value] = new Entry { Source = c.Source, Seen = now };
            if (before != c.Source) Changed?.Invoke(value, before, c.Source);
            return c.Value;
        }
    }
}
