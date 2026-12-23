namespace PcPanel.Core;

/// <summary>A rectangle in physical screen pixels.</summary>
public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
}

public enum ScreenEdge { Right, Left }

public static class Placement
{
    /// <summary>
    /// Places the panel at a screen edge inside the work area (screen without the taskbar).
    /// Sizes are in device independent units; the result is in physical pixels.
    /// </summary>
    public static PixelRect Compute(PixelRect workArea, double scale, double width, double height, double margin, ScreenEdge edge, double? topMargin = null)
    {
        if (scale <= 0) throw new ArgumentOutOfRangeException(nameof(scale));
        int gap = (int)Math.Round(margin * scale);
        int w = Math.Min((int)Math.Round(width * scale), Math.Max(1, workArea.Width - 2 * gap));
        int topGap = Math.Clamp((int)Math.Round((topMargin ?? margin) * scale), 0, Math.Max(0, workArea.Height / 2));
        int h = Math.Min((int)Math.Round(height * scale), Math.Max(1, workArea.Height - topGap - gap));
        int left = edge == ScreenEdge.Right ? workArea.Right - gap - w : workArea.Left + gap;
        int top = workArea.Top + topGap;
        return new PixelRect(left, top, left + w, top + h);
    }

    /// <summary>The chosen display when it is on, otherwise the main one.</summary>
    /// <returns>Place in the list; -1 for an empty one.</returns>
    public static int Choose(IReadOnlyList<(string Id, bool Main)> displays, string wanted)
    {
        int main = -1;
        for (int i = 0; i < displays.Count; i++)
        {
            if (wanted.Length > 0 && string.Equals(displays[i].Id, wanted, StringComparison.OrdinalIgnoreCase)) return i;
            if (displays[i].Main || main < 0) main = displays[i].Main ? i : 0;
        }
        return main;
    }

    /// <summary>The largest panel height that fits, in device independent units.</summary>
    public static double MaxHeight(PixelRect workArea, double scale, double margin, double? topMargin = null) =>
        Math.Max(1, workArea.Height / scale - margin - Math.Clamp(topMargin ?? margin, 0, workArea.Height / scale / 2));
}
