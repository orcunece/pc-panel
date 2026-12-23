using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using PcPanel.Core;

namespace PcPanel;

/// <summary>A row or a card that can be clicked: no border, a soft background under the mouse.</summary>
internal sealed class Hit : ButtonBase
{
    public static readonly DependencyProperty CornerProperty = DependencyProperty.Register(nameof(Corner), typeof(CornerRadius), typeof(Hit), new PropertyMetadata(new CornerRadius(6)));
    private static readonly ControlTemplate Plain = MakeTemplate();
    private readonly bool active;
    private Brush normal = Brushes.Transparent;

    public CornerRadius Corner { get => (CornerRadius)GetValue(CornerProperty); set => SetValue(CornerProperty, value); }
    public Brush Normal { get => normal; set { normal = value; Paint(); } }
    /// <summary>Background under the mouse.</summary>
    public Brush Over { get; set; }
    /// <summary>What a click does, for the menu of the right mouse button; empty when there is nothing to say.</summary>
    public string Does { get; set; } = "";
    public Action? Run { get; }

    public Hit(Look look, UIElement content, string name, Action? run)
    {
        Over = look.Hover;
        Template = Plain;
        Content = content;
        Focusable = false;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        // Without a click it stays enabled: graphs and tabs inside still need the mouse.
        active = run is not null;
        Cursor = run is null ? null : Cursors.Hand;
        // No tool tip: it would cover what the person wants to read. The arrow beside the title and the menu say it.
        (Run, Does) = (run, name);
        if (name.Length > 0) AutomationProperties.SetName(this, name);
        if (run is not null) Click += (_, e) => { e.Handled = true; run(); };
        Paint();
    }

    protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); Paint(); }
    protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); Paint(); }

    private void Paint() => Background = IsMouseOver && active ? Over : normal;

    private static ControlTemplate MakeTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new TemplateBindingExtension(CornerProperty));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(PaddingProperty));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        border.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        var t = new ControlTemplate(typeof(Hit)) { VisualTree = border };
        t.Seal();
        return t;
    }
}

/// <summary>Tool tips with words that stand nowhere else. They open outside the panel, beside their row, and never over a graph.</summary>
internal static class Tips
{
    private const int Delay = 700, Long = 20_000;
    private const double Gap = 10, HalfHeight = 15;

    /// <param name="panel">The whole panel: the tip opens beside it.</param>
    /// <param name="left">On the left side of the panel, when that stands at the right edge of the display.</param>
    /// <param name="text">Asked when the tip is about to open. Null: nothing to say now.</param>
    public static void Set(FrameworkElement e, FrameworkElement panel, bool left, Func<string?> text)
    {
        e.ToolTip = "";
        ToolTipService.SetInitialShowDelay(e, Delay);
        // Without this the next tip would come at once while the mouse goes down a list.
        ToolTipService.SetBetweenShowDelay(e, 0);
        ToolTipService.SetShowDuration(e, Long);
        ToolTipService.SetPlacementTarget(e, panel);
        ToolTipService.SetPlacement(e, left ? PlacementMode.Left : PlacementMode.Right);
        ToolTipService.SetHorizontalOffset(e, left ? -Gap : Gap);
        e.ToolTipOpening += (_, open) =>
        {
            string? now = Mouse.DirectlyOver is Plot ? null : text();
            if (string.IsNullOrEmpty(now) || !panel.IsAncestorOf(e)) { open.Handled = true; return; }
            // A long one gets a second line: beside the panel there may be little room.
            e.ToolTip = new TextBlock { Text = now, TextWrapping = TextWrapping.Wrap, MaxWidth = 340 };
            ToolTipService.SetVerticalOffset(e, e.TranslatePoint(new Point(0, e.ActualHeight / 2), panel).Y - HalfHeight);
        };
    }

