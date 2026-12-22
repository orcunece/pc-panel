using System.Windows.Media;

namespace PcPanel;

/// <summary>Icons from the approved design: a light fill and a thin line on a 20 x 20 grid.</summary>
internal static class Icons
{
    public const string SkyCloud = "M14 34 C6 34 4 24 12 22 C13 13 26 11 29 19 C38 16 44 25 40 31 C39 33 37 34 34 34 Z";
    public const string Warning = "M10 2.5 L18.5 17 H1.5 Z";
    public const string WarningMark = "M10 7.5 V12 M10 14.6 V14.7";
    public const string Unplugged = "M17 10 a7 7 0 1 1 -14 0 a7 7 0 1 1 14 0 Z M5.2 14.8 L14.8 5.2";
    public const string ArrowDown = "M6 2 V12 M2 8 L6 12 L10 8";
    public const string ArrowUp = "M6 12 V2 M2 6 L6 2 L10 6";
    public const string Sliders = "M3 6 H9 M13 6 H17 M3 14 H6 M10 14 H17 M13 6 a2 2 0 1 1 -4 0 a2 2 0 1 1 4 0 Z M10 14 a2 2 0 1 1 -4 0 a2 2 0 1 1 4 0 Z";
    public const string ChevronUp = "M3 9 L7 5 L11 9";
    public const string ChevronDown = "M3 5 L7 9 L11 5";

