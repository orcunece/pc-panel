using System.Text.Json;
using System.Text.Json.Serialization;

namespace PcPanel.Core;

public enum GraphStyle { Thin, Solid }
public enum PanelLayer { BehindWindows, AlwaysOnTop }
public enum WhenTooTall { Shorten, Scroll }
public enum DriveKind { Auto, Ssd, Hdd, Cloud, Network, Removable }

/// <summary>What a laptop with two graphics cards shows on battery: reading the separate one may keep it awake.</summary>
public enum OnBattery { Inside, Same, None }

public static class DriveKindRules
{
    /// <summary>Not in this PC: Windows counts no activity for it, and it has no temperature.</summary>
    public static bool IsFar(this DriveKind kind) => kind is DriveKind.Cloud or DriveKind.Network;
}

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
    public double FontSize { get; set; } = 15;
    public double Width { get; set; } = 384;
    public double Top { get; set; } = 12;
}

/// <summary>Everything the user can change. Saved as one JSON file.</summary>
public sealed class Settings
{
    public const int MaxCities = 5;
    public static readonly string[] SectionIds = ["weather", "cpu", "gpu", "mem", "battery", "power", "net", "disk", "more"];
    public static readonly string[] AdapterIds = ["eth", "vpn", "ts", "wsl", "wifi", "wwan"];
    public static readonly string[] Fonts = ["Sofia Sans", "Segoe UI", "Bahnschrift", "Verdana"];
    public const int CurrentLook = 2;
    public const int LeastOpacity = 50;

    /// <summary>2 since the panel is made of cards. Older files have no number and are carried over once.</summary>
    public int Look { get; set; } = CurrentLook;
    public string Theme { get; set; } = "Graphite";
    /// <summary>Colors the person changed; everything else comes from the theme.</summary>
    public Dictionary<string, string> Colors { get; set; } = [];
    /// <summary>Own color of the ground; empty means the one of the theme.</summary>
    public string Background { get; set; } = "";
    public int GraphHeight { get; set; } = 48;
    public int Opacity { get; set; } = 94;
    public int Spacing { get; set; } = 8;
    public int Corner { get; set; } = 18;
    public string Font { get; set; } = "Sofia Sans";
    public GraphStyle GraphStyle { get; set; } = GraphStyle.Thin;
    public bool Icons { get; set; } = true;
    public WhenTooTall TooTall { get; set; } = WhenTooTall.Shorten;
    public bool PerDisplay { get; set; } = true;
    public ScreenEdge Edge { get; set; } = ScreenEdge.Right;
    /// <summary>Weather in °F, mph and inch.</summary>
    public bool Fahrenheit { get; set; }
    /// <summary>Temperatures of the PC. Files before 0.14.0 have one choice for both: then this one follows the weather.</summary>
    public bool PcFahrenheit { get => pcFahrenheit ?? Fahrenheit; set => pcFahrenheit = value; }
    private bool? pcFahrenheit;
    public bool TwelveHours { get; set; }
    /// <summary>Speed of networks in Mbit/s instead of MB/s.</summary>
    public bool Megabits { get; set; }
    /// <summary>The display of the panel, by the name Windows keeps for it; empty means the main one.</summary>
    public string Display { get; set; } = "";
    public OnBattery OnBattery { get; set; } = PcPanel.Core.OnBattery.Inside;
    /// <summary>What a click opens, by section, see <see cref="ClickTargets"/>; no entry means the usual tool.</summary>
    public Dictionary<string, string> Opens { get; set; } = [];
    public int RefreshSeconds { get; set; } = 1;
    public PanelLayer Layer { get; set; } = PanelLayer.BehindWindows;
    public string Language { get; set; } = "en";
    public int ForecastDays { get; set; } = 5;
    public List<City> Cities { get; set; } =
    [
        new() { Name = "London", Short = "LON", Latitude = 51.5085, Longitude = -0.1257, TimeZone = "Europe/London" },
    ];
    public bool StartWithWindows { get; set; } = true;
    /// <summary>Ask once a day whether a newer version was published.</summary>
    public bool LookForUpdates { get; set; } = true;
    public bool LockPosition { get; set; } = true;
    public bool Clicks { get; set; } = true;
    /// <summary>Off by default: many people turn their VPN on only when they need it.</summary>
    public bool WarnVpn { get; set; }
    public bool WarnHealth { get; set; } = true;
    public bool WarnBattery { get; set; } = true;
    /// <summary>Drives whose first warning the person has seen: it comes back only when the drive gets worse.</summary>
    public HashSet<string> SeenHealth { get; set; } = [];
    /// <summary>How many bad sectors such a drive had when its warning was seen. More of them mean that it got worse.</summary>
    public Dictionary<string, double> SeenCounts { get; set; } = [];