    /// <summary>The end of the text is missing because there was no room.</summary>
    public static bool IsCut(TextBlock t)
    {
        var whole = new TextBlock { Text = t.Text, FontFamily = t.FontFamily, FontSize = t.FontSize, FontWeight = t.FontWeight, FontStretch = t.FontStretch };
        TextOptions.SetTextFormattingMode(whole, TextOptions.GetTextFormattingMode(t));
        System.Windows.Documents.Typography.SetNumeralAlignment(whole, System.Windows.Documents.Typography.GetNumeralAlignment(t));
        whole.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return whole.DesiredSize.Width > t.ActualWidth + 1;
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

/// <summary>
/// Base of all graphs. Every second they compare what they would draw with what stands there, and draw only when it
/// differs: a graph of an idle disk costs nothing.
/// </summary>
internal abstract class Plot : FrameworkElement
{
    protected readonly Look Look;
    protected readonly bool Solid;
    private readonly bool labels;
    private int[] drawn = [];
    private int? hover;

    protected Plot(Look look, GraphStyle style, bool labels)
    {
        (Look, Solid, this.labels) = (look, style == GraphStyle.Solid, labels);
        if (!labels) { IsHitTestVisible = false; return; }
        MouseMove += (_, e) =>
        {
            double at = e.GetPosition(this).X / Math.Max(1, ActualWidth);
            SetHover(Math.Clamp((int)(Solid ? Math.Floor(at * History.Length) : Math.Round(at * (History.Length - 1))), 0, History.Length - 1));
        };
        MouseLeave += (_, _) => SetHover(null);
    }

    /// <summary>Everything the picture depends on, in tenths of a unit.</summary>
    protected abstract IEnumerable<int> State();
    protected abstract void Draw(DrawingContext dc, double w, double h);
    protected virtual string Read(int second) => "";
    protected virtual string Top() => "";

    public void Refresh()
    {
        int[] now = [.. State()];
        if (hover is null && now.AsSpan().SequenceEqual(drawn)) return;
        drawn = now;
        InvalidateVisual();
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
        Draw(dc, w, h);
        if (!labels || hover is not int i) return;
        double x = Solid ? (i + 0.5) * w / History.Length : i * w / (History.Length - 1);
        dc.DrawLine(Look.Marker, new Point(x, 0), new Point(x, h));
        int ago = History.Length - 1 - i;
        Label(dc, Read(i) + ", " + (ago == 0 ? Texts.T("now") : string.Format(Texts.T("{0} s ago"), ago)), 0, w);
        if (Top() is { Length: > 0 } top) Label(dc, top, 1, w);
    }

    private void Label(DrawingContext dc, string text, double side, double w)
    {
        var t = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Look.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), Look.Letters(13), Look.Text, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        double x = side * (w - t.Width - 10), y = side * (t.Height + 3) - 6;
        dc.DrawRoundedRectangle(Look.Track, null, new Rect(x, y, t.Width + 10, t.Height + 2), 4, 4);
        dc.DrawText(t, new Point(x + 5, y + 1));
    }

    protected static int Tenth(double? v) => v is double d ? (int)Math.Round(d * 10) : int.MinValue;

    /// <summary>Runs of seconds with a value: a missing second stays a gap.</summary>
    internal static IEnumerable<(int From, int To)> Runs(int from, int to, Func<int, bool> has)
    {
        for (int i = from; i <= to; i++)
        {
            if (!has(i)) continue;
            int start = i;
            while (i + 1 <= to && has(i + 1)) i++;
            yield return (start, i);
        }
    }

    /// <summary>The area between two edges, with straight lines from second to second or as steps. The line is its first edge.</summary>
    protected (Geometry Area, Geometry Line) Shape(int from, int to, double w, int first, int count, Func<int, double> edge, Func<int, double> other)
    {
        double step = Solid ? w / count : w / Math.Max(1, count - 1);
        double X(int i) => (i - first) * step;
        var area = new StreamGeometry();
        var line = new StreamGeometry();
        using (StreamGeometryContext a = area.Open())
        using (StreamGeometryContext l = line.Open())
        {
            // A single second between gaps is a point; it gets a width of its own.
            double end = Solid ? X(to) + step : from == to ? X(to) + 1 : X(to);
            a.BeginFigure(new Point(X(from), edge(from)), true, true);
            l.BeginFigure(new Point(X(from), edge(from)), false, false);
            for (int i = from; i <= to; i++)
            {
                if (Solid) { a.LineTo(new Point(X(i), edge(i)), false, false); a.LineTo(new Point(X(i) + step, edge(i)), false, false); continue; }
                if (i == from) continue;
                a.LineTo(new Point(X(i), edge(i)), false, false);
                l.LineTo(new Point(X(i), edge(i)), true, true);
            }
            if (!Solid && from == to) { a.LineTo(new Point(end, edge(to)), false, false); l.LineTo(new Point(end, edge(to)), true, true); }
            for (int i = to; i >= from; i--)
            {
                if (Solid) { a.LineTo(new Point(X(i) + step, other(i)), false, false); a.LineTo(new Point(X(i), other(i)), false, false); continue; }
                a.LineTo(new Point(i == to ? end : X(i), other(i)), false, false);
            }
        }
        area.Freeze();
        line.Freeze();
        return (area, line);
    }
}

/// <summary>One minute from 0 to 100. From the moment a limit was passed it has the color of the warning.</summary>
internal sealed class Graph(Look look, GraphStyle style, History history, Func<(int From, Level Level)> warning, Func<int, string> read, Func<string> top) : Plot(look, style, true)
{
    protected override string Read(int second) => read(second);
    protected override string Top() => top();

