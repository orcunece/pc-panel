using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using PcPanel.Core;

namespace PcPanel;

/// <summary>A row that can be clicked: no border, a soft background under the mouse.</summary>
internal sealed class Hit : ButtonBase
{
    private static readonly ControlTemplate Plain = MakeTemplate();
    private readonly Look look;
    private Brush normal = Brushes.Transparent;

    public Brush Normal { get => normal; set { normal = value; Paint(); } }

    public Hit(Look look, UIElement content, string name, Action? run)
    {
        this.look = look;
        Template = Plain;
        Content = content;
        Focusable = false;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        IsEnabled = run is not null;
        Cursor = run is null ? null : Cursors.Hand;
        if (name.Length > 0) { AutomationProperties.SetName(this, name); if (run is not null) ToolTip = name; }
        if (run is not null) Click += (_, e) => { e.Handled = true; run(); };
        IsMouseDirectlyOverChanged += (_, _) => Paint();
        Paint();
    }

    protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); Paint(); }
    protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); Paint(); }

    private void Paint() => Background = IsMouseOver && IsEnabled ? look.Hover : normal;

    private static ControlTemplate MakeTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        border.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        var t = new ControlTemplate(typeof(Hit)) { VisualTree = border };
        t.Seal();
        return t;
    }
}

/// <summary>Draws icon paths scaled from their own grid, with an even line width.</summary>
internal sealed class Glyph : FrameworkElement
{
    private readonly double gridWidth, gridHeight, stroke;
    private readonly List<(Geometry Shape, Func<Brush?> Fill, Func<Brush?> Line)> parts = [];

    public Glyph(double width, double height, double gridWidth, double gridHeight, double stroke = 1.5)
    {
        (Width, Height, this.gridWidth, this.gridHeight, this.stroke) = (width, height, gridWidth, gridHeight, stroke);
        VerticalAlignment = VerticalAlignment.Center;
        IsHitTestVisible = false;
    }

    public Glyph Add(string path, Func<Brush?>? fill, Func<Brush?>? line) => Add(Icons.Parse(path), fill, line);

    public Glyph Add(Geometry shape, Func<Brush?>? fill, Func<Brush?>? line)
    {
        parts.Add((shape, fill ?? (() => null), line ?? (() => null)));
        return this;
    }

    public void Clear() => parts.Clear();

    protected override void OnRender(DrawingContext dc)
    {
        double k = Math.Min(ActualWidth / gridWidth, ActualHeight / gridHeight);
        dc.PushTransform(new TranslateTransform((ActualWidth - gridWidth * k) / 2, (ActualHeight - gridHeight * k) / 2));
        dc.PushTransform(new ScaleTransform(k, k));
        foreach ((Geometry shape, Func<Brush?> fill, Func<Brush?> line) in parts)
        {
            Pen? pen = line() is Brush b ? new Pen(b, stroke) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round } : null;
            dc.DrawGeometry(fill(), pen, shape);
        }
        dc.Pop();
        dc.Pop();
    }
}

/// <summary>One minute of values. With a second history the first goes up and the second down from the middle, each with its own scale.</summary>
internal sealed class Graph : FrameworkElement
{
    private readonly Look look;
    private readonly GraphStyle style;
    private readonly History up;
    private readonly History? down;
    private readonly Brush upBrush, downBrush;
    private readonly Func<int, string> read;
    private readonly Func<string> peak;
    private int? hover;
    private const double Floor = 100 * 1024;

    public Graph(Look look, GraphStyle style, History up, Brush upBrush, History? down, Brush? downBrush, Func<int, string> read, Func<string> peak)
    {
        (this.look, this.style, this.up, this.upBrush, this.down, this.downBrush, this.read, this.peak) = (look, style, up, upBrush, down, downBrush ?? upBrush, read, peak);
        ClipToBounds = false;
        SnapsToDevicePixels = true;
        MouseMove += (_, e) => SetHover((int)Math.Round(e.GetPosition(this).X / Math.Max(1, ActualWidth) * (History.Length - 1)));
        MouseLeave += (_, _) => SetHover(null);
    }

