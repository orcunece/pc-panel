using System.Text.Json;
using System.Text.Json.Serialization;

namespace PcPanel.Core;

public enum GraphStyle { Area, Line, Bars }
public enum PanelLayer { BehindWindows, AlwaysOnTop }
public enum WhenTooTall { Shorten, Scroll }
public enum DriveKind { Auto, Ssd, Hdd, Cloud }

public sealed class City
{
    public string Name { get; set; } = "";
    public string Short { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string TimeZone { get; set; } = "UTC";
}

/// <summary>Amber and red limit of one kind of value.</summary>
public sealed class Limit
{
    public int Amber { get; set; }
    public int Red { get; set; }
    public Limit() { }
    public Limit(int amber, int red) => (Amber, Red) = (amber, red);
}

public sealed class DisplaySize
{
    public double FontSize { get; set; } = 14;
    public double Width { get; set; } = 372;
    public double Top { get; set; } = 12;
}

/// <summary>Everything the user can change. Saved as one JSON file.</summary>
public sealed class Settings
{
    public const int MaxCities = 5;
    public static readonly string[] SectionIds = ["weather", "cpu", "gpu", "power", "mem", "net", "disk", "more"];
    public static readonly string[] AdapterIds = ["eth", "vpn", "ts", "wsl", "wifi"];
    public static readonly string[] Fonts = ["Segoe UI", "Bahnschrift", "Verdana"];

    public string Theme { get; set; } = "Dusk";
    public Dictionary<string, string> Colors { get; set; } = new(Themes.Get("Dusk").Colors);
    public string Background { get; set; } = Themes.Get("Dusk").Panel;
    public int GraphHeight { get; set; } = 34;
    public int Opacity { get; set; } = 94;
    public int Spacing { get; set; } = 13;
    public int Corner { get; set; } = 14;
    public string Font { get; set; } = "Segoe UI";
    public GraphStyle GraphStyle { get; set; } = GraphStyle.Area;
    public bool Icons { get; set; } = true;
    public WhenTooTall TooTall { get; set; } = WhenTooTall.Shorten;
    public bool PerDisplay { get; set; } = true;
    public ScreenEdge Edge { get; set; } = ScreenEdge.Right;
    public bool Fahrenheit { get; set; }
    public int RefreshSeconds { get; set; } = 1;
    public PanelLayer Layer { get; set; } = PanelLayer.BehindWindows;
    public string Language { get; set; } = "en";
    public int ForecastDays { get; set; } = 3;
    public List<City> Cities { get; set; } =
    [
        new() { Name = "London", Short = "LON", Latitude = 51.5085, Longitude = -0.1257, TimeZone = "Europe/London" },
    ];
    public bool StartWithWindows { get; set; } = true;
    /// <summary>Ask once a day whether a newer version was published.</summary>
    public bool LookForUpdates { get; set; } = true;
    public bool LockPosition { get; set; } = true;
    public bool Clicks { get; set; } = true;
    public bool WarnVpn { get; set; } = true;
    public int TopCpu { get; set; } = 3;
    public int TopMemory { get; set; } = 3;
    public bool DetailsOpen { get; set; }
    public HashSet<string> Hidden { get; set; } = ["extip", "nic:ts", "nic:wsl"];
    public List<string> Order { get; set; } = [.. SectionIds];
    public List<string> AdapterOrder { get; set; } = [.. AdapterIds];
    /// <summary>Chosen adapters; empty means automatic.</summary>
    public string MainAdapter { get; set; } = "";
    public string VpnAdapter { get; set; } = "";
    /// <summary>The VPN found last, so its line can say "Disconnected" after a restart.</summary>
    public string KnownVpn { get; set; } = "";
    public List<string> DriveOrder { get; set; } = [];
    public Dictionary<string, DriveKind> DriveKinds { get; set; } = [];
    /// <summary>Drive letter to the disk name AIDA64 uses. No entry: found automatically; empty: no temperature.</summary>
    public Dictionary<string, string> DriveSensors { get; set; } = [];
    /// <summary>Processor temperature: an id of the sensor service (starts with "/") or of AIDA64; empty means automatic.</summary>
    public string CpuSensor { get; set; } = "";
    /// <summary>Fan: an id of the sensor service; empty means automatic.</summary>
    public string FanSensor { get; set; } = "";
    /// <summary>Name of the graphics card; empty means automatic.</summary>
    public string GraphicsCard { get; set; } = "";
    /// <summary>Take values from AIDA64 that no other source has.</summary>
    public bool UseAida { get; set; } = true;
    /// <summary>AIDA64 gave values here before, so its absence is worth a word.</summary>
    public bool KnownAida { get; set; }
    /// <summary>Number of the graphics card in AIDA64; 0 means automatic. Used when no other source knows the card.</summary>
    public int GpuNumber { get; set; }
    public Dictionary<string, Limit> Limits { get; set; } = DefaultLimits();
    public Dictionary<string, DisplaySize> Displays { get; set; } = [];

    private static Dictionary<string, Limit> DefaultLimits() => new()
    {
        ["cpu"] = new(90, 97), ["gpu"] = new(80, 90), ["disk"] = new(60, 70), ["full"] = new(85, 95), ["mem"] = new(85, 95),
    };