    protected override IEnumerable<int> State()
    {
        (int from, Level level) = warning();
        return history.Values.Select(v => Tenth(v is double p ? p * Height / 100 : null)).Append(from).Append((int)level);
    }

    protected override void Draw(DrawingContext dc, double w, double h)
    {
        IReadOnlyList<double?> v = history.Values;
        double Y(int i) => h - Math.Clamp(v[i]!.Value, 0, 100) * h / 100;
        (int hot, Level level) = warning();
        void Part(int from, int to, Brush area, Pen line)
        {
            foreach ((int a, int b) in Runs(from, to, i => v[i] is not null))
            {
                (Geometry fill, Geometry edge) = Shape(a, b, w, 0, History.Length, Y, _ => h);
                dc.DrawGeometry(area, null, fill);
                if (!Solid) dc.DrawGeometry(null, line, edge);
            }
        }
        int last = History.Length - 1;
        if (hot > 0) Part(0, Math.Min(last, Solid ? hot - 1 : hot), Solid ? Look.Plot : Look.PlotFill, Look.LinePen);
        if (hot > last || level == Level.Ok) return;
        Brush color = Look.For(level, Look.Text);
        Part(hot, last, Solid ? color : Look.Fade(color, 0.28), Look.Pen(color, Look.U(2.2)));
    }
}

/// <summary>
/// The last hour: the load as an area, the temperature as a line, both from 0 to 100. The part of the line above a limit has
/// the color of the warning. Drawn again only when ten more seconds are over.
/// </summary>
internal sealed class HourGraph : FrameworkElement
{
    private readonly Look look;
    private readonly Hour hour;
    private readonly Func<Limit> limit;
    private (int, int, int, int) drawn = (-1, 0, 0, 0);
    private int? marker;

    /// <summary>The point under the mouse, or null when it left.</summary>
    public event Action<int?>? Pointed;

    public HourGraph(Look look, Hour hour, Func<Limit> limit)
    {
        (this.look, this.hour, this.limit) = (look, hour, limit);
        MouseMove += (_, e) => Pointed?.Invoke(Math.Clamp((int)Math.Round(e.GetPosition(this).X / Math.Max(1, ActualWidth) * (HourLog.Points - 1)), 0, HourLog.Points - 1));
        MouseLeave += (_, _) => Pointed?.Invoke(null);
    }

    public int? Marker { get => marker; set { if (marker == value) return; marker = value; InvalidateVisual(); } }

    public void Refresh()
    {
        Limit l = limit();
        var now = (hour.Temperature.Version, hour.Load.Version, l.Amber, l.Red);
        if (now == drawn) return;
        drawn = now;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight, step = w / (HourLog.Points - 1);
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
        // A thin ground line shows where the hour is empty.
        dc.DrawRectangle(look.Track, null, new Rect(0, h - 1, w, 1));
        Point At(HourLog log, int i) => new(i * step, h - Math.Clamp(log[i]!.Value, 0, 100) * h / 100);
        void Trace(HourLog log, int from, int to, Brush? fill, Pen? pen)
        {
            var g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                Point first = At(log, from);
                // A single point between two gaps gets a width of its own.
                double end = Math.Max(to * step, first.X + 1);
                c.BeginFigure(fill is null ? first : new Point(first.X, h), fill is not null, fill is not null);
                if (fill is not null) c.LineTo(first, false, false);
                for (int i = from + 1; i <= to; i++) c.LineTo(At(log, i), pen is not null, true);
                if (from == to) c.LineTo(new Point(end, first.Y), pen is not null, true);
                if (fill is not null) c.LineTo(new Point(end, h), false, false);
            }
            g.Freeze();
            dc.DrawGeometry(fill, pen, g);
        }
        foreach ((int from, int to) in Plot.Runs(0, HourLog.Points - 1, i => hour.Load[i] is not null)) Trace(hour.Load, from, to, look.PlotFill, null);
        foreach ((int from, int to) in Plot.Runs(0, HourLog.Points - 1, i => hour.Temperature[i] is not null)) Trace(hour.Temperature, from, to, null, look.LinePen);
        foreach ((int from, int to, Level level) in hour.Temperature.Above(limit())) Trace(hour.Temperature, from, to, null, Look.Pen(look.For(level, look.Text), look.U(2.4)));
        if (marker is int at) dc.DrawLine(look.Marker, new Point(at * step, 0), new Point(at * step, h));
    }
}

