using System.Text.Json;
using System.Text.Json.Serialization;

namespace PcPanel.Core;

/// <param name="Part">cpu, board or disk.</param>
/// <param name="Kind">temperature, fan, voltage, power (watts of the whole processor), life (percent left of an SSD), sectors (bad ones of a hard disk, by kind), health (a number of <see cref="DriveHealth"/>) or present (a disk, also while it sleeps).</param>
/// <param name="Disk">Number Windows gives the physical disk.</param>
public sealed record SensorValue(string Id, string Part, string Kind, string Name, double Value, string Hardware = "", int? Disk = null);

/// <summary>What the sensor service writes once per second: one line of JSON, nothing comes back.</summary>
/// <param name="Driver">Version of PawnIO; null when it is not installed.</param>
public sealed record SensorMessage(string Service, string? Driver, IReadOnlyList<SensorValue> Sensors)
{
    public const string PipeName = "PcPanel.Sensors", ServiceName = "PcPanelSensors";
    public const int MaxBytes = 256 * 1024;
    private const int Format = 1, MaxSensors = 1000, MaxText = 200;

    private sealed record Envelope(int V, string? Service, string? Driver, List<SensorValue?>? Sensors);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public string ToJson() => JsonSerializer.Serialize(new Envelope(Format, Service, Driver, [.. Sensors.Where(Valid).Take(MaxSensors)]), Json);

    /// <summary>Null for anything that is not a message of this version; single bad values are left out.</summary>
    public static SensorMessage? FromJson(string line)
    {
        try
        {
            return JsonSerializer.Deserialize<Envelope>(line, Json) is { V: Format, Service: string service, Sensors: { } sensors } e
                ? new SensorMessage(service, e.Driver, [.. sensors.OfType<SensorValue>().Where(Valid).Take(MaxSensors).Select(s => s with { Hardware = Clean(s.Hardware) })]) : null;
        }
        catch (JsonException) { return null; }
    }

    /// <summary>Some disks fill their name with zero characters: it looks right but is equal to nothing.</summary>
    public static string Clean(string name) => new string([.. name.Where(c => !char.IsControl(c))]).Trim();

    private static bool Valid(SensorValue s) => s is { Id.Length: > 0 and <= MaxText, Part.Length: > 0, Kind.Length: > 0, Name.Length: > 0 and <= MaxText, Hardware: not null } && double.IsFinite(s.Value);
}

/// <summary>Finds the right values of the sensor service on any PC. A choice that is missing is never replaced.</summary>
public static class ServicePicker
{
    private static readonly string[] CpuNames = ["Core (Tctl/Tdie)", "Core (Tdie)", "CPU Package", "Core (Tctl)", "Core Max", "Core Average"];
    private static readonly string[] BoardNames = ["Motherboard", "Mainboard", "System"];

    /// <summary>A sensor that is not connected often reads 0 or a number no PC survives.</summary>
    private static bool Warm(SensorValue s) => s.Kind == "temperature" && s.Value is > 0 and < 150;

    /// <summary>Temperatures a person can choose for the processor: those of the processor, then those of the board.</summary>
    public static IReadOnlyList<SensorValue> CpuChoices(IReadOnlyList<SensorValue> all) =>
        [.. all.Where(s => Warm(s) && (s.Part is "cpu" or "board") && !s.Name.Contains("Distance", StringComparison.OrdinalIgnoreCase)).OrderBy(s => s.Part == "cpu" ? 0 : 1)];

    public static SensorValue? Cpu(IReadOnlyList<SensorValue> all, string chosen)
    {
        IReadOnlyList<SensorValue> list = CpuChoices(all);
        if (chosen.Length > 0) return list.FirstOrDefault(s => s.Id == chosen);
        SensorValue[] own = [.. list.Where(s => s.Part == "cpu")];
        return CpuNames.Select(n => own.FirstOrDefault(s => s.Name == n)).FirstOrDefault(s => s is not null) ?? own.FirstOrDefault();
    }

    /// <summary>What a temperature or a fan reads now; null for a number that is none, as everywhere else.</summary>
    public static double? Reading(IReadOnlyList<SensorValue> all, string id) => all.FirstOrDefault(s => s.Id == id && (Warm(s) || s is { Kind: "fan", Value: >= 0 }))?.Value;

    public static IReadOnlyList<SensorValue> Fans(IReadOnlyList<SensorValue> all) => [.. all.Where(s => s.Kind == "fan" && s.Value >= 0)];

    /// <param name="last">The fan found before: it stays, also while it stands still. Only a fan named after the processor replaces another one.</param>
    public static SensorValue? Fan(IReadOnlyList<SensorValue> all, string chosen, string? last)
    {
        IReadOnlyList<SensorValue> fans = Fans(all);
        if (chosen.Length > 0) return fans.FirstOrDefault(s => s.Id == chosen);
        static bool Cpu(SensorValue s) => s.Name.Contains("CPU", StringComparison.OrdinalIgnoreCase);
        SensorValue? before = fans.FirstOrDefault(s => s.Id == last);
        if (before is not null && Cpu(before)) return before;
        return fans.FirstOrDefault(s => s.Value > 0 && Cpu(s)) ?? before ?? fans.FirstOrDefault(s => s.Value > 0);
    }

