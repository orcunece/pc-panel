using System.Windows.Media;
using PcPanel.Core;

namespace PcPanel;

/// <summary>Icons from the approved design: a thin line on a 20 x 20 grid.</summary>
internal static class Icons
{
    public const string SkyCloud = "M7.5 19.5 A4.5 4.5 0 0 1 7.1 10.5 A6 6 0 0 1 18.5 11.8 A3.9 3.9 0 0 1 17.9 19.5 Z";
    /// <summary>Two units higher, with room for rain or snow under it.</summary>
    public const string SkyCloudHigh = "M7.5 17.5 A4.5 4.5 0 0 1 7.1 8.5 A6 6 0 0 1 18.5 9.8 A3.9 3.9 0 0 1 17.9 17.5 Z";
    public const string Moon = "M15.2 6.2 A7 7 0 1 0 20 16.2 A6 6 0 0 1 15.2 6.2 Z";
    public const string SmallMoon = "M18.6 3.4 A5 5 0 1 0 22.4 10.4 A4.2 4.2 0 0 1 18.6 3.4 Z";
    public const string Unplugged = "M17 10 a7 7 0 1 1 -14 0 a7 7 0 1 1 14 0 Z M5.2 14.8 L14.8 5.2";
    public const string Sliders = "M3 6 H9 M13 6 H17 M3 14 H6 M10 14 H17 M13 6 a2 2 0 1 1 -4 0 a2 2 0 1 1 4 0 Z M10 14 a2 2 0 1 1 -4 0 a2 2 0 1 1 4 0 Z";
    public const string ChevronUp = "M3 9 L7 5 L11 9";
    public const string ChevronDown = "M3 5 L7 9 L11 5";

