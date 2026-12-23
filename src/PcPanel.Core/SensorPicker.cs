using System.Text.RegularExpressions;

namespace PcPanel.Core;

public readonly record struct Sensor(string Label, string Value);

/// <summary>
/// Finds the right AIDA64 values on any PC. The ids of an AMD PC with graphics inside the processor
/// were checked on real hardware; other names are tried by id and label, and the settings can
/// always choose by hand.
/// </summary>
public static partial class SensorPicker
{
    [GeneratedRegex(@"^[STPFV]GPU(\d+)")] private static partial Regex GpuId();
    [GeneratedRegex(@"^THDD\d+TS2$")] private static partial Regex SecondDriveSensor();

    private static readonly string[] CpuLabels = ["CPU Diode", "CPU Package", "CPU (Tctl/Tdie)", "CPU IA Cores", "CPU"];

    /// <summary>Temperatures a person can choose for the processor.</summary>
    public static IReadOnlyList<(string Id, string Label)> Temperatures(IReadOnlyDictionary<string, Sensor> all) =>
        [.. all.Where(s => s.Key.StartsWith('T') && !s.Key.StartsWith("THDD", StringComparison.Ordinal)).Select(s => (s.Key, s.Value.Label)).OrderBy(s => s.Label, StringComparer.OrdinalIgnoreCase)];

    /// <param name="chosen">Id from the settings, empty for automatic.</param>
    public static string? CpuTemperature(IReadOnlyDictionary<string, Sensor> all, string chosen)
    {
        if (chosen.Length > 0) return all.ContainsKey(chosen) ? chosen : null;
        foreach (string label in CpuLabels)
            foreach ((string id, Sensor s) in all)
                if (id.StartsWith('T') && string.Equals(s.Label, label, StringComparison.OrdinalIgnoreCase)) return id;
        return all.Keys.Where(k => k.StartsWith("TCPU", StringComparison.Ordinal)).Order(StringComparer.Ordinal).FirstOrDefault();
    }

    public static IReadOnlyList<int> Gpus(IReadOnlyDictionary<string, Sensor> all) =>
        [.. all.Keys.Select(NumberOf).OfType<int>().Distinct().Order()];

    // The whole number counts: GPU 20 is not GPU 2.
    private static int? NumberOf(string id) => GpuId().Match(id) is { Success: true } m && int.TryParse(m.Groups[1].Value, out int n) ? n : null;

    private static string? Known(IReadOnlyDictionary<string, Sensor> all, string id) => all.ContainsKey(id) ? id : null;

    /// <summary>Automatic: a card of its own comes before graphics inside the processor.</summary>
    public static int? Gpu(IReadOnlyDictionary<string, Sensor> all, int chosen)
    {
        IReadOnlyList<int> found = Gpus(all);
        if (chosen > 0) return found.Contains(chosen) ? chosen : null;
        foreach (int n in found)
            if (!(all.TryGetValue($"SGPU{n}BUSTYP", out Sensor bus) && bus.Value.Contains("Integrated", StringComparison.OrdinalIgnoreCase))) return n;
        return found.Count > 0 ? found[0] : null;
    }

    /// <summary>
    /// The AIDA64 card that is surely the shown one. AIDA64 has only numbers, so next to cards known by
    /// name it counts only when both sides see exactly one card.
    /// </summary>
    /// <param name="known">How many cards the PC itself knows by name.</param>
    public static int? SameGpu(IReadOnlyDictionary<string, Sensor> all, int known, int chosen) =>
        known == 0 ? Gpu(all, chosen) : known == 1 && Gpus(all) is [int only] ? only : null;

    public static string? GpuTemperature(IReadOnlyDictionary<string, Sensor> all, int gpu)
    {
        foreach (string id in (string[])[$"TGPU{gpu}", $"TGPU{gpu}DIO"]) if (all.ContainsKey(id)) return id;
        return all.Keys.Where(k => k.StartsWith('T') && NumberOf(k) == gpu && !k.Contains("HOT") && !k.Contains("SOC") && !k.Contains("MEM")).Order(StringComparer.Ordinal).FirstOrDefault();
    }