    public void ForgetSeen(string drive) { SeenHealth.Remove(drive); SeenCounts.Remove(drive); }
    /// <summary>Seconds a value must be below its limit without a break before its warning goes.</summary>
    public int WarningStays { get; set; } = 60;
    public int TopCpu { get; set; } = 3;
    public int TopMemory { get; set; } = 3;
    public bool DetailsOpen { get; set; }
    public HashSet<string> Hidden { get; set; } = ["seconds", "extip", "nic:ts", "nic:wsl"];
    public List<string> Order { get; set; } = [.. SectionIds];
    public List<string> AdapterOrder { get; set; } = [.. AdapterIds];
    /// <summary>Size of a card by section; no entry means automatic.</summary>
    public Dictionary<string, CardSize> Sizes { get; set; } = [];
    /// <summary>Order of the values on the cards, see <see cref="CardValues"/>.</summary>
    public List<string> CpuOrder { get; set; } = [.. CardValues.Cpu];
    public List<string> GpuOrder { get; set; } = [.. CardValues.Gpu];
    /// <summary>Values the person put on a card that are not there by default.</summary>
    public HashSet<string> OnCard { get; set; } = [];
    /// <summary>Chosen adapters; empty means automatic.</summary>
    public string MainAdapter { get; set; } = "";
    public string VpnAdapter { get; set; } = "";
    /// <summary>The VPN connected last, so its line can say "Disconnected" after a restart. Up to 0.14.2 also one that was only installed.</summary>
    public string KnownVpn { get; set; } = "";
    /// <summary>A VPN was connected here, so it has a line from then on: <see cref="AdapterPicker.ShowsVpn"/>.</summary>
    public bool VpnUsed { get; set; }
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

    /// <summary>
    /// The limits for the temperature of one drive. While nobody changed them, an NVMe drive that names its own warning gets red there
    /// and yellow <see cref="BeforeWarning"/> degrees below. That only ever raises them: a drive that warns early keeps the usual ones.
    /// </summary>
    public Limit DriveLimit(DriveInfoLine d)
    {
        Limit set = Limits["disk"], usual = DefaultLimits()["disk"];
        return d.Warns is int own && own > usual.Red && (set.Amber, set.Red) == (usual.Amber, usual.Red) ? new Limit(own - BeforeWarning, own) : set;
    }

    private const int BeforeWarning = 10;

    private const int LowestLimit = 20;
    private static int HighestLimit(string key) => key is "full" or "mem" ? 100 : 110;

    /// <summary>Changes one limit. It stays in its range, and yellow stays below red.</summary>
    public void SetLimit(string key, bool red, int value)
    {
        Limit l = Limits[key];
        if (red) l.Red = Math.Clamp(value, l.Amber + 1, HighestLimit(key));
        else l.Amber = Math.Clamp(value, LowestLimit, l.Red - 1);
    }

    public bool Shows(string id) => !Hidden.Contains(id);

    public CardSize SizeOf(string section) => Sizes.GetValueOrDefault(section);

    /// <param name="display">Its size, such as 3840x2160. Before 0.14.0 this was the only key, and it is what a display begins with that was never seen.</param>
    /// <param name="id">The name Windows keeps for it: two displays of one size are two.</param>
    public DisplaySize SizeFor(string display, string id = "")
    {
        string key = !PerDisplay ? "all" : id.Length > 0 ? id : display;
        if (Displays.TryGetValue(key, out DisplaySize? size)) return size;
        return Displays[key] = PerDisplay && Displays.TryGetValue(display, out DisplaySize? like) ? new DisplaySize { FontSize = like.FontSize, Width = like.Width, Top = like.Top } : new DisplaySize();
    }

    /// <summary>The same display at another socket has another name: it begins with what was chosen last for its size.</summary>
    public void KeepSize(string display, string id)
    {
        if (!PerDisplay || id.Length == 0 || !Displays.TryGetValue(id, out DisplaySize? now)) return;
        Displays[display] = new DisplaySize { FontSize = now.FontSize, Width = now.Width, Top = now.Top };
    }

