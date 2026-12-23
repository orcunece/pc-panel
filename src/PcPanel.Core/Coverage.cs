namespace PcPanel.Core;

public static class Coverage
{
    /// <summary>True when the rectangles together hide every pixel of the target.</summary>
    public static bool Hides(PixelRect target, IEnumerable<PixelRect> above)
    {
        List<PixelRect> open = [target];
        foreach (PixelRect cover in above)
        {
            var left = new List<PixelRect>();
            foreach (PixelRect r in open)
            {
                int l = Math.Max(r.Left, cover.Left), t = Math.Max(r.Top, cover.Top), e = Math.Min(r.Right, cover.Right), b = Math.Min(r.Bottom, cover.Bottom);
                if (l >= e || t >= b) { left.Add(r); continue; }
                // What stays open around the covered part: above, below, left and right of it.
                if (r.Top < t) left.Add(r with { Bottom = t });
                if (b < r.Bottom) left.Add(r with { Top = b });
                if (r.Left < l) left.Add(new(r.Left, t, l, b));
                if (e < r.Right) left.Add(new(e, t, r.Right, b));
            }
            open = left;
            if (open.Count == 0) return true;
            // Many small windows: rather draw than calculate.
            if (open.Count > 200) return false;
        }
        return false;
    }
}
