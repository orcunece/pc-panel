namespace PcPanel.Core;

/// <summary>
/// The colors of the panel. One neutral color for all sections: color is kept for warnings, download and upload.
/// Fill, Plot and Soft are the first, second and third part of a bar; Line and PlotFill belong to thin graphs.
/// </summary>
public sealed record Theme(string Name, string Ground, string Card, string Ink, string Dim, string Track, string Fill, string Plot, string Soft, string Line, string PlotFill, string Icon,
    string Down, string Up, string Sun, string Cloud, string Yellow, string Red, string RedBack)
{
    // Both banners look the same in every theme, only the red one is a little darker on a light ground.
    public string YellowBack => "#ffd84a";
    public string YellowInk => "#231d00";
    public string RedInk => "#ffffff";

    public bool Light => Rgb.Parse(Ground).Luminance > 0.18;

    /// <summary>The same theme on a ground of the person's own choice: all other colors follow it and stay readable.</summary>
    public Theme On(string? ground)
    {
        if (!Rgb.TryParse(ground, out Rgb own) || own.ToString() == Ground) return this;
        Theme near = own.Luminance > 0.18 == Light ? this : Themes.Get(Light ? "Graphite" : "Daylight");
        Rgb card = own.Mix(near.Light ? Rgb.White : Rgb.Parse(near.Ink), near.Light ? 0.6 : 0.055);
        Rgb ink = Rgb.Parse(near.Ink).ReadableOn(card, 7);
        string Mixed(double share) => card.Mix(ink, share).ToString();
        string Clear(string color) => Rgb.Parse(color).ReadableOn(card, 4.5).ToString();
        string icon = near.Icon == near.Dim ? Clear(near.Dim) : Clear(near.Icon);
        return near with
        {
            Name = Name, Ground = own.ToString(), Card = card.ToString(), Ink = ink.ToString(), Dim = Clear(near.Dim), Track = Mixed(0.13), Fill = Mixed(0.92), Plot = Mixed(0.52), Soft = Mixed(0.28),
            Line = near.Line == near.Plot ? Mixed(0.52) : Clear(near.Line), PlotFill = Mixed(0.1), Icon = icon, Down = Clear(near.Down), Up = Clear(near.Up), Yellow = Clear(near.Yellow), Red = Clear(near.Red),
        };
    }
}

public static class Themes
{
    /// <summary>Colors a person can change one by one.</summary>
    public static readonly string[] ColorKeys = ["line", "down", "up"];

    private static readonly Theme[] All =
    [
        new("Graphite", "#141618", "#1f2225", "#f1f3f3", "#a7adb0", "#373c40", "#dfe4e5", "#8c969b", "#565d62", "#8c969b", "#343a3e", "#a7adb0", "#5cc8ff", "#d2e86b", "#ffc94d", "#c9d1d5", "#ffd84a", "#ff6a5c", "#d92f22"),
        new("Dusk", "#1f1926", "#2c2435", "#f5f0f5", "#b8abba", "#453a50", "#eadfe8", "#a895ae", "#6b5d75", "#a895ae", "#41364b", "#b8abba", "#5cc8ff", "#d2e86b", "#ffc94d", "#d3c8d6", "#ffd84a", "#ff6a5c", "#d92f22"),
        new("Anthracite", "#24282b", "#303539", "#f6f4f1", "#b3b8ba", "#474e53", "#eceae6", "#99a1a5", "#666e73", "#ff9238", "#443f3b", "#ff9238", "#5cc8ff", "#d2e86b", "#ffc94d", "#d3d8da", "#ffd84a", "#ff6a5c", "#d92f22"),
        new("Daylight", "#dfe3e4", "#f8f9f9", "#16191b", "#596165", "#d5dadc", "#2a3033", "#5d686d", "#9aa3a7", "#5d686d", "#dde2e4", "#596165", "#0a6fb8", "#6b7d00", "#e39a00", "#8b979d", "#8a6100", "#c4281c", "#c4281c"),
    ];

    public static IEnumerable<string> Names => All.Select(t => t.Name);

    public static Theme Get(string name) => All.FirstOrDefault(t => t.Name == name) ?? All[0];

    /// <summary>The value of a theme for a color key.</summary>
    public static string ColorOf(Theme t, string key) => key switch { "down" => t.Down, "up" => t.Up, _ => t.Line };
}
