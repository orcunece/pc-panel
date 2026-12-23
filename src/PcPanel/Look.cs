using System.Windows;
using System.Windows.Media;
using PcPanel.Core;

namespace PcPanel;

/// <summary>Ready-made brushes and sizes for one set of settings. Sizes are those of the design, drawn for font size 15.</summary>
internal sealed class Look
{
    /// <summary>The font that comes with the program, and those of Windows for letters it does not have.</summary>
    public static readonly FontFamily Shipped = new(new Uri("pack://application:,,,/"), "./Fonts/#Sofia Sans, Segoe UI, Arial");

    public Theme Theme { get; }
    public double Size { get; }
    public FontFamily Font { get; }
    public Brush Ground { get; }
    public Brush Card { get; }
    public Brush CardHover { get; }
    public Brush Text { get; }
    public Brush Dim { get; }
    public Brush Track { get; }
    public Brush Fill { get; }
    public Brush Plot { get; }
    public Brush Soft { get; }
    /// <summary>Used memory without a name: between the named parts and the free part.</summary>
    public Brush Others { get; }
    public Brush PlotFill { get; }
    public Brush Icon { get; }
    public Brush Down { get; }
    public Brush Up { get; }
    public Brush Hover { get; }
    public Brush Yellow { get; }
    public Brush Red { get; }
    public Brush YellowBack { get; }
    public Brush YellowInk { get; }
    public Brush RedBack { get; }
    public Brush RedInk { get; }
    public Brush Sun { get; }
    public Brush Cloud { get; }
    public Pen LinePen { get; }
    public Pen Marker { get; }

    public Look(Settings s, double fontSize)
    {
        Size = fontSize;
        Theme = Themes.Get(s.Theme).On(s.Background);
        Font = s.Font switch { "Sofia Sans" => Shipped, "Segoe UI" => new FontFamily("Segoe UI Variable Text, Segoe UI, Arial"), _ => new FontFamily(s.Font + ", Segoe UI, Arial") };
        Rgb card = Rgb.Parse(Theme.Card), ink = Rgb.Parse(Theme.Ink);
        double solid = s.Opacity / 100.0;
        // An own color is moved until it can be read; the colors of the themes stay as they were approved.
        Rgb Own(string key) => s.Colors.TryGetValue(key, out string? c) ? Rgb.Parse(c).ReadableOn(card, key == "line" ? 3 : 4.5) : Rgb.Parse(Themes.ColorOf(Theme, key));
        Ground = Make(Rgb.Parse(Theme.Ground), solid);
        // The cards hold the numbers: they stay easy to read when the ground is nearly gone.
        double cards = Math.Max(solid, 0.75);
        Card = Make(card, cards);
        CardHover = Make(card.Mix(ink, 0.06), cards);
        Text = Make(ink);
        // The more the wallpaper shows through, the stronger the quiet text.
        Dim = Make(Rgb.Parse(Theme.Dim).Mix(ink, Math.Max(0, 94 - s.Opacity) / 19.0 * 0.3));
        (Track, Fill, Plot, Soft, PlotFill) = (Make(Theme.Track), Make(Theme.Fill), Make(Theme.Plot), Make(Theme.Soft), Make(Theme.PlotFill));
        Others = Make(Rgb.Parse(Theme.Track).Mix(Rgb.Parse(Theme.Soft), 0.55));
        Icon = Make(Theme.Icon);
        (Down, Up) = (Make(Own("down")), Make(Own("up")));
        Hover = Make(ink, 0.1);
        (Yellow, Red) = (Make(Theme.Yellow), Make(Theme.Red));
        (YellowBack, YellowInk, RedBack, RedInk) = (Make(Theme.YellowBack), Make(Theme.YellowInk), Make(Theme.RedBack), Make(Theme.RedInk));
        (Sun, Cloud) = (Make(Theme.Sun), Make(Theme.Cloud));
        LinePen = Pen(Make(Own("line")), U(1.6));
        Marker = Pen(Text, 1);
    }

    /// <summary>A length of the design at this font size.</summary>
    public double U(double design) => Math.Round(design * Size / 15 * 2) / 2;

    /// <summary>A font size: not rounded, so letters keep their proportions.</summary>
    public double Letters(double design) => design * Size / 15;

    /// <summary>Space under the letters' base line in a line of this height.</summary>
    public double Below(double line) => line * (1 - Math.Clamp(Font.Baseline / Font.LineSpacing, 0.5, 0.95));

    public Brush For(Level level, Brush normal) => level switch { Level.Red => Red, Level.Amber => Yellow, _ => normal };

    public static Pen Pen(Brush brush, double width)
    {
        var p = new Pen(brush, width) { LineJoin = PenLineJoin.Round };
        p.Freeze();
        return p;
    }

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