/// <summary>Upload goes up and download down from the middle. Each has its own scale: with one common scale a short download peak makes a steady upload look like zero.</summary>
internal sealed class NetGraph(Look look, GraphStyle style, History up, History down, Func<int, string> read, Func<string> top) : Plot(look, style, true)
{
    // Keeps idle traffic flat.
    private const double Floor = 100 * 1024;
    private const double Share = 0.96;
    private readonly Brush upBrush = Look.Fade(look.Up, 0.85), downBrush = Look.Fade(look.Down, 0.85);

    protected override string Read(int second) => read(second);
    protected override string Top() => top();

    private static double Scale(History x, double half) => half * Share / Math.Max(Floor, x.Peak);
    protected override IEnumerable<int> State()
    {
        double half = (Height - 2) / 2, u = Scale(up, half), d = Scale(down, half);
        return up.Values.Select(v => Tenth(v * u)).Concat(down.Values.Select(v => Tenth(v * d)));
    }

    protected override void Draw(DrawingContext dc, double w, double h)
    {
        double half = (h - 2) / 2;
        void Half(History x, Brush color, double zero, double scale)
        {
            foreach ((int a, int b) in Runs(0, History.Length - 1, i => x.Values[i] is not null))
                dc.DrawGeometry(color, null, Shape(a, b, w, 0, History.Length, i => zero - x.Values[i]!.Value * scale, _ => zero).Area);
        }
        Half(up, upBrush, half, Scale(up, half));
        Half(down, downBrush, half + 2, -Scale(down, half));
    }
}

/// <summary>One minute of parts on top of each other; the upper edge is the whole.</summary>
internal sealed class PartsGraph(Look look, GraphStyle style, (History Values, Brush Color)[] parts, Func<int, string> read) : Plot(look, style, true)
{
    /// <summary>A PC that does nothing stays low instead of filling the graph.</summary>
    private const double Floor = 30;

    protected override string Read(int second) => read(second);

    // A second without all parts is a gap: a missing part must not look like less power.
    private bool Has(int i) => parts.All(p => p.Values.Values[i] is not null);
    private double Sum(int i, int count) { double s = 0; for (int k = 0; k < count; k++) s += parts[k].Values.Values[i] ?? 0; return s; }
    private double Scale(double h) => h / (Math.Max(Floor, Enumerable.Range(0, History.Length).Where(Has).Select(i => Sum(i, parts.Length)).DefaultIfEmpty(0).Max()) * 1.05);

    protected override IEnumerable<int> State()
    {
        double scale = Scale(Height);
        for (int i = 0; i < History.Length; i++)
            for (int k = 1; k <= parts.Length; k++) yield return Has(i) ? Tenth(Sum(i, k) * scale) : int.MinValue;
    }

    protected override void Draw(DrawingContext dc, double w, double h)
    {
        double scale = Scale(h);
        foreach ((int a, int b) in Runs(0, History.Length - 1, Has))
            // From the back to the front, each down to the ground: no thin gaps between the parts.
            for (int k = parts.Length; k > 0; k--)
            {
                int count = k;
                dc.DrawGeometry(parts[k - 1].Color, null, Shape(a, b, w, 0, History.Length, i => h - Sum(i, count) * scale, _ => h).Area);
            }
    }
}

/// <summary>The last seconds of one drive, inside its row.</summary>
internal sealed class SmallGraph(Look look, GraphStyle style, History history) : Plot(look, style, false)
{
    private const int First = History.Length - Layout.SmallGraph;

