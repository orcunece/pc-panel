using System.Windows.Media;
using PcPanel.Core;

namespace PcPanel;

/// <summary>Ready-made brushes and sizes for one set of settings. Colors are corrected to stay readable.</summary>
internal sealed class Look
{
    private readonly Settings settings;
    private readonly Rgb background;

    public Theme Theme { get; }
    public double Size { get; }
    public FontFamily Font { get; }
    public bool Light { get; }
    public Brush Panel { get; }
    public Brush Solid { get; }
    public Brush Text { get; }
    public Brush Dim { get; }
    public Brush Line { get; }
    public Brush Track { get; }
    /// <summary>For what is left over: a gray clearly apart from the colors of the named parts.</summary>
    public Brush Rest { get; }
    public Brush Hover { get; }
    public Brush Amber { get; }
    public Brush Red { get; }
    public Brush AmberBack { get; }
    public Brush RedBack { get; }
    public Brush Sun { get; }
    public Brush Cloud { get; }
    public Brush Rain { get; }
    public Brush Good { get; }

    public Look(Settings s, double fontSize)
    {
        settings = s;
        Size = fontSize;
        Theme = Themes.Get(s.Theme);
        Font = new FontFamily(s.Font == "Segoe UI" ? "Segoe UI Variable Text, Segoe UI, Arial" : s.Font + ", Segoe UI, Arial");
        background = Rgb.Parse(s.Background);
        Light = background.Luminance > 0.18;
        Theme ink = Light == (s.Theme == "Daylight") ? Theme : Themes.Get(Light ? "Daylight" : "Dusk");
        Rgb text = Rgb.Parse(ink.Text).ReadableOn(background, 7);
        // The more the wallpaper shows through, the stronger the secondary text.
        Rgb dim = Rgb.Parse(ink.Dim).ReadableOn(background, 4.5).Mix(text, (100 - s.Opacity) / 25.0 * 0.6);
        Rgb amber = Rgb.Parse(Light ? "#8f5200" : "#ffb64d").ReadableOn(background, 4.5), red = Rgb.Parse(Light ? "#b3261e" : "#ff7f70").ReadableOn(background, 4.5);
        Panel = Make(background, s.Opacity / 100.0);
        Solid = Make(background);
        (Text, Dim) = (Make(text), Make(dim));
        (Line, Track) = (Make(background.Mix(text, 0.2)), Make(background.Mix(text, 0.18)));
        Rest = Make(background.Mix(text, Light ? 0.5 : 0.42));
        Hover = Make(text, 0.12);
        (Amber, Red) = (Make(amber), Make(red));
        (AmberBack, RedBack) = (Make(background.Mix(amber, 0.17)), Make(background.Mix(red, 0.2)));
        Sun = Make(Rgb.Parse(Light ? "#c27a08" : "#ffd071"));
        Cloud = Make(Rgb.Parse(Light ? "#6b7b92" : "#d9dfec"));
        Rain = Make(Rgb.Parse(Light ? "#1c5fae" : "#8fc3ff"));
        Good = Make(Rgb.Parse(Light ? "#2c9a57" : "#8fdcae"));
    }

    public double Em(double factor) => Math.Round(Size * factor * 2) / 2;

    public Brush Of(string key) => Make(Rgb.Parse(settings.Colors[key]).ReadableOn(background, 4.5));

    public Brush For(Level level, Brush normal) => level switch { Level.Red => Red, Level.Amber => Amber, _ => normal };

    public Brush BackFor(Level level) => level switch { Level.Red => RedBack, Level.Amber => AmberBack, _ => Brushes.Transparent };

    public static SolidColorBrush Make(Rgb c, double opacity = 1)
    {
        var b = new SolidColorBrush(Color.FromArgb((byte)Math.Round(opacity * 255), c.R, c.G, c.B));
        b.Freeze();
        return b;
    }

    public static SolidColorBrush Make(string hex) => Make(Rgb.Parse(hex));

    public static Brush Fade(Brush brush, double opacity)
    {
        Brush b = brush.Clone();
        b.Opacity = opacity;
        b.Freeze();
        return b;
    }
}
