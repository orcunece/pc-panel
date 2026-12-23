namespace PcPanel.Core;

/// <summary>
/// The colors of the settings, the menus and the tool tips. They follow the theme of the panel: Back is the page, Rail the
/// list of pages beside it, Field a button or a list, On the chosen part of a switch.
/// </summary>
public sealed record Skin(Rgb Rail, Rgb Back, Rgb Ink, Rgb Dim, Rgb Line, Rgb Field, Rgb Edge, Rgb Picked, Rgb On, Rgb OnInk, Rgb Good, Rgb Yellow, Rgb Red, bool Light)
{
    private static readonly Rgb Black = Rgb.Parse("#16191b");

    public static Skin Of(Theme t)
    {
        Rgb ink = Rgb.Parse(t.Ink);
        // On a middle gray no letters are easy to read: then the ground moves away from them. Fields are a little closer to the letters.
        Rgb rail = Rgb.Parse(t.Ground).ReadableOn(ink, 7), back = Rgb.Parse(t.Card).ReadableOn(ink, t.Light ? 7 : 8.5);
        // A theme with a color of its own shows it on what is chosen; the others use their strongest neutral color.
        Rgb on = Rgb.Parse(t.Icon != t.Dim ? t.Icon : t.Light ? t.Fill : t.Ink);
        Rgb field = t.Light ? Rgb.White : back.Mix(ink, 0.06), picked = t.Light ? back : field;
        // Quiet text becomes stronger until it can be read everywhere.
        Rgb dim = Rgb.Parse(t.Dim);
        for (int i = 1; i <= 10 && new[] { rail, back, field, picked }.Any(under => dim.Contrast(under) < 4.4); i++) dim = Rgb.Parse(t.Dim).Mix(ink, i / 10.0);
        return new Skin(rail, back, ink, dim, back.Mix(ink, t.Light ? 0.15 : 0.1), field, field.Mix(ink, 0.3).ReadableOn(field, 3).ReadableOn(back, 3), picked,
            on, Black.Contrast(on) > Rgb.White.Contrast(on) ? Black : Rgb.White, Rgb.Parse(t.Light ? "#1d8a4f" : "#7fd39a"), Rgb.Parse(t.Yellow), Rgb.Parse(t.Red), t.Light);
    }
}
