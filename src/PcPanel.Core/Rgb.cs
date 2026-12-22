using System.Globalization;

namespace PcPanel.Core;

/// <summary>A color with the contrast math the panel needs to stay readable on any background.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static readonly Rgb White = new(255, 255, 255), Black = new(0, 0, 0);

    public static Rgb Parse(string hex) => TryParse(hex, out Rgb c) ? c : throw new FormatException($"Not a color: {hex}");

    public static bool TryParse(string? hex, out Rgb color)
    {
        color = default;
        if (hex is not { Length: 7 } || hex[0] != '#' || !int.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int v)) return false;
        color = new((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }

    public override string ToString() => $"#{R:x2}{G:x2}{B:x2}";

    public Rgb Mix(Rgb other, double share)
    {
        double k = Math.Clamp(share, 0, 1);
        byte M(byte a, byte b) => (byte)Math.Round(a + (b - a) * k);
        return new(M(R, other.R), M(G, other.G), M(B, other.B));
    }

    public double Luminance
    {
        get
        {
            static double L(byte v) { double n = v / 255.0; return n <= 0.03928 ? n / 12.92 : Math.Pow((n + 0.055) / 1.055, 2.4); }
            return 0.2126 * L(R) + 0.7152 * L(G) + 0.0722 * L(B);
        }
    }

    public double Contrast(Rgb other)
    {
        double a = Luminance, b = other.Luminance;
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    /// <summary>Moves the color toward white or black until it has the wanted contrast on the background.</summary>
    public Rgb ReadableOn(Rgb background, double contrast)
    {
        Rgb target = White.Contrast(background) > Black.Contrast(background) ? White : Black;
        for (int i = 0; i < 10; i++)
        {
            Rgb c = Mix(target, i / 10.0);
            if (c.Contrast(background) >= contrast) return c;
        }
        return target;
    }
}
