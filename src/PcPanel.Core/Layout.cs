namespace PcPanel.Core;

/// <summary>Rules that decide what stands where in the panel.</summary>
public static class Layout
{
    /// <summary>Largest number of seconds a small graph in a drive row shows.</summary>
    public const int SmallGraph = 24;

    /// <summary>
    /// The shown sections from top to bottom. Processor and graphics share one row at the place of the first of them.
    /// Details is no card: it has its own row at the bottom.
    /// </summary>
    public static IReadOnlyList<string[]> Cards(IEnumerable<string> order, Func<string, bool> shows)
    {
        var rows = new List<string[]>();
        string[] all = [.. order.Where(id => id != "more" && shows(id))];
        bool pair = all.Contains("cpu") && all.Contains("gpu"), placed = false;
        foreach (string id in all)
        {
            if (!pair || id is not ("cpu" or "gpu")) { rows.Add([id]); continue; }
            if (!placed) rows.Add([.. all.Where(s => s is "cpu" or "gpu")]);
            placed = true;
        }
        return rows;
    }

    /// <summary>Three programs are named under the memory bar, two when the names are long.</summary>
    public static int NamedPrograms(IEnumerable<string> names)
    {
        string[] first = [.. names.Take(3)];
        return first.Length == 3 && first.Sum(n => n.Length) > 34 ? 2 : first.Length;
    }

    /// <summary>From three cities on, only the open one has its full name.</summary>
    public static string CityLabel(City city, bool open, int cities) => cities > 2 && !open && city.Short.Length > 0 ? city.Short : city.Name;

    /// <summary>First second of the graph with the color of the warning. Without a warning: after the end.</summary>
    public static int WarnFrom(TimeSpan? lasting) => lasting is TimeSpan t ? Math.Clamp(History.Length - 1 - (int)Math.Round(t.TotalSeconds), 0, History.Length - 1) : History.Length;

    /// <summary>How long a warning lasts, in steps that do not change every second.</summary>
    public static (int Hours, int Minutes, int Seconds) Lasting(TimeSpan t)
    {
        if (t.TotalSeconds < 60) return (0, 0, t.TotalSeconds < 10 ? 5 : (int)t.TotalSeconds / 10 * 10);
        return ((int)t.TotalHours, t.Minutes, 0);
    }
}