    protected override IEnumerable<int> State() => history.Values.Skip(First).Select(v => Tenth(v is double p ? p * Height / 100 : null));

    protected override void Draw(DrawingContext dc, double w, double h)
    {
        IReadOnlyList<double?> v = history.Values;
        // The line stays inside at 0 and at 100.
        double edge = Solid ? 0 : 1;
        foreach ((int a, int b) in Runs(First, History.Length - 1, i => v[i] is not null))
        {
            (Geometry area, Geometry line) = Shape(a, b, w, First, Layout.SmallGraph, i => h - edge - Math.Clamp(v[i]!.Value, 0, 100) * (h - 2 * edge) / 100, _ => h);
            if (Solid) dc.DrawGeometry(Look.Plot, null, area); else dc.DrawGeometry(null, Look.LinePen, line);
        }
    }
}

/// <summary>A bar with one or more parts. No value: only a dashed outline.</summary>
internal sealed class Bar : FrameworkElement
{
    private readonly Look look;
    private (double Percent, Brush Color)[]? parts;

    public Bar(Look look, double height) { this.look = look; Height = height; VerticalAlignment = VerticalAlignment.Center; IsHitTestVisible = false; }

    public void Set(double? percent, Brush color) => Set(percent is double p ? [(p, color)] : null);

    public void Set((double Percent, Brush Color)[]? next)
    {
        // A tenth of a percent is less than a pixel.
        next = next?.Select(p => (Math.Round(Math.Clamp(p.Percent, 0, 100), 1), p.Color)).ToArray();
        if (parts is null ? next is null : next is not null && parts.AsSpan().SequenceEqual(next)) return;
        parts = next;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight, round = Math.Min(h / 2, look.U(3)), gap = parts is { Length: > 1 } ? look.U(2) : 0;
        if (parts is null)
        {
            dc.DrawRoundedRectangle(null, new Pen(look.Dim, 1) { DashStyle = new DashStyle([3, 3], 0) }, new Rect(0.5, 0.5, Math.Max(0, w - 1), h - 1), round, round);
            return;
        }
        var shape = new RectangleGeometry(new Rect(0, 0, w, h), round, round);
        dc.PushClip(shape);
        dc.DrawRectangle(look.Track, null, new Rect(0, 0, w, h));
        double x = 0;
        foreach ((double percent, Brush color) in parts)
        {
            double part = w * percent / 100;
            if (part <= 0) continue;
            double from = x > 0 ? x + gap : 0;
            if (x + part > from) dc.DrawRectangle(color, null, new Rect(Math.Min(from, w), 0, Math.Max(0, Math.Min(x + part, w) - from), h));
            x += part;
        }
        dc.Pop();
    }
}

/// <summary>Parts side by side with one distance. When they do not fit, the widest give way first; their names end with dots.</summary>
internal sealed class FitRow : Panel
{
    public double Gap { get; init; }

    private double[] widths = [];

    protected override Size MeasureOverride(Size available)
    {
        UIElement[] shown = [.. InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed)];
        foreach (UIElement c in InternalChildren) c.Measure(new Size(double.PositiveInfinity, available.Height));
        double gaps = Gap * Math.Max(0, shown.Length - 1), room = available.Width - gaps;
        double[] want = [.. shown.Select(c => c.DesiredSize.Width)];
        if (want.Sum() > room)
        {
            // The largest common width with which all fit.
            double limit = 0, rest = room;
            double[] sorted = [.. want.Order()];
            for (int i = 0; i < sorted.Length; i++)
            {
                limit = rest / (sorted.Length - i);
                if (sorted[i] > limit) break;
                rest -= sorted[i];
            }
            for (int i = 0; i < shown.Length; i++) if (want[i] > limit) { want[i] = Math.Max(0, limit); shown[i].Measure(new Size(want[i], available.Height)); }
        }
        widths = want;
        return new Size(Math.Min(want.Sum() + gaps, available.Width), shown.Length == 0 ? 0 : shown.Max(c => c.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size final)
    {
        double x = 0;
        int i = 0;
        foreach (UIElement c in InternalChildren)
        {
            if (c.Visibility == Visibility.Collapsed) continue;
            c.Arrange(new Rect(x, 0, widths[i], final.Height));
            x += widths[i++] + Gap;
        }
        return final;
    }
}