    /// <summary>Voltage of the processor cores. Chips of ITE have it on their first input, also when the board is not known by name.</summary>
    public static double? CoreVoltage(IReadOnlyList<SensorValue> all)
    {
        SensorValue[] own = [.. all.Where(s => s is { Part: "board", Kind: "voltage", Value: > 0.2 and < 2.2 })];
        return (own.FirstOrDefault(s => s.Name.Contains("vcore", StringComparison.OrdinalIgnoreCase) || s.Name.Equals("CPU Core", StringComparison.OrdinalIgnoreCase))
            ?? own.FirstOrDefault(s => s.Name == "Voltage #1" && s.Hardware.StartsWith("ITE ", StringComparison.OrdinalIgnoreCase)))?.Value;
    }

    /// <summary>Watts of the whole processor, for a PC where Windows does not count them. The names are those of Intel and AMD.</summary>
    public static double? CpuPower(IReadOnlyList<SensorValue> all)
    {
        double[] chips = [.. all.Where(s => s is { Part: "cpu", Kind: "power", Name: PowerIntel or PowerAmd, Value: > 0 and < 2000 }).Select(s => s.Value)];
        return chips.Length > 0 ? chips.Sum() : null;
    }

    public const string PowerIntel = "CPU Package", PowerAmd = "Package";

    /// <summary>Only a sensor with a clear name: the others could be anything.</summary>
    public static double? Board(IReadOnlyList<SensorValue> all) =>
        BoardNames.Select(n => all.FirstOrDefault(s => s.Part == "board" && Warm(s) && s.Name.Equals(n, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(s => s is not null)?.Value;

    public static double? Disk(IReadOnlyList<SensorValue> all, int? disk) =>
        disk is null ? null : all.FirstOrDefault(s => s.Part == "disk" && s.Disk == disk && Warm(s) && (s.Name is "Composite Temperature" or "Temperature"))?.Value;

    /// <summary>
    /// By name, for a disk chosen by hand. Two disks of one model are not told apart, also when one of
    /// them sleeps and has no temperature now.
    /// </summary>
    public static double? Disk(IReadOnlyList<SensorValue> all, string name) => Disk(all, Numbered(all, name));

    /// <summary>The number of the one disk with this name; null when there is none or more than one.</summary>
    public static int? Numbered(IReadOnlyList<SensorValue> all, string name)
    {
        int?[] same = [.. all.Where(s => s.Part == "disk" && s.Hardware.Trim().Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)).Select(s => s.Disk).Distinct()];
        return same.Length == 1 ? same[0] : null;
    }

    /// <summary>The temperature from which an NVMe drive itself warns. Null for one that names none, or none that can be true.</summary>
    public static int? DiskWarns(IReadOnlyList<SensorValue> all, int? disk) =>
        disk is null ? null : all.FirstOrDefault(s => s is { Part: "disk", Kind: "temperature", Name: "Warning Temperature", Value: > 0 and <= HighestWarning } && s.Disk == disk)?.Value is double at ? (int)at : null;

    private const int HighestWarning = 100;

    /// <summary>In the id of a health value the drive itself follows after this.</summary>
    public const string HealthPart = "/health/";

    /// <summary>What the disk says about itself, and the percent of its life that is left when it is an SSD.</summary>
    public static (DriveHealth Health, double? Life, string Unit) Health(IReadOnlyList<SensorValue> all, int? disk)
    {
        SensorValue? Of(string kind) => disk is null ? null : all.FirstOrDefault(s => s.Part == "disk" && s.Disk == disk && s.Kind == kind);
        SensorValue? health = Of("health");
        string unit = health?.Id.LastIndexOf(HealthPart, StringComparison.Ordinal) is >= 0 and int at ? health.Id[(at + HealthPart.Length)..] : "";
        return (health?.Value is 1 or 2 or 3 ? (DriveHealth)(int)health.Value : DriveHealth.Unknown, Of("life")?.Value is >= 0 and <= 100 and double life ? life : null, unit);
    }

    /// <summary>All bad sectors of a hard disk together: one that waited and was replaced is no new one. Null when nobody counts them.</summary>
    public static double? Sectors(IReadOnlyList<SensorValue> all, int? disk)
    {
        double[] counts = disk is null ? [] : [.. all.Where(s => s is { Part: "disk", Kind: "sectors", Value: >= 0 } && s.Disk == disk).Select(s => s.Value)];
        return counts.Length > 0 ? counts.Sum() : null;
    }

    /// <summary>The service sees this disk, whether or not it says how it is.</summary>
    public static bool Sees(IReadOnlyList<SensorValue> all, int? disk) => disk is not null && all.Any(s => s.Part == "disk" && s.Disk == disk);

    public static IReadOnlyList<string> DiskNames(IReadOnlyList<SensorValue> all) => [.. all.Where(s => s.Part == "disk").Select(s => s.Hardware.Trim()).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>The first disk with a second sensor.</summary>
    public static (string Disk, double Value)? SecondDisk(IReadOnlyList<SensorValue> all) =>
        all.FirstOrDefault(s => s is { Part: "disk", Name: "Temperature #2" } && Warm(s)) is SensorValue s ? (s.Hardware.Trim(), s.Value) : null;
}