    private static readonly Dictionary<string, (string Fill, string Line)> Data = new()
    {
        ["head"] = ("M17.5 10 a7.5 7.5 0 1 1 -15 0 a7.5 7.5 0 1 1 15 0 Z", "M17.5 10 a7.5 7.5 0 1 1 -15 0 a7.5 7.5 0 1 1 15 0 Z M10 5.8 V10 L12.8 11.8"),
        ["weather"] = ("M14 10 a4 4 0 1 1 -8 0 a4 4 0 1 1 8 0 Z", "M14 10 a4 4 0 1 1 -8 0 a4 4 0 1 1 8 0 Z M10 1.8 V3.4 M10 16.6 V18.2 M1.8 10 H3.4 M16.6 10 H18.2 M4.2 4.2 L5.3 5.3 M14.7 14.7 L15.8 15.8 M4.2 15.8 L5.3 14.7 M14.7 5.3 L15.8 4.2"),
        ["cpu"] = ("M6 4.5 H14 A1.5 1.5 0 0 1 15.5 6 V14 A1.5 1.5 0 0 1 14 15.5 H6 A1.5 1.5 0 0 1 4.5 14 V6 A1.5 1.5 0 0 1 6 4.5 Z", "M6 4.5 H14 A1.5 1.5 0 0 1 15.5 6 V14 A1.5 1.5 0 0 1 14 15.5 H6 A1.5 1.5 0 0 1 4.5 14 V6 A1.5 1.5 0 0 1 6 4.5 Z M8 8 H12 V12 H8 Z M8 2 V4.5 M12 2 V4.5 M8 15.5 V18 M12 15.5 V18 M2 8 H4.5 M2 12 H4.5 M15.5 8 H18 M15.5 12 H18"),
        ["gpu"] = ("M2 5 H18 V13.5 H2 Z", "M2 3 V17 M2 5 H16.8 A1.2 1.2 0 0 1 18 6.2 V12.3 A1.2 1.2 0 0 1 16.8 13.5 H2 M5 13.5 V16 H11 V13.5 M14.6 9.25 a2.4 2.4 0 1 1 -4.8 0 a2.4 2.4 0 1 1 4.8 0 Z M5 8 V10.5"),
        ["mem"] = ("M2 5 H18 V13 H2 Z", "M2 5 H18 V13 H2 Z M5.5 7.6 V10.4 M10 7.6 V10.4 M14.5 7.6 V10.4 M4.5 13 V15.5 M8.2 13 V15.5 M11.8 13 V15.5 M15.5 13 V15.5"),
        ["vram"] = ("M2.5 6 H17.5 V14 H2.5 Z", "M2.5 6 H17.5 V14 H2.5 Z M5.5 6 V3.5 M8.5 6 V3.5 M11.5 6 V3.5 M14.5 6 V3.5 M5.5 14 V16.5 M8.5 14 V16.5 M11.5 14 V16.5 M14.5 14 V16.5 M5.5 10 h0.05"),
        ["net"] = ("", "M6.5 16 V4.5 M3.5 7.5 L6.5 4.5 L9.5 7.5 M13.5 4 V15.5 M10.5 12.5 L13.5 15.5 L16.5 12.5"),
        ["eth"] = ("M3 4 H17 V16 H3 Z", "M3 4 H17 V16 H3 Z M6.5 16 V11 H8.3 V8.5 H11.7 V11 H13.5 V16"),
        ["vpn"] = ("M10 2.5 L16.5 5 V9.5 C16.5 13.5 13.8 16.3 10 17.5 C6.2 16.3 3.5 13.5 3.5 9.5 V5 Z", "M10 2.5 L16.5 5 V9.5 C16.5 13.5 13.8 16.3 10 17.5 C6.2 16.3 3.5 13.5 3.5 9.5 V5 Z M7.2 10 L9.2 12 L12.8 8.2"),
        ["vpnOff"] = ("M10 2.5 L16.5 5 V9.5 C16.5 13.5 13.8 16.3 10 17.5 C6.2 16.3 3.5 13.5 3.5 9.5 V5 Z", "M10 2.5 L16.5 5 V9.5 C16.5 13.5 13.8 16.3 10 17.5 C6.2 16.3 3.5 13.5 3.5 9.5 V5 Z M7.8 7.6 L12.2 12 M12.2 7.6 L7.8 12"),
        ["ts"] = ("M12 5 a2 2 0 1 1 -4 0 a2 2 0 1 1 4 0 Z M6 15 a2 2 0 1 1 -4 0 a2 2 0 1 1 4 0 Z M18 15 a2 2 0 1 1 -4 0 a2 2 0 1 1 4 0 Z", "M12 5 a2 2 0 1 1 -4 0 a2 2 0 1 1 4 0 Z M6 15 a2 2 0 1 1 -4 0 a2 2 0 1 1 4 0 Z M18 15 a2 2 0 1 1 -4 0 a2 2 0 1 1 4 0 Z M9 6.8 L5 13.2 M11 6.8 L15 13.2 M6 15 H14"),
        ["wsl"] = ("M2.5 4 H17.5 V16 H2.5 Z", "M2.5 4 H17.5 V16 H2.5 Z M5.5 8 L8 10.2 L5.5 12.4 M10 12.6 H14"),
        ["wifi"] = ("", "M2.5 8 C6.8 4 13.2 4 17.5 8 M5.2 11 C8 8.5 12 8.5 14.8 11 M7.9 13.9 C9.2 12.8 10.8 12.8 12.1 13.9 M10 16.4 h0.05"),
        ["disk"] = ("M3 11.5 H17 V15.5 H3 Z", "M3 11.5 L5 4.5 H15 L17 11.5 V15.5 H3 Z M3 11.5 H17 M11.5 13.5 h0.05 M14.2 13.5 h0.05"),
        ["ssd"] = ("M4 4 H16 A2 2 0 0 1 18 6 V14 A2 2 0 0 1 16 16 H4 A2 2 0 0 1 2 14 V6 A2 2 0 0 1 4 4 Z", "M4 4 H16 A2 2 0 0 1 18 6 V14 A2 2 0 0 1 16 16 H4 A2 2 0 0 1 2 14 V6 A2 2 0 0 1 4 4 Z M10.8 6.3 L7.6 10.3 H12.4 L9.2 13.9"),
        ["hdd"] = ("M15 8.2 a5 5 0 1 1 -10 0 a5 5 0 1 1 10 0 Z", "M4.5 1.8 H15.5 A1.4 1.4 0 0 1 16.9 3.2 V16.8 A1.4 1.4 0 0 1 15.5 18.2 H4.5 A1.4 1.4 0 0 1 3.1 16.8 V3.2 A1.4 1.4 0 0 1 4.5 1.8 Z M15 8.2 a5 5 0 1 1 -10 0 a5 5 0 1 1 10 0 Z M10 8.2 h0.05 M6 15.8 L9.4 10.6"),
        ["cloud"] = ("M6 15.5 C2.5 15.5 2 11 5 10.3 C5.2 6 11 5 12.6 8.6 C16.5 7.8 18.5 11.5 16.8 14 C16.2 15 15.3 15.5 14 15.5 Z", "M6 15.5 C2.5 15.5 2 11 5 10.3 C5.2 6 11 5 12.6 8.6 C16.5 7.8 18.5 11.5 16.8 14 C16.2 15 15.3 15.5 14 15.5 Z"),
        ["power"] = ("M11.5 2 L4.5 11.5 H9.5 L8.5 18 L15.5 8.5 H10.5 Z", "M11.5 2 L4.5 11.5 H9.5 L8.5 18 L15.5 8.5 H10.5 Z"),
        ["fan"] = ("", "M11.6 10 a1.6 1.6 0 1 1 -3.2 0 a1.6 1.6 0 1 1 3.2 0 Z M10 8.4 C8 5.5 9.5 2.5 12 3 C14 3.5 13 7 11.2 8.9 M11.6 10 C14.5 8 17.5 9.5 17 12 C16.5 14 13 13 11.1 11.2 M10 11.6 C12 14.5 10.5 17.5 8 17 C6 16.5 7 13 8.8 11.1 M8.4 10 C5.5 12 2.5 10.5 3 8 C3.5 6 7 7 8.9 8.8"),
        ["more"] = ("", "M7.5 5 H17 M7.5 10 H17 M7.5 15 H17 M3.5 5 h0.05 M3.5 10 h0.05 M3.5 15 h0.05"),
    };

    private static readonly Dictionary<string, Geometry> Cache = [];

    public static Geometry Parse(string path)
    {
        if (path.Length == 0) return Geometry.Empty;
        if (Cache.TryGetValue(path, out Geometry? g)) return g;
        g = Geometry.Parse(path);
        g.Freeze();
        return Cache[path] = g;
    }

    public static (Geometry Fill, Geometry Line) Get(string id) => Data.TryGetValue(id, out var d) ? (Parse(d.Fill), Parse(d.Line)) : (Geometry.Empty, Geometry.Empty);
}