    /// <summary>A new installation begins with the habits of the region. The PC itself stays in °C, as its makers write it.</summary>
    public void FromRegion(bool metric, string timePattern) => (Fahrenheit, PcFahrenheit, TwelveHours) = (!metric, false, timePattern.Contains('h'));

    /// <summary>The narrowest panel that has room for all columns at a font size.</summary>
    public static double MinWidth(double fontSize) => Math.Ceiling(fontSize * 25.6 / 4) * 4;

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true, PropertyNameCaseInsensitive = true, Converters = { new GraphStyleReader(), new JsonStringEnumConverter() },
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Until 0.6.0 there were Area, Line and Bars. An unknown word must not cost the person all other settings.</summary>
    private sealed class GraphStyleReader : JsonConverter<GraphStyle>
    {
        public override GraphStyle Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String) return reader.GetString()?.ToUpperInvariant() is "SOLID" or "BARS" ? GraphStyle.Solid : GraphStyle.Thin;
            reader.Skip();
            return GraphStyle.Thin;
        }

        public override void Write(Utf8JsonWriter writer, GraphStyle value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());
    }

    /// <summary>A file of 0.6.0 or before: its program cannot read what this one writes.</summary>
    public static bool IsOlder(string? json)
    {
        try
        {
            using JsonDocument d = JsonDocument.Parse(json ?? "");
            return d.RootElement.ValueKind == JsonValueKind.Object && !d.RootElement.EnumerateObject().Any(p => p.NameEquals("Look"));
        }
        catch (JsonException) { return false; }
    }

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>Reads saved settings. Damaged or old files give usable settings, never an error.</summary>
    public static Settings FromJson(string? json)
    {
        Settings s;
        try { s = string.IsNullOrWhiteSpace(json) ? new Settings() : JsonSerializer.Deserialize<Settings>(json, Json) ?? new Settings(); }
        catch (JsonException) { s = new Settings(); }
        if (IsOlder(json)) s.CarryOver();
        s.Repair();
        return s;
    }

    /// <summary>
    /// Brings a file from before the cards over. What still had the value of the old look gets the new one; what the person
    /// chose stays. The colors of single sections are gone, Pine became Anthracite.
    /// </summary>
    private void CarryOver()
    {
        (string Name, string Ground, string Down, string Up)[] old = [("Dusk", "#221d33", "#5cc8ff", "#d2e86b"), ("Graphite", "#1f2124", "#74c4f0", "#d0de7c"), ("Pine", "#12302c", "#6fcfff", "#dcec74"), ("Daylight", "#f3f5f8", "#0a63b5", "#5a6b00")];
        var before = old.FirstOrDefault(o => o.Name == Theme);
        if (before.Name is null) before = old[0];
        Theme = before.Name == "Pine" ? "Anthracite" : before.Name;
        bool Same(string? a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        if (Same(Background, before.Ground)) Background = "";
        Colors = new((Colors ?? []).Where(c => (c.Key == "down" && !Same(c.Value, before.Down)) || (c.Key == "up" && !Same(c.Value, before.Up))));
        GraphHeight = (int)Math.Round(GraphHeight * 48 / 34.0);
        if (Spacing == 13) Spacing = 8;
        if (Corner == 14) Corner = 18;
        if (Font == "Segoe UI") Font = "Sofia Sans";
        Hidden ??= [];
        Hidden.Remove("status");
        Hidden.Add("seconds");
        if (Order is not null && Order.SequenceEqual(["weather", "cpu", "gpu", "power", "mem", "net", "disk", "more"])) Order = [.. SectionIds];
        // Details takes the place of the cards now, so it does not open by itself.
        DetailsOpen = false;
        foreach (DisplaySize d in (Displays ?? []).Values.Where(d => d is not null))
        {
            if (d.FontSize == 14) d.FontSize = 15;
            if (d.Width == 372) d.Width = 384;
        }
        Look = CurrentLook;
    }

    public Settings Clone() => FromJson(ToJson());

    /// <summary>
    /// Settings for "Reset to defaults". The language, the units, the cities, what a click opens and what belongs to this PC (display, sensors, networks and
    /// drives, with their order and the hidden ones) stay, and Details stays open when it can be seen; all other settings go back.
    /// </summary>
    public Settings Reset()
    {
        Settings mine = Clone();
        var s = new Settings
        {
            Language = mine.Language, Fahrenheit = mine.Fahrenheit, PcFahrenheit = mine.PcFahrenheit, TwelveHours = mine.TwelveHours, Megabits = mine.Megabits, Display = mine.Display, OnBattery = mine.OnBattery, Opens = mine.Opens, Cities = mine.Cities, DetailsOpen = mine.DetailsOpen && mine.Shows("more"), SeenHealth = mine.SeenHealth, SeenCounts = mine.SeenCounts,
            CpuSensor = mine.CpuSensor, FanSensor = mine.FanSensor, GraphicsCard = mine.GraphicsCard, GpuNumber = mine.GpuNumber, UseAida = mine.UseAida, KnownAida = mine.KnownAida,
            MainAdapter = mine.MainAdapter, VpnAdapter = mine.VpnAdapter, KnownVpn = mine.KnownVpn, VpnUsed = mine.VpnUsed, AdapterOrder = mine.AdapterOrder,
            DriveOrder = mine.DriveOrder, DriveKinds = mine.DriveKinds, DriveSensors = mine.DriveSensors,
        };
        static bool OfThisPc(string id) => id.StartsWith("nic:", StringComparison.Ordinal) || id.StartsWith("drv:", StringComparison.Ordinal);
        s.Hidden = [.. s.Hidden.Where(id => !OfThisPc(id)), .. mine.Hidden.Where(OfThisPc)];
        return s;
    }

    private void Repair()
    {
        Look = CurrentLook;
        if (!Themes.Names.Contains(Theme)) Theme = "Graphite";
        Colors = new((Colors ?? []).Where(c => Themes.ColorKeys.Contains(c.Key) && Rgb.TryParse(c.Value, out _)));
        if (!Rgb.TryParse(Background, out _)) Background = "";
        if (!Fonts.Contains(Font)) Font = "Sofia Sans";
        GraphHeight = Math.Clamp(GraphHeight, 20, 90);
        Opacity = Math.Clamp(Opacity, LeastOpacity, 100);
        Spacing = Math.Clamp(Spacing, 4, 22);
        Corner = Math.Clamp(Corner, 0, 24);
        RefreshSeconds = Math.Clamp(RefreshSeconds, 1, 10);
        WarningStays = Math.Clamp(WarningStays, 0, 3600);
        ForecastDays = ForecastDays == 5 ? 5 : 3;
        TopCpu = Math.Clamp(TopCpu, 1, 10);
        // The memory bar has room for three named parts.
        TopMemory = Math.Clamp(TopMemory, 1, 3);
        if (Language is not ("en" or "tr")) Language = "en";
        Cities = [.. (Cities ?? []).Where(c => c is not null && !string.IsNullOrWhiteSpace(c.Name)).Take(MaxCities)];
        if (Cities.Count == 0) Cities = new Settings().Cities;
        pcFahrenheit ??= Fahrenheit;
        Display ??= "";
        if (!Enum.IsDefined(OnBattery)) OnBattery = PcPanel.Core.OnBattery.Inside;
        Opens = new((Opens ?? []).Where(o => ClickTargets.Valid(o.Key, o.Value)));
        Hidden = [.. (Hidden ?? []).Where(id => id is not null)];
        // The memory had two switches for its card: the one of the section stays.
        if (Hidden.Remove("ram")) Hidden.Add("mem");
        SeenHealth = [.. (SeenHealth ?? []).Where(id => id is not null)];
        SeenCounts = new((SeenCounts ?? []).Where(s => SeenHealth.Contains(s.Key) && s.Value >= 0));
        Order = Complete(Order, SectionIds);
        AdapterOrder = Complete(AdapterOrder, AdapterIds);
        CpuOrder = Complete(CpuOrder, CardValues.Cpu);
        GpuOrder = Complete(GpuOrder, CardValues.Gpu);
        OnCard = [.. (OnCard ?? []).Where(id => CardValues.Cpu.Contains(id) || CardValues.Gpu.Contains(id))];
        Sizes = new((Sizes ?? []).Where(s => CardSizes.Sections.Contains(s.Key) && Enum.IsDefined(s.Value)));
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
            l.Red = Math.Clamp(l.Red, LowestLimit + 1, HighestLimit(key));
            l.Amber = Math.Clamp(l.Amber, LowestLimit, l.Red - 1);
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