    /// <summary>The second temperature of the graphics part: the SoC, or the hot spot of a card.</summary>
    public static (string Id, string Name)? GpuSecond(IReadOnlyDictionary<string, Sensor> all, int gpu)
    {
        if (all.ContainsKey($"TGPU{gpu}SOC")) return ($"TGPU{gpu}SOC", "SoC");
        string? hot = all.Where(s => s.Key.StartsWith('T') && NumberOf(s.Key) == gpu && s.Value.Label.Replace(" ", "").Contains("Hotspot", StringComparison.OrdinalIgnoreCase)).Select(s => s.Key).FirstOrDefault();
        return hot is null ? null : (hot, "Hot spot");
    }

    public static string? CpuFan(IReadOnlyDictionary<string, Sensor> all) =>
        all.ContainsKey("FCPU") ? "FCPU" : all.Where(s => s.Key.StartsWith('F') && s.Value.Label.Contains("CPU", StringComparison.OrdinalIgnoreCase)).Select(s => s.Key).Order(StringComparer.Ordinal).FirstOrDefault();

    /// <summary>Rows of Details that only AIDA64 can fill. Without it they are not offered.</summary>
    public static readonly IReadOnlySet<string> OnlyAida = new HashSet<string> { "cpuboard", "mult", "fsb", "vid", "aux", "mclk", "ratio", "tim", "extip" };

    public static string? GpuFan(IReadOnlyDictionary<string, Sensor> all, int gpu) => Known(all, $"FGPU{gpu}");
    public static string? GpuUse(IReadOnlyDictionary<string, Sensor> all, int gpu) => Known(all, $"SGPU{gpu}UTI");
    public static string? GpuClock(IReadOnlyDictionary<string, Sensor> all, int gpu) => Known(all, $"SGPU{gpu}CLK");
    public static string? GpuPower(IReadOnlyDictionary<string, Sensor> all, int gpu) => Known(all, $"PGPU{gpu}");
    public static string? VideoShared(IReadOnlyDictionary<string, Sensor> all, int gpu) => Known(all, $"SGPU{gpu}USEDDYMEM");

    /// <summary>The value without a number belongs to no certain card, so it counts only when there is one card.</summary>
    public static string? VideoUsed(IReadOnlyDictionary<string, Sensor> all, int gpu) =>
        Known(all, $"SGPU{gpu}USEDDEMEM") ?? (gpu > 0 && Gpus(all).Count == 1 ? Known(all, "SUSEDVMEM") : null);

    public static string? SecondDriveTemperature(IReadOnlyDictionary<string, Sensor> all) => all.Keys.Where(k => SecondDriveSensor().IsMatch(k)).Order(StringComparer.Ordinal).FirstOrDefault();

    /// <summary>The disk a second drive sensor belongs to: "THDD1TS2" is the second sensor of "THDD1".</summary>
    public static string? DiskOfSecond(IReadOnlyDictionary<string, Sensor> all, string? id) =>
        id is not null && id.EndsWith("TS2", StringComparison.Ordinal) && all.TryGetValue(id[..^3], out Sensor disk) && disk.Label.Trim().Length > 0 ? disk.Label.Trim() : null;

    /// <summary>Drive temperatures by disk name. Two disks of the same model get a number.</summary>
    public static IReadOnlyDictionary<string, string> Disks(IReadOnlyDictionary<string, Sensor> all)
    {
        var disks = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 1; i <= 32; i++)
        {
            if (!all.TryGetValue("THDD" + i, out Sensor s) || s.Label.Length == 0) continue;
            string name = s.Label;
            for (int n = 2; !disks.TryAdd(name, s.Value); n++) name = $"{s.Label} ({n})";
        }
        return disks;
    }

    /// <summary>The disk name AIDA64 uses for a disk model of Windows; null when it is missing or not clear.</summary>
    public static string? MatchDisk(IReadOnlyDictionary<string, string> disks, string model)
    {
        string wanted = model.Trim();
        if (wanted.Length < 4 || disks.ContainsKey(wanted + " (2)")) return null;
        string[] same = [.. disks.Keys.Where(d => string.Equals(d.Trim(), wanted, StringComparison.OrdinalIgnoreCase))];
        if (same.Length == 0) same = [.. disks.Keys.Where(d => d.Contains(wanted, StringComparison.OrdinalIgnoreCase) || (d.Length >= 6 && wanted.Contains(d, StringComparison.OrdinalIgnoreCase)))];
        return same.Length == 1 ? same[0] : null;
    }
}
