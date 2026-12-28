using System.Text.Json;

namespace PcPanel.Core;

/// <summary>Integrated: inside the processor, its power is part of the chip. Separate: a card with its own power.</summary>
public enum GpuKind { Unknown, Integrated, Separate }

/// <summary>
/// Power in watts, split into parts that add up to the total. Rest is calculated, not measured:
/// memory controller and other parts of the chip. Null: not known in this second.
/// </summary>
public sealed record PowerParts(double? Total = null, double? Chip = null, double? Cores = null, double? Gpu = null, double? Rest = null)
{
    /// <summary>The parts are read a moment apart, so a small negative rest is only noise.</summary>
    private const double Noise = 2;

    /// <param name="measured">The card gave its power before: without it the total would look too low.</param>
    public static PowerParts From(double? chip, double? cores, double? gpu, GpuKind kind, bool measured = false)
    {
        double? own = kind == GpuKind.Separate ? gpu : null;
        double? total = kind == GpuKind.Separate && gpu is null && measured ? null : chip is null ? own : chip + (own ?? 0);
        // A rest that may hold the graphics too would mislead: then only the whole chip is shown.
        if (chip is not double all || cores is not double c || kind == GpuKind.Unknown || (kind == GpuKind.Integrated && gpu is null)) return new PowerParts(total, chip, null, own);
        double rest = all - c - (kind == GpuKind.Integrated ? gpu!.Value : 0);
        return rest < -Noise ? new PowerParts(total, chip, null, own) : new PowerParts(total, chip, c, gpu, Math.Max(0, rest));
    }
}

/// <summary>Reads the names Windows gives its energy counters: "RAPL_Package0_PKG", "RAPL_Package0_Core3_CORE".</summary>
public static class EnergyMeter
{
    /// <param name="milliwatts">All instances of the counter "Energy Meter, Power".</param>
    public static (double? Chip, double? Cores, double? Graphics) Read(IEnumerable<(string Name, double Value)> milliwatts)
    {
        double? chip = null, cores = null, plane = null, graphics = null;
        foreach ((string name, double value) in milliwatts)
        {
            if (!name.StartsWith("RAPL_", StringComparison.OrdinalIgnoreCase) || value < 0) continue;
            double watts = value / 1000;
            switch (name[(name.LastIndexOf('_') + 1)..].ToUpperInvariant())
            {
                case "PKG": chip = (chip ?? 0) + watts; break;
                case "CORE": cores = (cores ?? 0) + watts; break;
                // Intel names: all cores together, and the graphics inside the processor.
                case "PP0": plane = (plane ?? 0) + watts; break;
                case "PP1": graphics = (graphics ?? 0) + watts; break;
            }
        }
        // A counter that exists but never counts is no value.
        return (chip > 0 ? chip : null, cores > 0 ? cores : plane > 0 ? plane : null, graphics);
    }
}

/// <summary>What was counted on a day that is over.</summary>
public sealed record EnergyPast(string Day, double WattHours, double Seconds);

/// <summary>Energy of today, added up from the measured watts, and of the days before. Sleep and gaps count as nothing.</summary>
public sealed class EnergyDay
{
    private static readonly TimeSpan LongestGap = TimeSpan.FromSeconds(15);
    /// <summary>Counted by entries, not by dates: a clock that is wrong for a while must not cost the week.</summary>
    private const int MostPast = 14;
    private TimeSpan? last;

    public string Day { get; set; } = "";
    public double WattHours { get; set; }
    public double Seconds { get; set; }
    public List<EnergyPast> Past { get; set; } = [];

    private static string Name(DateOnly day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Seven days, today is the last. Null: nothing was measured on that day.</summary>
    public IReadOnlyList<(DateOnly Day, double? KilowattHours, double Seconds)> Week(DateOnly today) =>
        [.. Enumerable.Range(-6, 7).Select(i =>
        {
            string name = Name(today.AddDays(i));
            EnergyPast? found = name == Day ? new(Day, WattHours, Seconds) : Past.FirstOrDefault(p => p.Day == name);
            return (today.AddDays(i), found is { Seconds: > 0 } ? found.WattHours / 1000 : (double?)null, found?.Seconds ?? 0);
        })];

    private void Turn(string day)
    {
        if (Seconds > 0) Past.Add(new(Day, WattHours, Seconds));
        // The clock was set back: that day goes on.
        EnergyPast? again = Past.FirstOrDefault(p => p.Day == day);
        Past.RemoveAll(p => p.Day == day);
        if (Past.Count > MostPast) Past.RemoveRange(0, Past.Count - MostPast);
        (Day, WattHours, Seconds) = (day, again?.WattHours ?? 0, again?.Seconds ?? 0);
    }

    /// <param name="now">When the watts were measured: the same reading twice adds nothing.</param>
    public void Add(DateOnly today, double? watts, TimeSpan now)
    {
        string day = Name(today);
        if (day != Day) Turn(day);
        if (watts is double w && last is TimeSpan before && now > before && now - before <= LongestGap)
        {
            double seconds = (now - before).TotalSeconds;
            WattHours += w * seconds / 3600;
            Seconds += seconds;
        }
        last = watts is null ? null : now;
    }

    public string ToJson() => JsonSerializer.Serialize(this);

    public static EnergyDay FromJson(string? json)
    {
        try
        {
            EnergyDay? d = string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<EnergyDay>(json);
            if (d is null) return new EnergyDay();
            d.Past = [.. (d.Past ?? []).Where(p => p is { Day.Length: 10, WattHours: >= 0, Seconds: > 0 } && double.IsFinite(p.WattHours)).DistinctBy(p => p.Day).TakeLast(MostPast)];
            if (d.Day is null || !(d.WattHours >= 0 && d.Seconds >= 0)) (d.Day, d.WattHours, d.Seconds) = ("", 0, 0);
            return d;
        }
        catch (JsonException) { return new EnergyDay(); }
    }
}

public static class GraphicsPicker
{
    /// <summary>
    /// The sensor library looks for graphics of Intel, also separate cards, only while its processor part is on.
    /// It costs a moment at the start, so it is turned on only where Windows sees such a card.
    /// </summary>
    /// <param name="makers">PCI numbers of the makers of all cards.</param>
    public static bool NeedsProcessor(IEnumerable<uint> makers) => makers.Contains(0x8086u);