    private static readonly Dictionary<string, string> Data = new()
    {
        ["head"] = "M17.5 10 a7.5 7.5 0 1 1 -15 0 a7.5 7.5 0 1 1 15 0 Z M10 5.8 V10 L12.8 11.8",
        ["weather"] = "M14 10 a4 4 0 1 1 -8 0 a4 4 0 1 1 8 0 Z M10 1.8 V3.4 M10 16.6 V18.2 M1.8 10 H3.4 M16.6 10 H18.2 M4.2 4.2 L5.3 5.3 M14.7 14.7 L15.8 15.8 M4.2 15.8 L5.3 14.7 M14.7 5.3 L15.8 4.2",
        ["cpu"] = "M6 4.5 H14 A1.5 1.5 0 0 1 15.5 6 V14 A1.5 1.5 0 0 1 14 15.5 H6 A1.5 1.5 0 0 1 4.5 14 V6 A1.5 1.5 0 0 1 6 4.5 Z M8 8 H12 V12 H8 Z M8 2 V4.5 M12 2 V4.5 M8 15.5 V18 M12 15.5 V18 M2 8 H4.5 M2 12 H4.5 M15.5 8 H18 M15.5 12 H18",
        ["gpu"] = "M2 3 V17 M2 5 H16.8 A1.2 1.2 0 0 1 18 6.2 V12.3 A1.2 1.2 0 0 1 16.8 13.5 H2 M5 13.5 V16 H11 V13.5 M14.6 9.25 a2.4 2.4 0 1 1 -4.8 0 a2.4 2.4 0 1 1 4.8 0 Z M5 8 V10.5",
        ["mem"] = "M2 5 H18 V13 H2 Z M5.5 7.6 V10.4 M10 7.6 V10.4 M14.5 7.6 V10.4 M4.5 13 V15.5 M8.2 13 V15.5 M11.8 13 V15.5 M15.5 13 V15.5",
        ["battery"] = "M3.5 6 H14.5 A1.5 1.5 0 0 1 16 7.5 V12.5 A1.5 1.5 0 0 1 14.5 14 H3.5 A1.5 1.5 0 0 1 2 12.5 V7.5 A1.5 1.5 0 0 1 3.5 6 Z M18.3 8.8 V11.2 M5 8.6 V11.4 M7.8 8.6 V11.4",
        ["plugged"] = "M3.5 6 H14.5 A1.5 1.5 0 0 1 16 7.5 V12.5 A1.5 1.5 0 0 1 14.5 14 H3.5 A1.5 1.5 0 0 1 2 12.5 V7.5 A1.5 1.5 0 0 1 3.5 6 Z M18.3 8.8 V11.2 M9.8 7.4 L7.4 10.3 H10.4 L8.2 12.7",
        ["vram"] = "M2.5 6 H17.5 V14 H2.5 Z M5.5 6 V3.5 M8.5 6 V3.5 M11.5 6 V3.5 M14.5 6 V3.5 M5.5 14 V16.5 M8.5 14 V16.5 M11.5 14 V16.5 M14.5 14 V16.5 M5.5 10 h0.05",
        ["net"] = "M6.5 16 V4.5 M3.5 7.5 L6.5 4.5 L9.5 7.5 M13.5 4 V15.5 M10.5 12.5 L13.5 15.5 L16.5 12.5",
        ["eth"] = "M3 4 H17 V16 H3 Z M6.5 16 V11 H8.3 V8.5 H11.7 V11 H13.5 V16",
        ["vpn"] = "M10 2.5 L16.5 5 V9.5 C16.5 13.5 13.8 16.3 10 17.5 C6.2 16.3 3.5 13.5 3.5 9.5 V5 Z M7.2 10 L9.2 12 L12.8 8.2",
        ["vpnOff"] = "M10 2.5 L16.5 5 V9.5 C16.5 13.5 13.8 16.3 10 17.5 C6.2 16.3 3.5 13.5 3.5 9.5 V5 Z M7.8 7.6 L12.2 12 M12.2 7.6 L7.8 12",
        ["ts"] = "M12 5 a2 2 0 1 1 -4 0 a2 2 0 1 1 4 0 Z M6 15 a2 2 0 1 1 -4 0 a2 2 0 1 1 4 0 Z M18 15 a2 2 0 1 1 -4 0 a2 2 0 1 1 4 0 Z M9 6.8 L5 13.2 M11 6.8 L15 13.2 M6 15 H14",
        ["wsl"] = "M2.5 4 H17.5 V16 H2.5 Z M5.5 8 L8 10.2 L5.5 12.4 M10 12.6 H14",
        ["wifi"] = "M2.5 8 C6.8 4 13.2 4 17.5 8 M5.2 11 C8 8.5 12 8.5 14.8 11 M7.9 13.9 C9.2 12.8 10.8 12.8 12.1 13.9 M10 16.4 h0.05",
        ["wwan"] = "M4 16 V13 M8 16 V10 M12 16 V7 M16 16 V4",
        ["disk"] = "M3 11.5 L5 4.5 H15 L17 11.5 V15.5 H3 Z M3 11.5 H17 M11.5 13.5 h0.05 M14.2 13.5 h0.05",
        ["ssd"] = "M4 4 H16 A2 2 0 0 1 18 6 V14 A2 2 0 0 1 16 16 H4 A2 2 0 0 1 2 14 V6 A2 2 0 0 1 4 4 Z M10.8 6.3 L7.6 10.3 H12.4 L9.2 13.9",
        ["hdd"] = "M4.5 1.8 H15.5 A1.4 1.4 0 0 1 16.9 3.2 V16.8 A1.4 1.4 0 0 1 15.5 18.2 H4.5 A1.4 1.4 0 0 1 3.1 16.8 V3.2 A1.4 1.4 0 0 1 4.5 1.8 Z M15 8.2 a5 5 0 1 1 -10 0 a5 5 0 1 1 10 0 Z M10 8.2 h0.05 M6 15.8 L9.4 10.6",
        ["cloud"] = "M6 15.5 C2.5 15.5 2 11 5 10.3 C5.2 6 11 5 12.6 8.6 C16.5 7.8 18.5 11.5 16.8 14 C16.2 15 15.3 15.5 14 15.5 Z",
        ["nas"] = "M3.5 2.8 H16.5 V12.6 H3.5 Z M3.5 7.7 H16.5 M6.4 5.3 h0.05 M6.4 10.2 h0.05 M10 12.6 V16.8 M5 16.8 H15",
        ["stick"] = "M6 8.4 H14 V16 A1.5 1.5 0 0 1 12.5 17.5 H7.5 A1.5 1.5 0 0 1 6 16 Z M7.4 8.4 V2.8 H12.6 V8.4 M9.1 5.6 h0.05 M10.9 5.6 h0.05",
        ["power"] = "M11.5 2 L4.5 11.5 H9.5 L8.5 18 L15.5 8.5 H10.5 Z",
        ["fan"] = "M11.6 10 a1.6 1.6 0 1 1 -3.2 0 a1.6 1.6 0 1 1 3.2 0 Z M10 8.4 C8 5.5 9.5 2.5 12 3 C14 3.5 13 7 11.2 8.9 M11.6 10 C14.5 8 17.5 9.5 17 12 C16.5 14 13 13 11.1 11.2 M10 11.6 C12 14.5 10.5 17.5 8 17 C6 16.5 7 13 8.8 11.1 M8.4 10 C5.5 12 2.5 10.5 3 8 C3.5 6 7 7 8.9 8.8",
        ["own"] = "M6.5 2.5 H13.5 A1.5 1.5 0 0 1 15 4 V16 A1.5 1.5 0 0 1 13.5 17.5 H6.5 A1.5 1.5 0 0 1 5 16 V4 A1.5 1.5 0 0 1 6.5 2.5 Z M7.8 6 H12.2 M7.8 9 H12.2 M7.8 12 H12.2",
        ["more"] = "M7.5 5 H17 M7.5 10 H17 M7.5 15 H17 M3.5 5 h0.05 M3.5 10 h0.05 M3.5 15 h0.05",
    };

    public static string Of(DriveKind kind) => kind switch { DriveKind.Ssd => "ssd", DriveKind.Hdd => "hdd", DriveKind.Network => "nas", DriveKind.Removable => "stick", _ => "cloud" };

    private static readonly Dictionary<string, Geometry> Cache = [];

    public static Geometry Parse(string path)
    {
        if (path.Length == 0) return Geometry.Empty;
        if (Cache.TryGetValue(path, out Geometry? g)) return g;
        g = Geometry.Parse(path);
        g.Freeze();
        return Cache[path] = g;
    }

    public static Geometry Get(string id) => Data.TryGetValue(id, out string? d) ? Parse(d) : Geometry.Empty;
}