    private void SetHover(int? i)
    {
        int? next = i is int v ? Math.Clamp(v, 0, History.Length - 1) : null;
        if (next == hover) return;
        hover = next;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
        if (down is null) Trace(dc, up, upBrush, h, h / 100);
        else
        {
            // Each direction fills its own half: with one common scale a short download peak makes a
            // steady upload look like zero. The floor keeps idle traffic flat.
            double Scale(History x) => h * 0.46 / Math.Max(Floor, x.Peak);
            Trace(dc, up, upBrush, h / 2, Scale(up));
            Trace(dc, down, downBrush, h / 2, -Scale(down));
            dc.DrawLine(Thin(look.Dim), new Point(0, h / 2), new Point(w, h / 2));
        }
        if (hover is not int i) return;
        double x = X(i, w);
        dc.DrawLine(Thin(look.Text), new Point(x, 0), new Point(x, h));
        int ago = History.Length - 1 - i;
        Label(this, look, dc, read(i) + ", " + (ago == 0 ? Texts.T("now") : string.Format(Texts.T("{0} s ago"), ago)), 0, w);
        if (peak() is { Length: > 0 } top) Label(this, look, dc, top, 1, w);
    }

    internal static Pen Thin(Brush b) { var p = new Pen(b, 1); p.Freeze(); return p; }
    internal static double X(double i, double w) => i * w / (History.Length - 1);

    internal static void Label(Visual at, Look look, DrawingContext dc, string text, double side, double w)
    {
        var t = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(look.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), look.Em(0.9), look.Text, VisualTreeHelper.GetDpi(at).PixelsPerDip);
        double x = side * (w - t.Width - 10);
        dc.DrawRoundedRectangle(look.Track, null, new Rect(x, -6, t.Width + 10, t.Height + 2), 4, 4);
        dc.DrawText(t, new Point(x + 5, -5));
    }

    private void Trace(DrawingContext dc, History history, Brush brush, double zero, double scale)
    {
        IReadOnlyList<double?> v = history.Values;
        double w = ActualWidth;
        if (style == GraphStyle.Bars)
        {
            double step = w / History.Length;
            Brush fill = Look.Fade(brush, 0.85);
            for (int i = 0; i < v.Count; i++)
                if (v[i] is double b && b * Math.Abs(scale) >= 0.3) dc.DrawRectangle(fill, null, new Rect(new Point(i * step, zero), new Point(i * step + step * 0.72, zero - b * scale)));
            return;
        }
        var pen = new Pen(brush, 1.8) { LineJoin = PenLineJoin.Round };
        pen.Freeze();
        Brush area = Look.Fade(brush, 0.22);
        for (int start = 0; start < v.Count; start++)
        {
            if (v[start] is null) continue;
            int end = start;
            while (end + 1 < v.Count && v[end + 1] is not null) end++;
            var line = new StreamGeometry();
            using (StreamGeometryContext c = line.Open())
            {
                c.BeginFigure(new Point(X(start, w), zero - v[start]!.Value * scale), false, false);
                for (int i = start + 1; i <= end; i++) c.LineTo(new Point(X(i, w), zero - v[i]!.Value * scale), true, true);
                if (start == end) c.LineTo(new Point(X(start, w) + 1, zero - v[start]!.Value * scale), true, true);
            }
            line.Freeze();
            if (style == GraphStyle.Area)
            {
                var fill = new StreamGeometry();
                using (StreamGeometryContext c = fill.Open())
                {
                    c.BeginFigure(new Point(X(start, w), zero), true, true);
                    for (int i = start; i <= end; i++) c.LineTo(new Point(X(i, w), zero - v[i]!.Value * scale), false, false);
                    c.LineTo(new Point(X(end, w), zero), false, false);
                }
                fill.Freeze();
                dc.DrawGeometry(area, null, fill);
            }
            dc.DrawGeometry(null, pen, line);
            start = end;
        }
    }
}