    /// <summary>Two cards of the same model get a number.</summary>
    public static string[] Names(IEnumerable<string> names)
    {
        var list = new List<string>();
        foreach (string name in names)
        {
            string own = name;
            for (int n = 2; list.Contains(own); n++) own = $"{name} ({n})";
            list.Add(own);
        }
        return [.. list];
    }

    /// <summary>The card gives 0 MHz because it rests. With load, or for its voltage alone, a 0 only means that it does not tell.</summary>
    public static bool Rests(double? megahertz, double? load) => megahertz == 0 && !(load >= 5);

    /// <summary>
    /// The card to read now on a laptop that has graphics inside the processor and a separate card, when the person chose none:
    /// the one that works. Null: not such a PC, or Windows does not tell; then the plug decides, see the next method.
    /// </summary>
    /// <param name="works">Whether the separate card works, see <see cref="CardAtWork"/>.</param>
    public static int? AtWork(IReadOnlyList<(string Name, GpuKind Kind)> cards, string chosen, bool? works)
    {
        if (chosen.Length > 0 || works is not bool separate) return null;
        GpuKind wanted = separate ? GpuKind.Separate : GpuKind.Integrated;
        return HasBoth(cards.Select(c => c.Kind)) ? Enumerable.Range(0, cards.Count).First(i => cards[i].Kind == wanted) : null;
    }

    public static bool HasBoth(IEnumerable<GpuKind> kinds) => kinds.Distinct().Count(k => k is GpuKind.Integrated or GpuKind.Separate) == 2;

    /// <summary>The card to read now. On battery a separate card can give way to the graphics inside the processor, or to nothing.</summary>
    public static int? Pick(IReadOnlyList<(string Name, GpuKind Kind)> cards, string chosen, bool battery, OnBattery rule)
    {
        int? usual = Pick(cards, chosen);
        if (!battery || rule == OnBattery.Same || usual is not int at || cards[at].Kind != GpuKind.Separate) return usual;
        for (int i = 0; i < cards.Count; i++) if (cards[i].Kind == GpuKind.Integrated) return rule == OnBattery.None ? null : i;
        return usual;
    }

    /// <summary>Automatic: a card of its own comes before graphics inside the processor. A missing choice is never replaced.</summary>
    public static int? Pick(IReadOnlyList<(string Name, GpuKind Kind)> cards, string chosen)
    {
        int Find(Func<(string Name, GpuKind Kind), bool> which) { for (int i = 0; i < cards.Count; i++) if (which(cards[i])) return i; return -1; }
        int found = chosen.Length > 0 ? Find(c => c.Name == chosen) : Find(c => c.Kind == GpuKind.Separate) is int own and >= 0 ? own : cards.Count > 0 ? 0 : -1;
        return found < 0 ? null : found;
    }
}

/// <summary>
/// Whether the separate card of a laptop works. It takes over after some seconds of real load and gives way only after a quiet
/// minute, so that a loading screen or a program that looks for a card for a moment does not change the panel.
/// </summary>
public sealed class CardAtWork
{
    private const double Busy = 5, Quiet = 2;
    private static readonly TimeSpan Start = TimeSpan.FromSeconds(5), End = TimeSpan.FromSeconds(60);
    private readonly List<(TimeSpan At, double Load)> past = [];
    private TimeSpan? busySince;
    private TimeSpan since;

    private TimeSpan? answered;

    /// <summary>Null when Windows tells no load for a minute.</summary>
    public bool? Works { get; private set; }

    /// <param name="load">Load of the separate card in percent, as Windows counts it.</param>
    /// <param name="drawsAll">All displays hang on the separate card, for example with the lid closed: it draws everything.</param>
    public bool? Update(double? load, bool drawsAll, TimeSpan now)
    {
        if (drawsAll) { Set(true, now); answered = now; return Works; }
        // A missing answer changes nothing at first, also at the start; a card that goes on without one leaves the choice to the plug.
        answered ??= now;
        if (load is not double percent)
        {
            if (now - answered > End) { Works = null; past.Clear(); busySince = null; }
            else if (Works is null) Set(false, now);
            return Works;
        }
        answered = now;
        // After sleep the minutes before do not count.
        if (past.Count > 0 && now - past[^1].At > End) { past.Clear(); busySince = null; }
        past.Add((now, percent));
        past.RemoveAll(p => now - p.At > End);
        busySince = percent >= Busy ? busySince ?? now : null;
        if (Works is null) Set(false, now);
        if (Works == false && busySince is TimeSpan t && now - t >= Start) Set(true, now);
        else if (Works == true && now - since >= End && now - past[0].At >= End - Start * 2 && past.Average(p => p.Load) < Quiet) Set(false, now);
        return Works;
    }

    private void Set(bool works, TimeSpan now) { if (Works != works) (Works, since) = (works, now); }
}