    public bool Shows(string id) => !Hidden.Contains(id);

    public DisplaySize SizeFor(string display)
    {
        string key = PerDisplay ? display : "all";
        if (!Displays.TryGetValue(key, out DisplaySize? size)) Displays[key] = size = new DisplaySize();
        return size;
    }

    /// <summary>The narrowest panel that has room for all columns at a font size.</summary>
    public static double MinWidth(double fontSize) => Math.Ceiling(fontSize * 23 / 4) * 4;

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true, PropertyNameCaseInsensitive = true, Converters = { new JsonStringEnumConverter() },
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>Reads saved settings. Damaged or old files give usable settings, never an error.</summary>
    public static Settings FromJson(string? json)
    {
        Settings s;
        try { s = string.IsNullOrWhiteSpace(json) ? new Settings() : JsonSerializer.Deserialize<Settings>(json, Json) ?? new Settings(); }
        catch (JsonException) { s = new Settings(); }
        s.Repair();
        return s;
    }

    public Settings Clone() => FromJson(ToJson());

    private void Repair()
    {
        if (!Themes.Names.Contains(Theme)) Theme = "Dusk";
        Theme theme = Themes.Get(Theme);
        Colors ??= [];
        foreach ((string key, string value) in theme.Colors)
            if (!Colors.TryGetValue(key, out string? c) || !Rgb.TryParse(c, out _)) Colors[key] = value;
        if (!Rgb.TryParse(Background, out _)) Background = theme.Panel;
        if (!Fonts.Contains(Font)) Font = "Segoe UI";
        GraphHeight = Math.Clamp(GraphHeight, 16, 90);
        Opacity = Math.Clamp(Opacity, 75, 100);
        Spacing = Math.Clamp(Spacing, 6, 22);
        Corner = Math.Clamp(Corner, 0, 24);
        RefreshSeconds = Math.Clamp(RefreshSeconds, 1, 10);
        ForecastDays = ForecastDays == 5 ? 5 : 3;
        TopCpu = Math.Clamp(TopCpu, 1, 10);
        TopMemory = Math.Clamp(TopMemory, 1, 10);
        if (Language is not ("en" or "tr")) Language = "en";
        Cities = [.. (Cities ?? []).Where(c => c is not null && !string.IsNullOrWhiteSpace(c.Name)).Take(MaxCities)];
        if (Cities.Count == 0) Cities = new Settings().Cities;
        Hidden ??= [];
        Order = Complete(Order, SectionIds);
        AdapterOrder = Complete(AdapterOrder, AdapterIds);
        (FanSensor, MainAdapter, VpnAdapter, KnownVpn, CpuSensor, GraphicsCard) = (FanSensor ?? "", MainAdapter ?? "", VpnAdapter ?? "", KnownVpn ?? "", CpuSensor ?? "", GraphicsCard ?? "");
        GpuNumber = Math.Clamp(GpuNumber, 0, 16);
        DriveOrder = [.. (DriveOrder ?? []).Distinct()];
        DriveKinds ??= [];
        DriveSensors ??= [];
        Displays ??= [];
        foreach (string empty in Displays.Where(d => d.Value is null).Select(d => d.Key).ToList()) Displays.Remove(empty);
        foreach (string empty in DriveSensors.Where(d => d.Value is null).Select(d => d.Key).ToList()) DriveSensors.Remove(empty);
        foreach (City c in Cities) (c.Short, c.TimeZone) = (c.Short ?? "", string.IsNullOrWhiteSpace(c.TimeZone) ? "UTC" : c.TimeZone);
        foreach (DisplaySize d in Displays.Values)
        {
            d.FontSize = Math.Clamp(d.FontSize, 11, 24);
            d.Width = Math.Clamp(d.Width, 256, 600);
            d.Top = Math.Clamp(d.Top, 0, 2000);
        }
        Limits ??= [];
        foreach ((string key, Limit value) in DefaultLimits())
        {
            if (!Limits.TryGetValue(key, out Limit? l) || l is null) Limits[key] = l = value;
            int top = key is "full" or "mem" ? 100 : 110;
            l.Red = Math.Clamp(l.Red, 21, top);
            l.Amber = Math.Clamp(l.Amber, 20, l.Red - 1);
        }
    }

    private static List<string> Complete(List<string>? saved, string[] all)
    {
        List<string> list = [.. (saved ?? []).Where(all.Contains).Distinct()];
        // A new part of a later version comes after the same part as in the default order.
        for (int i = 0; i < all.Length; i++)
            if (!list.Contains(all[i])) list.Insert(i == 0 ? 0 : list.IndexOf(all[i - 1]) + 1, all[i]);
        return list;
    }

    /// <summary>Moves an entry to the place of another one, as dragging does.</summary>
    public static bool Move<T>(List<T> list, int from, int to)
    {
        if (from == to || from < 0 || to < 0 || from >= list.Count || to >= list.Count) return false;
        T item = list[from];
        list.RemoveAt(from);
        list.Insert(to, item);
        return true;
    }
}
