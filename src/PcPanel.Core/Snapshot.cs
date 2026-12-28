namespace PcPanel.Core;

/// <summary>One minute of values, one per second. Missing seconds are null and stay visible as gaps.</summary>
public sealed class History
{
    public const int Length = 60;
    private readonly double?[] values = new double?[Length];

    public IReadOnlyList<double?> Values => values;
    public double Peak => values.Max() ?? 0;
    public double? Last => values[^1];

    public void Clear() => Array.Clear(values);

    public void Add(double? value, int seconds = 1)
    {
        int n = Math.Clamp(seconds, 1, Length);
        Array.Copy(values, n, values, 0, Length - n);
        // A step of several seconds (slow refresh) holds the new value; a long gap stays empty.
        for (int i = Length - n; i < Length; i++) values[i] = n <= 10 || i == Length - 1 ? value : null;
    }
}

public sealed record ProgramUse(string Name, double Value);

public sealed record AdapterInfo(string Id, string Name, bool Exists, bool Connected, string? Address, double? Down, double? Up, long? LinkSpeed, History DownHistory, History UpHistory)
{
    /// <summary>It has a way out of the local network.</summary>
    public bool Route { get; init; } = true;
    /// <summary>Windows sends new connections to the internet here. While a VPN is on, that is the VPN.</summary>
    public bool Best { get; init; }
}

public sealed record DriveInfoLine(string Letter, string Label, DriveKind Kind, double UsedPercent, long FreeBytes, double? Temperature, bool HasSensor = true, History? Activity = null)
{
    public DriveHealth Health { get; init; }
    /// <summary>The sensor service sees the drive. Then an unknown health is worth a word: nobody watches this drive.</summary>
    public bool Asked { get; init; }
    /// <summary>Percent of its life an SSD has left.</summary>
    public double? Life { get; init; }
    /// <summary>Bad sectors of a hard disk; null when nobody counts them.</summary>
    public double? Sectors { get; init; }
    /// <summary>Which drive it is, from <see cref="HealthReadings.Unit"/>: two letters can be on one.</summary>
    public string Unit { get; init; } = "";
    public string Model { get; init; } = "";
    /// <summary>The temperature from which the drive itself warns; null when it names none.</summary>
    public int? Warns { get; init; }
}

public sealed record DetailLine(string Id, string Group, string? Value);

/// <summary>All values shown at one moment. Null means: no data.</summary>
public sealed record Snapshot
{
    public DateTime Now { get; init; }
    /// <summary>A newer version of the panel, such as 0.7.0.</summary>
    public string? NewVersion { get; init; }
    public string Machine { get; init; } = Environment.MachineName;
    public TimeSpan Uptime { get; init; }
    /// <summary>State of the program that measures temperatures, when this PC has one; otherwise Live.</summary>
    public FeedState Sensors { get; init; }
    /// <summary>The missing program is the sensor service, not AIDA64.</summary>
    public bool ServiceMissing { get; init; }
    public double? CpuLoad { get; init; }
    public double? CpuTemperature { get; init; }
    public double? CpuClock { get; init; }
    public double? CpuPower { get; init; }
    public double? CpuFan { get; init; }
    public double? GpuLoad { get; init; }
    public double? GpuTemperature { get; init; }
    public double? GpuClock { get; init; }
    public double? GpuSecondTemperature { get; init; }
    /// <summary>Values the card gives as 0 because it rests: there is a word for them instead of a dash.</summary>
    public IReadOnlySet<string> GpuIdle { get; init; } = new HashSet<string>();
    /// <summary>Turns per minute of the fastest fan on the card.</summary>
    public double? GpuFan { get; init; }
    /// <summary>Only the graphics: never the power of a whole chip.</summary>
    public double? GpuPower { get; init; }
    public PowerParts Power { get; init; } = new();
    public double EnergyToday { get; init; }
    public double EnergySeconds { get; init; }
    /// <summary>Which kind of card is shown, on a PC that has both kinds; else null.</summary>
    public GpuKind? GpuOfTwo { get; init; }
    /// <summary>The card that works is shown by itself, so it can change at any time. The highest temperature is that of the separate one.</summary>
    public bool GpuFollows { get; init; }
    /// <summary>The separate graphics card is not read now: its power is missing in the number.</summary>
    public bool CardRests { get; init; }
    /// <summary>Seven days up to today; empty while Details is closed.</summary>
    public IReadOnlyList<(DateOnly Day, double? KilowattHours, double Seconds)> EnergyWeek { get; init; } = [];
    /// <summary>Null on a PC without a battery.</summary>
    public BatteryInfo? Battery { get; init; }
    public History ChipPowerHistory { get; init; } = new();
    public History CoresPowerHistory { get; init; } = new();
    public History GpuPowerHistory { get; init; } = new();
    public History RestPowerHistory { get; init; } = new();
    public string CpuName { get; init; } = "";
    public string GpuName { get; init; } = "";
    /// <summary>With its maker, as the driver names it.</summary>
    public string GpuFullName { get; init; } = "";
    public string GpuSecondName { get; init; } = "SoC";
    /// <summary>Name of the disk with a second sensor.</summary>
    public string? SecondSensorDisk { get; init; }
    /// <summary>Values this PC does not have. They are left out instead of showing a dash for ever.</summary>
    public IReadOnlySet<string> Absent { get; init; } = new HashSet<string>();
    public long MemoryUsed { get; init; }
    public long MemoryTotal { get; init; }
    public long? VideoUsed { get; init; }
    public long? VideoTotal { get; init; }
    public Hour CpuHour { get; init; } = new();
    public Hour GpuHour { get; init; } = new();
    public History CpuHistory { get; init; } = new();
    public History GpuHistory { get; init; } = new();
    public IReadOnlyList<ProgramUse> TopCpu { get; init; } = [];
    public IReadOnlyList<ProgramUse> TopMemory { get; init; } = [];
    public IReadOnlyList<AdapterInfo> Adapters { get; init; } = [];
    public IReadOnlyList<DriveInfoLine> Drives { get; init; } = [];
    public IReadOnlyDictionary<string, string?> Details { get; init; } = new Dictionary<string, string?>();

    public static double? Percent(long? used, long? total) => used is long u && total is long t && t > 0 ? 100.0 * u / t : null;
}

/// <summary>The highest value since the panel started, and when it was.</summary>
public sealed class Peak
{
    private string of = "";
    public double? Value { get; private set; }
    public DateTime At { get; private set; }

    /// <param name="source">Another sensor or card starts from nothing.</param>
    public void Add(double? value, DateTime at, string source)
    {
        // A moment without a value says nothing about the sensor.
        if (value is null) return;
        if (source != of) (of, Value) = (source, null);
        if (value is double v && (Value is not double top || v > top)) (Value, At) = (v, at);
    }
}