/// <summary>One minute of parts on top of each other; the upper edge is the whole.</summary>
internal sealed class PartsGraph : FrameworkElement
{
    private readonly Look look;
    private readonly (History Values, Brush Color)[] parts;
    private readonly Func<int, string> read;
    private int? hover;
    /// <summary>A PC that does nothing stays low instead of filling the graph.</summary>
    private const double Floor = 30;

    public PartsGraph(Look look, (History, Brush)[] parts, Func<int, string> read)
    {
        (this.look, this.parts, this.read) = (look, parts, read);
        SnapsToDevicePixels = true;
        MouseMove += (_, e) => SetHover(Math.Clamp((int)Math.Round(e.GetPosition(this).X / Math.Max(1, ActualWidth) * (History.Length - 1)), 0, History.Length - 1));
        MouseLeave += (_, _) => SetHover(null);
    }

    private void SetHover(int? next)
    {
        if (next == hover) return;
        hover = next;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
        const int n = History.Length;
        // A second without all parts is a gap: a missing part must not look like less power.
        bool Has(int i) => parts.All(p => p.Values.Values[i] is not null);
        double Sum(int i, int count) => parts.Take(count).Sum(p => p.Values.Values[i] ?? 0);
        double scale = h / (Math.Max(Floor, Enumerable.Range(0, n).Where(Has).Select(i => Sum(i, parts.Length)).DefaultIfEmpty(0).Max()) * 1.05);
        for (int start = 0; start < n; start++)
        {
            if (!Has(start)) continue;
            int end = start;
            while (end + 1 < n && Has(end + 1)) end++;
            for (int k = 0; k < parts.Length; k++)
            {
                Point At(int i, int count) => new(Graph.X(i, w), h - Sum(i, count) * scale);
                var fill = new StreamGeometry();
                using (StreamGeometryContext c = fill.Open())
                {
                    c.BeginFigure(At(start, k), true, true);
                    for (int i = start; i <= end; i++) c.LineTo(At(i, k + 1), false, false);
                    for (int i = end; i >= start; i--) c.LineTo(At(i, k), false, false);
                }
                var top = new StreamGeometry();
                using (StreamGeometryContext c = top.Open())
                {
                    c.BeginFigure(At(start, k + 1), false, false);
                    for (int i = start + 1; i <= end; i++) c.LineTo(At(i, k + 1), true, true);
                }
                fill.Freeze();
                top.Freeze();
                dc.DrawGeometry(Look.Fade(parts[k].Color, 0.3), null, fill);
                dc.DrawGeometry(null, new Pen(parts[k].Color, 1.6) { LineJoin = PenLineJoin.Round }, top);
            }
            start = end;
        }
        if (hover is not int at) return;
        dc.DrawLine(Graph.Thin(look.Text), new Point(Graph.X(at, w), 0), new Point(Graph.X(at, w), h));
        int ago = n - 1 - at;
        Graph.Label(this, look, dc, read(at) + ", " + (ago == 0 ? Texts.T("now") : string.Format(Texts.T("{0} s ago"), ago)), 0, w);
    }
}

/// <summary>A thin bar for used space.</summary>
internal sealed class Bar : FrameworkElement
{
    private readonly Look look;
    private double? percent;
    private Brush brush = Brushes.Transparent;

    public Bar(Look look) { this.look = look; Height = 6; VerticalAlignment = VerticalAlignment.Center; IsHitTestVisible = false; }

    public void Set(double? value, Brush color)
    {
        if (value == percent && ReferenceEquals(color, brush)) return;
        (percent, brush) = (value, color);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth;
        if (percent is not double p)
        {
            dc.DrawRoundedRectangle(null, new Pen(look.Dim, 1) { DashStyle = new DashStyle([3, 3], 0) }, new Rect(0.5, 0.5, Math.Max(0, w - 1), 5), 2.5, 2.5);
            return;
        }
        dc.DrawRoundedRectangle(look.Track, null, new Rect(0, 0, w, 6), 3, 3);
        double used = w * Math.Clamp(p, 0, 100) / 100;
        if (used > 0.5) dc.DrawRoundedRectangle(brush, null, new Rect(0, 0, Math.Max(used, 3), 6), 3, 3);
    }
}
