namespace PcPanel.Core;

/// <summary>The small values under the graph of the processor and the graphics: which ones, and in which order.</summary>
public static class CardValues
{
    public static readonly string[] Cpu = ["cpuclock", "cpufan", "cpupower", "busiest", "cpumax", "vcore", "board"];
    /// <summary>The video memory is a bar on a large card and one of the values on a small one.</summary>
    public static readonly string[] Gpu = ["gpufan", Memory, "gpuclock", "gpusoc", "gpupw", "gpumax", "gpumclk", "gpuvolt", "gpuvideo"];
    public const string Memory = "vram";
    /// <summary>Two lines on a large card, one on a small one.</summary>
    public const int Most = 4, MostSmall = 2;

    /// <summary>In Details until the person puts them on the card.</summary>
    private static readonly HashSet<string> Extra = ["busiest", "cpumax", "vcore", "board", "gpumax", "gpumclk", "gpuvolt", "gpuvideo"];
    /// <summary>Read only while someone can see them: they cost something.</summary>
    private static readonly string[] Costly = ["busiest", "gpumclk", "gpuvolt", "gpuvideo"];

    public static List<string> Order(Settings s, string section) => section == "cpu" ? s.CpuOrder : s.GpuOrder;

    /// <param name="powerCard">The power has a card of its own. Then it stands here only when the person asked for it.</param>
    public static bool On(Settings s, string id, bool powerCard) =>
        Extra.Contains(id) ? s.OnCard.Contains(id) : id is "cpupower" or "gpupw" ? s.OnCard.Contains(id) || (s.Shows(id) && !powerCard) : s.Shows(id);

    public static void Set(Settings s, string id, bool on)
    {
        // A value that also is a row of Details has its own switch there: that one stays as it is.
        if (!Extra.Contains(id)) { if (on) s.Hidden.Remove(id); else s.Hidden.Add(id); }
        if (on && (Extra.Contains(id) || id is "cpupower" or "gpupw")) s.OnCard.Add(id); else s.OnCard.Remove(id);
    }

    /// <summary>What stands on the card now, in order. A large card has the video memory besides its four values.</summary>
    /// <param name="has">Whether this PC has the value.</param>
    public static IReadOnlyList<string> Shown(Settings s, string section, Func<string, bool> has, bool powerCard, bool small)
    {
        string[] all = [.. Order(s, section).Where(id => has(id) && On(s, id, powerCard))];
        if (small) return [.. all.Take(MostSmall)];
        HashSet<string> first = [.. all.Where(id => id != Memory).Take(Most)];
        return [.. all.Where(id => id == Memory || first.Contains(id))];
    }

    /// <summary>A value is on a card that has to be asked for.</summary>
    public static bool NeedsMore(Settings s) => Costly.Any(id => s.OnCard.Contains(id) && s.Shows(id is "busiest" ? "cpu" : "gpu"));

    /// <summary>The row of Details with the same value.</summary>
    public static string RowOf(string id) => id == "gpusoc" ? "gpu2" : id;
}
