namespace PcPanel.Core;

/// <summary>Auto: as large as the screen allows. Large: gets smaller only after all others. Small: always.</summary>
public enum CardSize { Auto, Large, Small }

/// <summary>
/// Makes the panel fit a low screen: no card goes away, cards get smaller. A part is something a card can do without, such as
/// "forecast"; the panel leaves out the parts this class returns.
/// </summary>
public static class CardSizes
{
    /// <summary>
    /// Room for a warning in units of the design: its two lines and the gap under it. It is always kept, so nothing changes its
    /// size when a warning comes. A headline that needs a second line is rare; then the panel says that there is more below.
    /// </summary>
    public static double Warning(int spacing) => 59 + spacing;

    /// <summary>What goes first. Each step is tried as a whole.</summary>
    private static readonly string[][] Steps =
    [
        ["cpulist", "gpulist", "memlist"], ["power"], ["battery"], ["drives"], ["forecast"], ["net"], ["mem"], ["head"], ["weather"], ["cpugraph", "gpugraph"],
    ];

    /// <summary>What a card leaves out when it is small, by section.</summary>
    private static readonly Dictionary<string, string[]> Small = new()
    {
        ["head"] = ["head"], ["weather"] = ["forecast", "weather"], ["cpu"] = ["cpulist"], ["gpu"] = ["gpulist"], ["mem"] = ["memlist", "mem"], ["battery"] = ["battery"], ["power"] = ["power"], ["net"] = ["net"], ["disk"] = ["drives"],
    };

    /// <summary>Sections with a size.</summary>
    public static IReadOnlyCollection<string> Sections => Small.Keys;

    private static string SectionOf(string part) => part switch { "cpugraph" => "cpu", "gpugraph" => "gpu", _ => Small.First(s => s.Value.Contains(part)).Key };

    /// <param name="shrink">False: only cards the person made small are small; the rest scrolls.</param>
    /// <param name="fits">Whether the panel without these parts fits, with room for a warning.</param>
    public static IReadOnlySet<string> Fit(Func<string, CardSize> size, bool shrink, Func<IReadOnlySet<string>, bool> fits)
    {
        var without = new HashSet<string>(Small.Where(s => size(s.Key) == CardSize.Small).SelectMany(s => s.Value));
        if (!shrink || fits(without)) return without;
        var taken = new Stack<string[]>();
        // Two rounds: the large ones only when the others were not enough.
        foreach (bool large in (bool[])[false, true])
            foreach (string[] step in Steps)
            {
                string[] parts = [.. step.Where(p => size(SectionOf(p)) == CardSize.Large == large && !without.Contains(p))];
                if (parts.Length == 0) continue;
                without.UnionWith(parts);
                taken.Push(parts);
                if (fits(without)) return Back(without, taken, fits);
            }
        return without;
    }

    /// <summary>The last step can leave room for an earlier one: what is worth most comes back first.</summary>
    private static HashSet<string> Back(HashSet<string> without, Stack<string[]> taken, Func<IReadOnlySet<string>, bool> fits)
    {
        taken.Pop();
        foreach (string[] parts in taken)
        {
            // A card in one row has no place for more, and a list without the graph above it would look lost.
            if (parts.Any(p => p switch { "forecast" => without.Contains("weather"), "memlist" => without.Contains("mem"), "cpulist" => without.Contains("cpugraph"), "gpulist" => without.Contains("gpugraph"), _ => false })) continue;
            without.ExceptWith(parts);
            if (!fits(without)) without.UnionWith(parts);
        }
        return without;
    }
}
