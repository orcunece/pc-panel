using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PcPanel.Core;
using PcPanel.Desktop;
using static PcPanel.Styles;
using static PcPanel.Texts;

namespace PcPanel;

/// <summary>The settings window. Every change is applied and saved at once. Its colors follow the theme of the panel.</summary>
internal sealed class SettingsWindow : Window
{
    public const string About = "About";
    private static readonly string[] Pages = ["Appearance", "Sections", "Weather", "Warnings", "Hardware", "General", About];

    private readonly PanelWindow panel;
    private readonly ScrollViewer content = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
    private readonly Grid frame = new() { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(196) }, new ColumnDefinition() }, RowDefinitions = { new RowDefinition(), new RowDefinition { Height = GridLength.Auto } } };
    private readonly StackPanel railFoot = new() { Margin = new Thickness(20, 0, 14, 16) };
    private readonly HashSet<string> open = [];
    /// <summary>Texts on the open page that show a value of this moment.</summary>
    private readonly List<Action> live = [];
    private string page = Pages[0], hardware = "";
    /// <summary>A list is open.</summary>
    private bool choosing;
    private (string Label, string Json)? undo;
    private bool closed;

    private Settings S => panel.Settings;
    private Snapshot Now => panel.Latest;

    public SettingsWindow(PanelWindow panel)
    {
        this.panel = panel;
        // A small screen or a large scale leaves less room than the pages would like.
        Rect room = SystemParameters.WorkArea;
        (MinWidth, MinHeight) = (Math.Min(860, room.Width), Math.Min(480, room.Height));
        Width = Math.Max(MinWidth, Math.Min(880, room.Width));
        Height = Math.Max(MinHeight, Math.Min(820, room.Height - 60));
        Dress(this);
        Content = frame;
        Grid.SetColumn(content, 1);
        frame.Children.Add(content);
        Build();
        panel.Updates.Changed += OnUpdates;
        panel.Updates.Progressed += OnProgress;
        panel.Fresh += OnFresh;
        // A number that is being typed counts, also when the window closes.
        Closing += (_, _) => Keyboard.ClearFocus();
        Closed += (_, _) => { panel.Updates.Changed -= OnUpdates; panel.Updates.Progressed -= OnProgress; panel.Fresh -= OnFresh; panel.Collector.Choosing = false; closed = true; };
    }

    /// <summary>One page without the window, for pictures.</summary>
    internal FrameworkElement Picture(string name, params string[] opened)
    {
        page = name;
        open.UnionWith(opened);
        Build();
        Content = null;
        return DressPicture(frame);
    }

    /// <summary>The look of the settings, also for the window of the first start.</summary>
    internal static void Dress(Window w)
    {
        w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        (w.FontFamily, w.FontSize, w.UseLayoutRounding) = (Look.Shipped, 15, true);
        w.SetResourceReference(BackgroundProperty, "Back");
        w.SetResourceReference(ForegroundProperty, "Ink");
        TextOptions.SetTextFormattingMode(w, TextFormattingMode.Display);
        w.SourceInitialized += (_, _) => TitleBar(w);
    }

    /// <summary>The same for the contents of a window that is only drawn.</summary>
    internal static FrameworkElement DressPicture(FrameworkElement e)
    {
        e.SetValue(e is Border ? Border.BackgroundProperty : Panel.BackgroundProperty, Paint("Back"));
        System.Windows.Documents.TextElement.SetForeground(e, Ink);
        System.Windows.Documents.TextElement.SetFontFamily(e, Look.Shipped);
        System.Windows.Documents.TextElement.SetFontSize(e, 15);
        TextOptions.SetTextFormattingMode(e, TextFormattingMode.Display);
        e.UseLayoutRounding = true;
        return e;
    }

    /// <summary>Opens a page, such as the one with the newer version.</summary>
    public void Go(string to)
    {
        page = to;
        Build();
        content.ScrollToTop();
    }

    private void Build()
    {
        string? focus = Keyboard.FocusedElement is FrameworkElement e && frame.IsAncestorOf(e) ? IdOf(e) : null;
        Title = T("PC Panel settings");
        TitleBar(this);
        live.Clear();
        panel.Collector.Choosing = page == "Sections" && (open.Contains("cpu") || open.Contains("gpu"));
        // The container of the pages stays in the window. Taken out and filled with a page that has a text box, WPF would keep it
        // as "not loaded", and no list in it would open until the window is closed.
        foreach (UIElement old in frame.Children.OfType<UIElement>().Where(c => c != content).ToList()) frame.Children.Remove(old);

        var tabs = new StackPanel();
        TextBlock name = Label("PC Panel", 17, true);
        name.Margin = new Thickness(20, 20, 14, 14);
        tabs.Children.Add(name);
        foreach (string p in Pages) tabs.Children.Add(Tab(p));
        if (railFoot.Parent is DockPanel last) last.Children.Clear();
        RailFoot();
        DockPanel.SetDock(railFoot, Dock.Bottom);
        var rail = new Border { Background = Paint("Rail"), Child = new DockPanel { Children = { railFoot, tabs } } };
        Grid.SetRowSpan(rail, 2);
        frame.Children.Insert(0, rail);

        content.Content = page switch { "Sections" => Sections(), "Weather" => Weather(), "Warnings" => Warnings(), "Hardware" => Hardware(), "General" => General(), About => AboutPage(), _ => Appearance() };

        Button reset = Push(T("Reset to defaults"), Reset, "Quiet");
        reset.Margin = new Thickness(0, 0, -8, 0);
        DockPanel.SetDock(reset, Dock.Right);
        FrameworkElement left = undo is (string label, string json) ? Push(T(label), () => { undo = null; panel.Replace(Settings.FromJson(json)); Build(); }) : Label(T("Changes apply right away"), 15, false, Dim);
        left.HorizontalAlignment = HorizontalAlignment.Left;
        var foot = new Border { BorderBrush = Paint("Line"), BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(30, 0, 30, 0), MinHeight = 48, Child = new DockPanel { Children = { reset, left } } };
        Grid.SetColumn(foot, 1);
        Grid.SetRow(foot, 1);
        frame.Children.Add(foot);
        if (focus is not null) Dispatcher.BeginInvoke(() => Refocus(frame, focus), System.Windows.Threading.DispatcherPriority.Input);
    }

    // Building a page again must not take the keyboard away from the control that was used.
    private static string IdOf(FrameworkElement e) => e.GetType().Name + "|" + AutomationProperties.GetName(e);

    private static bool Refocus(DependencyObject root, string key)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject c = VisualTreeHelper.GetChild(root, i);
            if (c is Control { Focusable: true } e && AutomationProperties.GetName(e).Length > 0 && IdOf(e) == key) return e.Focus();
            if (Refocus(c, key)) return true;
        }
        return false;
    }

    /// <summary>The version, or the button for a newer one.</summary>
    private void RailFoot()
    {
        railFoot.Children.Clear();
        if (panel.Updates.Newer is string newer && page != About)
        {
            Button get = Push(panel.NewVersionWords(newer), panel.GetNewVersion, "Primary");
            get.Margin = new Thickness(0, 0, 0, 12);
            railFoot.Children.Add(get);
        }
        railFoot.Children.Add(Label(string.Format(T("Version {0}"), Program.Version), 15, false, Dim));
    }

    /// <summary>Only what shows the version is built again: typed text on another page stays.</summary>
    private void OnUpdates() { if (page == About) Build(); else RailFoot(); }

    /// <summary>Only the number changes, many times: the page is not built again for it.</summary>
    private void OnProgress() { if (page == About && updateSays is not null) updateSays.Text = UpdateSays(); }

    private void OnFresh()
    {
        if (!IsVisible || WindowState == WindowState.Minimized) return;
        // Another sensor or network was found, or the service came or went: the choices are built again, but not under an open list.
        if (page == "Hardware" && !choosing && hardware != Sources()) { Build(); return; }
        // A stick was plugged in, or a VPN came: its switch comes too, but not under a drag, an open list or a text that is being typed.
        if (page == "Sections" && !choosing && Mouse.LeftButton == MouseButtonState.Released && Keyboard.FocusedElement is not TextBox && listed != Listed()) { Build(); return; }
        // The panel went to another display: its sizes and the map belong to that one.
        if (Mouse.LeftButton == MouseButtonState.Released && ((page == "General" && screens != ScreensNow()) || (page == Pages[0] && sizesOf != panel.DisplayId))) { Build(); return; }
        foreach (Action a in live) a();
    }

    private void Reset()
    {
        string before = S.ToJson();
        panel.Replace(S.Reset());
        undo = ("Undo reset", before);
        Build();
    }

    /// <summary>Applies a change; the page is built again only when its parts or its colors change.</summary>
    private void Changed(bool rebuild = false)
    {
        bool colors = panel.ApplySettings();
        if (rebuild || colors) Build();
    }

    // ---------------------------------------------------------------- controls

    private static Brush Ink => Paint("Ink");
    private static Brush Dim => Paint("Dim");

    internal static TextBlock Label(string text, double size = 15, bool bold = false, Brush? color = null) =>
        new() { Text = text, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = color ?? Ink, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };

    internal static TextBlock Quiet(string text) => Label(text, 15, false, Dim);

    /// <param name="style">Push, Primary for the one next step, or Quiet without a frame.</param>
    internal static Button Push(string text, Action run, string style = "Push")
    {
        var b = new Button { Content = text, Style = (Style)Application.Current.Resources[style] };
        AutomationProperties.SetName(b, text);
        b.Click += (_, _) => run();
        return b;
    }

    private Button Tab(string p)
    {
        bool on = p == page;
        Button b = Push(T(p), () => Go(p), "Tab");
        if (!on) return b;
        (b.Background, b.Foreground, b.FontWeight) = (Paint("Picked"), Ink, FontWeights.SemiBold);
        AutomationProperties.SetItemStatus(b, "selected");
        return b;
    }

    internal static T Gap<T>(T e, double top = 0, double left = 0) where T : FrameworkElement
    {
        e.Margin = new Thickness(e.Margin.Left + left, e.Margin.Top + top, e.Margin.Right, e.Margin.Bottom);
        return e;
    }

    internal static StackPanel Stack(double gap, params FrameworkElement[] parts)
    {
        var s = new StackPanel();
        foreach (FrameworkElement p in parts) s.Children.Add(s.Children.Count == 0 ? p : Gap(p, gap));
        return s;
    }

    /// <summary>Elements side by side in columns of these widths; null leaves a column empty.</summary>
    private static Grid Row(GridLength[] widths, params FrameworkElement?[] cells)
    {
        var g = new Grid();
        foreach (GridLength w in widths) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        for (int i = 0; i < cells.Length; i++)
        {
            if (cells[i] is not FrameworkElement e) continue;
            Grid.SetColumn(e, i);
            g.Children.Add(e);
        }
        return g;
    }

    private static readonly GridLength Rest = new(1, GridUnitType.Star);

    private static GridLength[] Widths(params double[] all) => [.. all.Select(w => w < 0 ? Rest : w == 0 ? GridLength.Auto : new GridLength(w))];

    /// <summary>One line of a page, with a thin line below.</summary>
    private static Border Line(FrameworkElement inner, double height = 46, double indent = 0) =>
        new() { BorderBrush = Paint("Line"), BorderThickness = new Thickness(0, 0, 0, 1), MinHeight = height, Margin = new Thickness(indent, 0, 0, 0), Padding = new Thickness(0, 4, 0, 4), Child = inner };

    /// <summary>The name on the left, the control beside it.</summary>
    internal static FrameworkElement Field(string name, FrameworkElement control) => Line(Row(Widths(206, -1), Side(Label(name)), control));

    private static TextBlock Side(TextBlock name) { name.Margin = new Thickness(0, 0, 16, 0); return name; }

    private static StackPanel Page(string title, string? hint, params FrameworkElement?[] parts)
    {
        TextBlock head = Label(title, 25, true);
        TextOptions.SetTextFormattingMode(head, TextFormattingMode.Ideal);
        head.Margin = new Thickness(0, 0, 0, hint is null ? 10 : 2);
        // The space is outside of the rows: what stands over an edge, such as the frame of a theme, is not cut.
        var s = new StackPanel { Margin = new Thickness(30, 20, 30, 20), Children = { head } };
        if (hint is not null) { TextBlock t = Quiet(hint); t.Margin = new Thickness(0, 0, 0, 8); s.Children.Add(t); }
        foreach (FrameworkElement? p in parts) if (p is not null) s.Children.Add(p);
        return s;
    }

    private static TextBlock Head(string text) => Gap(Label(text, 15, true), 22);

    internal static CheckBox Switch(string name, bool value, Action<bool> set, bool enabled = true)
    {
        var c = new CheckBox { IsChecked = value, IsEnabled = enabled, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(c, name);
        // Not Click: a screen reader changes the switch without one.
        c.Checked += (_, _) => set(true);
        c.Unchecked += (_, _) => set(false);
        return c;
    }

    internal static FrameworkElement Check(string name, bool value, Action<bool> set) => Field(name, Switch(name, value, set));

    private static FrameworkElement Slide(string name, double value, double min, double max, double step, Func<double, string> show, Action<double> set)
    {
        TextBlock number = Number(show(value));
        var s = new Slider { Minimum = min, Maximum = max, Value = value, SmallChange = step, LargeChange = step * 5, TickFrequency = step, IsSnapToTickEnabled = true, MinHeight = 24, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(s, name);
        s.ValueChanged += (_, e) => { number.Text = show(e.NewValue); set(e.NewValue); };
        return Field(name, Row(Widths(-1, 70), s, number));
    }

    private static TextBlock Number(string text)
    {
        TextBlock t = Label(text, 15, true);
        (t.HorizontalAlignment, t.TextWrapping) = (HorizontalAlignment.Right, TextWrapping.NoWrap);
        System.Windows.Documents.Typography.SetNumeralAlignment(t, FontNumeralAlignment.Tabular);
        return t;
    }

    /// <summary>A number that is read again while the page is open.</summary>
    private TextBlock Live(Func<string> read, bool bold = true)
    {
        TextBlock t = Number(read());
        if (!bold) t.FontWeight = FontWeights.Normal;
        live.Add(() => { string now = read(); if (t.Text != now) t.Text = now; });
        return t;
    }

    /// <summary>A few choices side by side, one of them chosen.</summary>
    private static WrapPanel Pick<T>(string name, T value, (T Value, string Text)[] options, Action<T> set, bool enabled = true)
    {
        var row = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, IsEnabled = enabled, Opacity = enabled ? 1 : 0.45 };
        KeyboardNavigation.SetDirectionalNavigation(row, KeyboardNavigationMode.Cycle);
        for (int i = 0; i < options.Length; i++)
        {
            (T v, string text) = options[i];
            bool first = i == 0, last = i == options.Length - 1;
            var b = new RadioButton { Content = text, Style = (Style)Application.Current.Resources["Segment"], IsChecked = EqualityComparer<T>.Default.Equals(v, value), Tag = new CornerRadius(first ? 8 : 0, last ? 8 : 0, last ? 8 : 0, first ? 8 : 0), BorderThickness = new Thickness(first ? 1 : 0, 1, 1, 1) };
            AutomationProperties.SetName(b, name + ": " + text);
            b.Checked += (_, _) => { if (EqualityComparer<T>.Default.Equals(v, value)) return; value = v; set(v); };
            row.Children.Add(b);
        }
        return row;
    }

    internal static FrameworkElement Choice<T>(string name, T value, (T Value, string Text)[] options, Action<T> set) => Field(name, Pick(name, value, options, set));

    private static TextBox Input(string text, string name, Action<string>? set)
    {
        var t = new TextBox { Text = text, MinHeight = 32, Padding = new Thickness(8, 1, 8, 1), Background = Paint("Field"), Foreground = Ink, CaretBrush = Ink, BorderBrush = Paint("Edge"), VerticalContentAlignment = VerticalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(t, name);
        if (set is not null) t.TextChanged += (_, _) => set(t.Text);
        return t;
    }

    private ComboBox Combo(string name, string[] items, int selected, Action<int> set)
    {
        var c = new ComboBox { Height = 32, MinHeight = 32, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(c, name);
        foreach (string i in items) c.Items.Add(new ComboBoxItem { Content = i });
        c.SelectedIndex = Math.Max(0, selected);
        c.DropDownOpened += (_, _) => choosing = true;
        c.DropDownClosed += (_, _) => choosing = false;
        c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0) set(c.SelectedIndex); };
        return c;
    }

    private static Glyph Mark(string id) => new Glyph(18, 18, 20, 20) { HorizontalAlignment = HorizontalAlignment.Left }.Add(Icons.Get(id), null, () => Dim);

    // ---------------------------------------------------------------- appearance

    private StackPanel Appearance()
    {
        DisplaySize size = panel.Size();
        sizesOf = panel.DisplayId;
        var themes = new UniformGridRow(12);
        foreach (string name in Themes.Names)
        {
            bool on = S.Theme == name;
            Button b = Push("", () =>
            {
                if (S.Theme == name && S.Colors.Count == 0 && S.Background.Length == 0) return;
                undo = ("Undo theme change", S.ToJson());
                (S.Theme, S.Background, S.Colors) = (name, "", []);
                Changed(true);
            }, "Quiet");
            var ring = new Border { BorderBrush = on ? Paint("On") : Brushes.Transparent, BorderThickness = new Thickness(3), CornerRadius = new CornerRadius(12), Padding = new Thickness(2), Child = new Thumb(Themes.Get(name)) };
            b.Content = Stack(6, ring, Gap(Label(T(name), 15, on), left: 5));
            (b.HorizontalAlignment, b.HorizontalContentAlignment, b.Padding, b.Margin) = (HorizontalAlignment.Stretch, HorizontalAlignment.Stretch, new Thickness(0, 0, 0, 4), new Thickness(-5, 0, -5, 0));
            AutomationProperties.SetName(b, T("Theme") + ": " + T(name));
            if (on) AutomationProperties.SetItemStatus(b, "selected");
            themes.Children.Add(b);
        }

        string Px(double v) => $"{v:0} px";
        string where = !S.PerDisplay ? T("the same on every display") : panel.Display.Length > 0 ? string.Format(T("on this display, {0}"), panel.Display) : T("on this display");
        TextBlock sizes = Head("");
        sizes.Inlines.Clear();
        sizes.Inlines.Add(new System.Windows.Documents.Run(T("Size") + "  "));
        sizes.Inlines.Add(new System.Windows.Documents.Run(where) { FontWeight = FontWeights.Normal, Foreground = Dim });
        bool fine = open.Contains("fine");
        Button more = Push(T(fine ? "Close" : "Open"), () => { if (!open.Remove("fine")) open.Add("fine"); Build(); });
        more.HorizontalAlignment = HorizontalAlignment.Right;
        AutomationProperties.SetName(more, T("Fine tuning"));
        StackPanel all = Page(T("Appearance"), null, themes, sizes,
            Slide(T("Font size"), size.FontSize, 11, 24, 1, Px, v => { size.FontSize = v; Changed(); }),
            Slide(T("Panel width"), Math.Max(size.Width, Settings.MinWidth(size.FontSize)), 256, 600, 4, v => Px(Math.Max(v, Settings.MinWidth(size.FontSize))), v => { size.Width = v; Changed(); }),
            Slide(T("Graph height"), S.GraphHeight, 20, 90, 2, Px, v => { S.GraphHeight = (int)v; Changed(); }),
            Choice(T("Graph style"), S.GraphStyle, [(GraphStyle.Thin, T("Thin line")), (GraphStyle.Solid, T("Solid"))], v => { S.GraphStyle = v; Changed(); }),
            Check(T("Section icons"), S.Icons, v => { S.Icons = v; Changed(); }),
            Check(T("Show seconds"), S.Shows("seconds"), v => Set("seconds", v)),
            Check(T("Remember each display"), S.PerDisplay, v => { S.PerDisplay = v; Changed(true); }),
            Line(Row(Widths(206, -1, 0), Label(T("Fine tuning"), 15, fine), fine ? null : Quiet(T("Opacity, spacing, corners, font, single colors")), more)));
        if (!fine) return all;

        FrameworkElement Swatch(string name, Func<string> get, Action<string> set)
        {
            var box = new Border { Width = 34, Height = 24, CornerRadius = new CornerRadius(6), BorderBrush = Paint("Edge"), BorderThickness = new Thickness(1), Background = Look.Make(get()) };
            Button b = Push("", () =>
            {
                using var dialog = new System.Windows.Forms.ColorDialog { FullOpen = true, AnyColor = true, Color = System.Drawing.ColorTranslator.FromHtml(get()) };
                if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                set(new Rgb(dialog.Color.R, dialog.Color.G, dialog.Color.B).ToString());
                box.Background = Look.Make(get());
                Changed();
            }, "Quiet");
            (b.Content, b.Padding, b.Margin) = (new StackPanel { Orientation = Orientation.Horizontal, Children = { box, Gap(Label(name), left: 9) } }, new Thickness(4), new Thickness(-5, 0, 0, 0));
            AutomationProperties.SetName(b, name);
            return b;
        }
        FrameworkElement Color(string key, string name) => Swatch(name, () => S.Colors.GetValueOrDefault(key) ?? Themes.ColorOf(Themes.Get(S.Theme).On(S.Background), key), v => S.Colors[key] = v);
        var colors = new UniformGridRow(8) { Children = { Color("line", T("Graph line")), Color("down", T("Download")), Color("up", T("Upload")), Swatch(T("Background"), () => S.Background.Length > 0 ? S.Background : Themes.Get(S.Theme).Ground, v => S.Background = v) } };
        foreach (FrameworkElement e in (FrameworkElement[])[
            Slide(T("Background opacity"), S.Opacity, Settings.LeastOpacity, 100, 1, v => Format.Percent(v), v => { S.Opacity = (int)v; Changed(); }),
            Slide(T("Spacing"), S.Spacing, 4, 22, 1, Px, v => { S.Spacing = (int)v; Changed(); }),
            Slide(T("Corner rounding"), S.Corner, 0, 24, 1, Px, v => { S.Corner = (int)v; Changed(); }),
            Choice(T("Font"), S.Font, [.. Settings.Fonts.Select(f => (f, f))], v => { S.Font = v; Changed(); }), Line(colors)]) all.Children.Add(e);
        return all;
    }

    /// <summary>Equal columns with a gap between them.</summary>
    private sealed class UniformGridRow : System.Windows.Controls.Primitives.UniformGrid
    {
        private readonly double gap;
        public UniformGridRow(double gap) { this.gap = gap; Rows = 1; Margin = new Thickness(0, 0, -gap, 0); }
        protected override void OnVisualChildrenChanged(DependencyObject added, DependencyObject removed)
        {
            base.OnVisualChildrenChanged(added, removed);
            if (added is FrameworkElement e) e.Margin = new Thickness(e.Margin.Left, e.Margin.Top, e.Margin.Right + gap, e.Margin.Bottom);
        }
    }

    /// <summary>A theme as a small picture of the panel.</summary>
    private sealed class Thumb : FrameworkElement
    {
        private static readonly double[] Wave = [9, 7, 8, 5, 9, 8, 6, 3, 7, 6, 8, 4, 6, 9, 7, 5, 6];
        private readonly Theme theme;
        public Thumb(Theme theme) => this.theme = theme;
        protected override Size MeasureOverride(Size room) => new(double.IsInfinity(room.Width) ? 140 : room.Width, (double.IsInfinity(room.Width) ? 140 : room.Width) * 92 / 140);

        protected override void OnRender(DrawingContext dc)
        {
            void Box(string color, double x, double y, double w, double h, double round, Pen? edge = null) => dc.DrawRoundedRectangle(Look.Make(color), edge, new Rect(x, y, w, h), round, round);
            dc.PushTransform(new ScaleTransform(ActualWidth / 140, ActualWidth / 140));
            Box(theme.Ground, 0.5, 0.5, 139, 91, 7, Look.Pen(Paint("Line"), 1));
            Box(theme.Ink, 9, 9, 42, 11, 1.5);
            Box("#f5a13c", 112, 8, 19, 14, 4);
            foreach (double x in (double[])[7, 73])
            {
                Box(theme.Card, x, 30, 60, 27, 4);
                var line = new StreamGeometry();
                using (StreamGeometryContext g = line.Open())
                {
                    g.BeginFigure(new Point(x + 6, 40 + Wave[0]), false, false);
                    for (int i = 1; i < Wave.Length; i++) g.LineTo(new Point(x + 6 + i * 3, 40 + Wave[(i + (int)x) % Wave.Length]), true, true);
                }
                line.Freeze();
                dc.DrawGeometry(null, Look.Pen(Look.Make(theme.Line), 1.6), line);
            }
            Box(theme.Card, 7, 63, 126, 22, 4);
            Box(theme.Track, 13, 72, 114, 4, 2);
            Box(theme.Fill, 13, 72, 70, 4, 2);
            dc.Pop();
        }
    }

    // ---------------------------------------------------------------- sections

    private static readonly Dictionary<string, (string Id, string Name)[]> Rows = new()
    {
        ["head"] = [("clock", "Clock"), ("seconds", "Seconds"), ("date", "Date"), ("uptime", "Uptime"), ("mascot", "Mascot")],
        ["weather"] = [("wxfeels", "Feels like, sunset"), ("wxair", "Humidity and wind")],
        ["cpu"] = [("cpugraph", "Graph")],
        ["gpu"] = [("gpugraph", "Graph")],
        ["power"] = [("powergraph", "Graph"), ("pwtoday", "Energy today")],
        ["mem"] = [],
        ["battery"] = [],
        ["net"] = [("netgraph", "Graph"), ("netip", "Address")],
        ["disk"] = [("diskfree", "Free space"), ("disktemp", "Temperatures"), ("diskactive", "Activity")],
    };

    /// <summary>The values a card can have.</summary>
    private static readonly Dictionary<string, string> ValueNames = new()
    {
        ["cpuclock"] = "Speed", ["cpufan"] = "Fan", ["cpupower"] = "Chip power", ["busiest"] = "Busiest core", ["cpumax"] = "Highest temperature", ["vcore"] = "Core voltage", ["board"] = "Motherboard",
        ["gpufan"] = "Fan", [CardValues.Memory] = "Video memory", ["gpuclock"] = "Speed", ["gpusoc"] = "Second temperature", ["gpupw"] = "Power", ["gpumax"] = "Highest temperature", ["gpumclk"] = "Memory clock", ["gpuvolt"] = "Voltage", ["gpuvideo"] = "Video playback",
    };

    /// <summary>The rows of Details this PC can fill.</summary>
    private IEnumerable<(string Id, string Group, string Label)> DetailRows() => PanelView.DetailRows.Where(r => SectionHere(r.Group) && (S is { UseAida: true, KnownAida: true } || !SensorPicker.OnlyAida.Contains(r.Id)));

    /// <summary>This PC has the network, or had it, or the person chose it.</summary>
    private bool Here(string id) => id == "vpn" ? AdapterPicker.ShowsVpn(S, Now.Adapters) : Now.Adapters.Any(a => a.Id == id && a.Exists) || id switch
    {
        "eth" => S.MainAdapter.Length > 0,
        // Without any network the panel says that Wi-Fi is not connected.
        "wifi" => !Now.Adapters.Any(a => a.Id is "eth" or "wwan" && a.Exists),
        _ => false,
    };

    /// <summary>A PC without a battery is not asked about one.</summary>
    private bool SectionHere(string id) => id != "battery" || Now.Battery is not null;

    private void Set(string id, bool visible) { if (visible) S.Hidden.Remove(id); else S.Hidden.Add(id); Changed(true); }

    private string listed = "";

    /// <summary>What the page Sections offers depends on what the PC has now.</summary>
    private string Listed() => string.Join('|', [.. S.AdapterOrder.Where(Here), .. panel.Collector.Volumes.Select(v => v.Letter + v.Label), .. ValueNames.Keys.Where(Now.Absent.Contains), S.KnownAida.ToString(), SectionHere("battery").ToString()]);

    private StackPanel Sections()
    {
        listed = Listed();
        StackPanel all = Page(T("Sections"), T("Drag to change the order, or press Alt with an arrow key on the dots. Click a section for its own options."));
        // Details has its fixed place at the bottom of the panel.
        foreach (string id in S.Order.Where(o => o != "more" && SectionHere(o)).Prepend("head").Append("more")) all.Children.Add(Section(id));
        return all;
    }

    /// <summary>A few words about the section, so that it need not be opened.</summary>
    private string Summary(string id) => id switch
    {
        _ when !S.Shows(id) => T("Hidden"),
        "weather" => S.Shows("wxdays") ? T(S.ForecastDays == 5 ? "5 days" : "3 days") : T("No forecast"),
        "mem" => Programs(S.Shows("memapps") ? S.TopMemory : 0),
        "cpu" => Programs(S.Shows("cpuapps") ? S.TopCpu : 0),
        "gpu" => CardValues.Shown(S, "gpu", v => !Now.Absent.Contains(v), S.Shows("power") && !Now.Absent.Contains("power"), false).Count is > 0 and int n ? string.Format(T("{0} values"), n) : "",
        "net" => string.Join(", ", S.AdapterOrder.Where(a => a is not ("ts" or "wsl") && S.Shows("nic:" + a) && Here(a)).Select(panel.AdapterName)),
        "disk" => string.Format(T("{0} drives"), DriveLetters().Count(l => S.Shows("drv:" + l) && panel.Collector.Volumes.Any(v => v.Letter == l))),
        "more" => string.Format(T("{0} rows"), DetailRows().Count(r => S.Shows(r.Id))),
        _ => "",
    };

    private static string Programs(int count) => count switch { 0 => "", 1 => T("1 program"), _ => string.Format(T("{0} programs"), count) };

    private FrameworkElement Section(string id)
    {
        bool on = S.Shows(id);
        string title = PanelView.SectionName(id);
        TextBlock about = Quiet(Summary(id));
        (about.TextWrapping, about.TextTrimming, about.MaxWidth) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, 300);
        (about.HorizontalAlignment, about.Margin) = (HorizontalAlignment.Right, new Thickness(12, 0, 0, 0));
        // The same arrow as on the row Details of the panel: down opens, up closes.
        Glyph arrow = new Glyph(14, 14, 14, 14, 1.7).Add(open.Contains(id) ? Icons.ChevronUp : Icons.ChevronDown, null, () => Dim);
        (arrow.Margin, arrow.VerticalAlignment) = (new Thickness(10, 0, 0, 0), VerticalAlignment.Center);
        Button name = Push("", () => { if (!open.Remove(id)) open.Add(id); Build(); }, "Quiet");
        // The title keeps its place; a long summary is cut instead.
        name.Content = Row(Widths(0, -1, 0), Label(title, 15, true), about, arrow);
        (name.HorizontalAlignment, name.HorizontalContentAlignment, name.Margin) = (HorizontalAlignment.Stretch, HorizontalAlignment.Stretch, new Thickness(-8, 0, 6, 0));
        AutomationProperties.SetName(name, string.Format(T("Options of {0}"), title));
        AutomationProperties.SetItemStatus(name, open.Contains(id) ? "open" : "closed");
        FrameworkElement? handle = id is "head" or "more" ? null : Handle(S.Order, S.Order.IndexOf(id), title, SectionHere);
        FrameworkElement head = Line(Row(Widths(22, 30, -1, 38), handle, Mark(id switch { "net" => "eth", "disk" => "ssd", _ => id }), name, Switch(title, on, v => Set(id, v))), 42);
        StackPanel all = Stack(0, head);
        if (open.Contains(id)) foreach (FrameworkElement row in Options(id, title, on)) all.Children.Add(row);
        return id is "head" or "more" ? all : Target(all, S.Order, S.Order.IndexOf(id));
    }

    private IEnumerable<FrameworkElement> Options(string id, string title, bool on)
    {
        FrameworkElement Option(string name, FrameworkElement control, FrameworkElement? handle = null)
        {
            control.HorizontalAlignment = HorizontalAlignment.Right;
            return Line(Row(Widths(handle is null ? 0 : 22, -1, 0), handle, Label(name), control), 38, 52);
        }
        foreach ((string row, string label) in id == "more" ? [.. DetailRows().Select(r => (r.Id, r.Label))] : Rows[id])
        {
            string name = DetailName(id, row, label);
            yield return Option(name, Switch(title + ": " + name, S.Shows(row), v => Set(row, v), on));
        }
        if (CardSizes.Sections.Contains(id))
            yield return Option(T("Size of the card"), Pick(title + ": " + T("Size of the card"), S.SizeOf(id), [(CardSize.Auto, T("Automatic")), (CardSize.Large, T("Large")), (CardSize.Small, T("Small"))], v =>
            {
                if (v == CardSize.Auto) S.Sizes.Remove(id); else S.Sizes[id] = v;
                Changed(true);
            }, on));
        foreach (FrameworkElement row in Clicks(id, title, on)) yield return row;
        if (id is "cpu" or "gpu") foreach (FrameworkElement row in Values(id, title, on)) yield return row;
        if (id == "weather") yield return Option(T("Forecast"), Forecast(on));
        if (id is "cpu" or "mem")
        {
            string apps = id + "apps";
            int now = !S.Shows(apps) ? 0 : id == "cpu" ? S.TopCpu : S.TopMemory;
            // A number chosen in an older version stays among the choices.
            IEnumerable<int> counts = id == "cpu" ? new[] { 0, 1, 2, 3, 5 }.Append(S.TopCpu).Distinct().Order() : [0, 1, 2, 3];
            yield return Option(T("Top programs"), Pick(title + ": " + T("Top programs"), now, [.. counts.Select(c => (c, c == 0 ? T("None") : c.ToString()))], v =>
            {
                if (v > 0 && id == "cpu") S.TopCpu = v; else if (v > 0) S.TopMemory = v;
                Set(apps, v > 0);
            }, on));
        }
        List<string> items = id switch { "net" => S.AdapterOrder, "disk" => DriveLetters(), _ => [] };
        string prefix = id == "net" ? "nic:" : "drv:";
        bool Has(string item) => id == "net" ? Here(item) : panel.Collector.Volumes.Any(v => v.Letter == item);
        foreach (string item in items.Where(Has).ToList())
        {
            string name = id == "net" ? panel.AdapterName(item) : $"{item}: {panel.Collector.Volumes.FirstOrDefault(v => v.Letter == item)?.Label}";
            int at = items.IndexOf(item);
            yield return Target(Option(item is "wifi" or "wwan" ? string.Format(T("{0} (only while connected)"), name) : name, Switch(title + ": " + name, S.Shows(prefix + item), v => Set(prefix + item, v), on), Handle(items, at, name, Has)), items, at);
        }
    }

    /// <summary>Sections where the person is about to type a web page.</summary>
    private readonly HashSet<string> typing = [];
    /// <summary>Whether a chosen program or folder is there. Looked up beside the window, because a disk may sleep.</summary>
    private readonly Dictionary<string, bool> there = [];
    private readonly Dictionary<string, FrameworkElement> clickRows = [];

    private static string ToolName(string tool) => T(tool switch
    {
        "taskmgr" => "Task Manager", "resmon" => "Resource Monitor", "maker" => "Software of the graphics card", "display" => "Windows display settings", "powersettings" => "Windows power settings", "netcenter" => "Network and Sharing Center",
        "netsettings" => "Windows network settings", "explorer" => "The drive in Explorer", "storage" => "Windows storage settings", "forecast" => "Detailed forecast (yr.no)", _ => "Nothing",
    });

    /// <summary>What a click on the card opens.</summary>
    private IEnumerable<FrameworkElement> Clicks(string id, string title, bool on)
    {
        IReadOnlyList<string> tools = ClickTargets.For(id);
        if (tools.Count == 0) yield break;
        string now = ClickTargets.Of(S, id), name = T("A click opens");
        bool file = ClickTargets.PathOf(now) is not null, web = now.StartsWith(ClickTargets.Web, StringComparison.Ordinal);
        var entries = new List<(string Text, Action Do)>();
        void Take(string value)
        {
            typing.Remove(id);
            if (value == tools[0]) S.Opens.Remove(id); else S.Opens[id] = value;
            Changed(true);
        }
        foreach (string tool in tools) entries.Add((ToolName(tool), () => Take(tool)));
        int at = typing.Contains(id) ? tools.Count + (file || web ? 1 : 0) + 2 : now == ClickTargets.Nothing ? tools.Count + 3 : file || web ? tools.Count : tools.ToList().IndexOf(now);
        if (file || web) entries.Add((string.Format(T(web ? "Web page: {0}" : "Own choice: {0}"), ClickTargets.NameOf(now)), () => Take(now)));
        entries.Add((T("Choose a program ..."), () => Browse(false)));
        entries.Add((T("Choose a folder ..."), () => Browse(true)));
        entries.Add((T("Web page ..."), () => { typing.Add(id); Build(); }));
        entries.Add((ToolName(ClickTargets.Nothing), () => Take(ClickTargets.Nothing)));
        async void Browse(bool folder)
        {
            string? path = await FileChooser.Ask(this, folder, title);
            // The panel may have ended while the person looked for a file.
            if (closed) return;
            string value = (folder ? ClickTargets.Folder : ClickTargets.File) + path;
            if (path is not null && ClickTargets.Valid(id, value)) { there.Remove(path); Take(value); } else Build();
        }
        ComboBox list = Combo(title + ": " + name, [.. entries.Select(e => e.Text)], at, i => Dispatcher.BeginInvoke(entries[i].Do));
        (list.Width, list.IsEnabled, list.HorizontalAlignment, list.IsTextSearchEnabled) = (330, on && S.Clicks, HorizontalAlignment.Right, false);
        // Some entries open a window. While the list is closed, keys and wheel must not run through them.
        list.PreviewKeyDown += (_, e) =>
        {
            if (list.IsDropDownOpen || e.Key is not (Key.Up or Key.Down or Key.Left or Key.Right or Key.Home or Key.End or Key.PageUp or Key.PageDown)) return;
            (e.Handled, list.IsDropDownOpen) = (true, true);
        };
        list.PreviewMouseWheel += (_, e) =>
        {
            if (list.IsDropDownOpen) return;
            e.Handled = true;
            content.ScrollToVerticalOffset(content.VerticalOffset - e.Delta);
        };
        Border row = Line(Row(Widths(-1, 0), Label(name), list), 38, 52);
        clickRows[id] = row;
        yield return row;
        if (!S.Clicks) yield break;
        if (typing.Contains(id) || web)
        {
            TextBox box = Input(web ? now[ClickTargets.Web.Length..] : "", title + ": " + T("Address of the web page"), null);
            TextBlock wrong = Label(T("This is no address of a web page."), 15, false, Paint("Yellow"));
            wrong.Visibility = Visibility.Collapsed;
            void With(Action<string> run)
            {
                string? address = ClickTargets.Address(box.Text);
                wrong.Visibility = address is null ? Visibility.Visible : Visibility.Collapsed;
                if (address is not null) run(ClickTargets.Web + address);
            }
            void Use() => With(Take);
            box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Use(); } };
            yield return Line(Stack(4, Row(Widths(-1, 0, 0), box, Gap(Push(T("Use"), Use), left: 8), Gap(Push(T("Try"), () => With(w => _ = Opener.Open(w, "", null))), left: 8)), wrong), 38, 52);
        }
        else if (file)
        {
            string path = ClickTargets.PathOf(now)!;
            if (!there.TryGetValue(path, out bool found)) LookFor(path);
            TextBlock where = there.ContainsKey(path) && !found ? Label(T("Not found:") + " " + path, 15, false, Paint("Yellow")) : Quiet(path);
            (where.TextWrapping, where.TextTrimming, where.ToolTip) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, path);
            bool folder = now.StartsWith(ClickTargets.Folder, StringComparison.Ordinal);
            yield return Line(Row(Widths(-1, 0, 0), where, Gap(Push(T("Change"), () => Browse(folder)), left: 8), Gap(Push(T("Try"), async () => { if (!await Opener.Open(now, "", null)) { there[path] = false; Build(); } }), left: 8)), 38, 52);
        }
    }

    private async void LookFor(string path)
    {
        bool found = await Opener.Exists(path);
        if (there.TryGetValue(path, out bool before) && before == found) return;
        there[path] = found;
        if (IsLoaded && !found && page == "Sections") Build();
    }

    /// <summary>Opens the options of a section at the row of its click: the chosen program is gone.</summary>
    public void ShowClick(string section)
    {
        there.Clear();
        open.Add(section);
        Go("Sections");
        Dispatcher.BeginInvoke(() => { if (clickRows.TryGetValue(section, out FrameworkElement? row)) row.BringIntoView(); }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    /// <summary>The values of one card, with a switch, the value now and a place in the order.</summary>
    private IEnumerable<FrameworkElement> Values(string section, string title, bool on)
    {
        List<string> order = CardValues.Order(S, section);
        bool Has(string id) => !Now.Absent.Contains(id);
        bool power = S.Shows("power") && !Now.Absent.Contains("power");
        string[] all = [.. order.Where(Has)], chosen = [.. all.Where(id => CardValues.On(S, id, power))];
        if (all.Length == 0) yield break;
        bool full = chosen.Count(id => id != CardValues.Memory) >= CardValues.Most;
        TextBlock about = Quiet(T(section == "gpu" ? "Values on the card: at most four and the video memory. A small card shows the first two." : "Values on the card: at most four. A small card shows the first two."));
        about.Margin = new Thickness(52, 12, 0, 4);
        yield return about;
        foreach (string id in all)
        {
            string value = id, name = T(id == "gpusoc" ? Now.GpuSecondName : ValueNames[id]);
            bool shown = chosen.Contains(id);
            int at = order.IndexOf(id);
            TextBlock now = Live(() => PanelView.ValueOf(value, Now, S));
            now.Margin = new Thickness(0, 0, 14, 0);
            // With four values the others wait until one of them goes.
            Border line = Line(Row(Widths(22, -1, 0, 38), Handle(order, at, name, Has), Label(name), now, Switch(title + ": " + name, shown, v => { CardValues.Set(S, value, v); Changed(true); }, on && (shown || !full || id == CardValues.Memory))), 38, 52);
            yield return Target(line, order, at);
            if (chosen.Length <= CardValues.MostSmall || id != chosen[CardValues.MostSmall - 1]) continue;
            TextBlock until = Label(T("up to here on a small card"), 13, false, Dim);
            yield return new Border { BorderBrush = Dim, BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(52, 0, 0, 0), Padding = new Thickness(0, 2, 0, 2), Child = until };
        }
    }

    private WrapPanel Forecast(bool enabled = true) => Pick(T("Forecast"), S.Shows("wxdays") ? S.ForecastDays : 0, [(0, T("None")), (3, T("3 days")), (5, T("5 days"))], v =>
    {
        if (v > 0) S.ForecastDays = v;
        Set("wxdays", v > 0);
    }, enabled);

    private static string DetailName(string section, string id, string name)
    {
        string group = section == "more" ? PanelView.DetailRows.First(r => r.Id == id).Group : "";
        return group is "cpu" or "gpu" or "own" or "battery" ? PanelView.SectionName(group) + ": " + T(name) : id is "mclk" or "mspd" or "memmods" or "tim" ? T("Memory") + ": " + T(name) : T(name);
    }

    private List<string> DriveLetters()
    {
        foreach (string letter in panel.Collector.Volumes.Select(v => v.Letter).Order()) if (!S.DriveOrder.Contains(letter)) S.DriveOrder.Add(letter);
        return S.DriveOrder;
    }

    // ---- order by dragging or with Alt and an arrow key

    private sealed record Dragged(object List, int At);

    /// <param name="listed">Entries that are not on the page are passed over by the keys.</param>
    private Button Handle<T>(List<T> list, int at, string name, Func<T, bool>? listed = null)
    {
        var dots = new Glyph(12, 16, 12, 16, 3).Add("M3 3 h0.01 M9 3 h0.01 M3 8 h0.01 M9 8 h0.01 M3 13 h0.01 M9 13 h0.01", null, () => Dim);
        Button b = Push("", () => { }, "Quiet");
        (b.Content, b.Padding, b.Width, b.MinHeight, b.Cursor) = (dots, new Thickness(2), 24, 30, Cursors.SizeAll);
        b.HorizontalContentAlignment = HorizontalAlignment.Center;
        AutomationProperties.SetName(b, string.Format(Texts.T("Move {0}"), name));
        Point? from = null;
        b.PreviewMouseLeftButtonDown += (_, e) => from = e.GetPosition(b);
        b.PreviewMouseLeftButtonUp += (_, _) => from = null;
        b.PreviewMouseMove += (_, e) =>
        {
            if (from is not Point p || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(b) - p).Length < 4) return;
            from = null;
            b.ReleaseMouseCapture();
            DragDrop.DoDragDrop(b, new DataObject(typeof(Dragged), new Dragged(list, at)), DragDropEffects.Move);
        };
        b.PreviewKeyDown += (_, e) =>
        {
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (Keyboard.Modifiers != ModifierKeys.Alt || key is not (Key.Up or Key.Down)) return;
            e.Handled = true;
            int step = key == Key.Up ? -1 : 1, to = at + step;
            while (listed is not null && to >= 0 && to < list.Count && !listed(list[to])) to += step;
            if (!Settings.Move(list, at, to)) return;
            Changed(true);
                    };
        b.Margin = new Thickness(-7, 0, 0, 0);
        return b;
    }

    private Border Target<T>(FrameworkElement inner, List<T> list, int at)
    {
        var line = new Border { BorderThickness = new Thickness(0, 2, 0, 2), BorderBrush = Brushes.Transparent, Background = Brushes.Transparent, Child = inner, AllowDrop = true };
        Dragged? Mine(DragEventArgs e) => e.Data.GetData(typeof(Dragged)) is Dragged d && ReferenceEquals(d.List, list) ? d : null;
        void Over(object _, DragEventArgs e)
        {
            if (Mine(e) is not Dragged d) return;
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
            line.BorderBrush = d.At == at ? Brushes.Transparent : Paint("On");
            line.BorderThickness = d.At < at ? new Thickness(0, 0, 0, 4) : new Thickness(0, 4, 0, 0);
        }
        void Clear() { line.BorderBrush = Brushes.Transparent; line.BorderThickness = new Thickness(0, 2, 0, 2); }
        line.DragEnter += Over;
        line.DragOver += Over;
        line.DragLeave += (_, _) => Clear();
        line.Drop += (_, e) =>
        {
            Clear();
            if (Mine(e) is not Dragged d) return;
            e.Handled = true;
            if (Settings.Move(list, d.At, at)) Dispatcher.BeginInvoke(() => Changed(true));
        };
        return line;
    }

    // ---------------------------------------------------------------- weather

    private StackPanel Weather()
    {
        StackPanel all = Page(T("Weather"), null);
        if (!S.Shows("weather")) all.Children.Add(Line(Row(Widths(-1, 0), Quiet(T("The weather is hidden on the panel.")), Push(T("Show it"), () => Set("weather", true)))));
        all.Children.Add(S.Shows("weather") ? Label(T("Cities"), 15, true) : Head(T("Cities")));
        for (int i = 0; i < S.Cities.Count; i++)
        {
            City c = S.Cities[i];
            int at = i;
            Button remove = Push(T("Remove"), () => { S.Cities.RemoveAt(at); Changed(true); });
            remove.IsEnabled = S.Cities.Count > 1;
            AutomationProperties.SetName(remove, T("Remove") + ": " + c.Name);
            TextBox brief = Input(c.Short, T("Short name") + ": " + c.Name, v => { c.Short = v.Trim(); Changed(); });
            (brief.MaxLength, brief.Margin) = (6, new Thickness(10, 0, 10, 0));
            var name = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Inlines = { new System.Windows.Documents.Run(c.Name) { FontWeight = FontWeights.SemiBold } } };
            if (at == 0) name.Inlines.Add(new System.Windows.Documents.Run("  " + T("shown first")) { Foreground = Dim });
            all.Children.Add(Target(Line(Row(Widths(22, -1, 0, 96, 0), Handle(S.Cities, at, c.Name), name, Quiet(T("Short name")), brief, remove), 42), S.Cities, at));
        }
        if (S.Cities.Count < Settings.MaxCities) all.Children.Add(Gap(CitySearch(panel.Weather, S.Language, T("Add a city, five at most"), city =>
        {
            if (S.Cities.Count >= Settings.MaxCities || S.Cities.Any(c => c.Latitude == city.Latitude && c.Longitude == city.Longitude)) return;
            S.Cities.Add(city);
            Changed(true);
        }), 12));
        foreach (FrameworkElement e in (FrameworkElement[])[Gap(Quiet(T("The short name is used when the cities do not fit in one line.")), 6), Head(T("Display")), Field(T("Forecast"), Forecast()),
            Gap(Quiet(T("Weather data: Open-Meteo.com (CC BY 4.0). It gets the coordinates of your cities and what you type into the search, nothing else.")), 12)]) all.Children.Add(e);
        return all;
    }

    /// <summary>A search field; the places it finds are buttons.</summary>
    internal static FrameworkElement CitySearch(WeatherService weather, string language, string hint, Action<City> chosen, double tallest = double.PositiveInfinity)
    {
        TextBox box = Input("", hint, null);
        TextBlock empty = Quiet(hint);
        (empty.IsHitTestVisible, empty.Margin) = (false, new Thickness(11, 0, 0, 0));
        box.TextChanged += (_, _) => empty.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var results = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        CancellationTokenSource? search = null;
        box.Unloaded += (_, _) => search?.Cancel();
        async void Find()
        {
            if (box.Text.Trim().Length < 2) return;
            search?.Cancel();
            var mine = search = new CancellationTokenSource();
            var found = await weather.Search(box.Text, language, mine.Token);
            if (mine.IsCancellationRequested) return;
            results.Children.Clear();
            if (found is null || found.Count == 0) { results.Children.Add(Quiet(T(found is null ? "The search did not work. Check the connection." : "No city found"))); return; }
            foreach ((City city, string place) in found)
            {
                Button b = Push(city.Name + (place.Length > 0 ? ", " + place : ""), () => chosen(city));
                b.Margin = new Thickness(0, 0, 0, 4);
                results.Children.Add(b);
            }
        }
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Find(); } };
        return Stack(0, Row(Widths(-1, 0), new Grid { Children = { box, empty } }, Gap(Push(T("Search"), Find), left: 10)), new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = tallest, Content = results, Focusable = false });
    }

    // ---------------------------------------------------------------- warnings

    private StackPanel Warnings()
    {
        double[] columns = [28, -1, 0, 100, 100];
        TextBlock Top(string text, HorizontalAlignment side) { TextBlock t = Quiet(text); t.HorizontalAlignment = side; return t; }
        string Highest(IEnumerable<double?> all, Func<double?, string> show) => all.OfType<double>().ToList() is { Count: > 0 } known ? known.Count > 1 ? string.Format(T("highest {0}"), show(known.Max())) : show(known[0]) : Format.None;
        string Degrees(double? v) => Format.ShortTemperature(v, S.PcFahrenheit);
        FrameworkElement Limits(string key, string icon, string name, bool temperature, Func<string> now) =>
            Line(Row(Widths(columns), Mark(icon), Label(name), Live(now, false), LimitBox(key, false, temperature, name), LimitBox(key, true, temperature, name)));
        return Page(T("Warnings"), T("A temperature must stay above its limit for 5 seconds. Short peaks do not count."),
            Line(Row(Widths(columns), null, null, Top(T("now"), HorizontalAlignment.Right), Gap(Top(T("yellow"), HorizontalAlignment.Center), left: 16), Gap(Top(T("red"), HorizontalAlignment.Center), left: 16)), 34),
            Limits("cpu", "cpu", T("Processor temperature"), true, () => Degrees(Now.CpuTemperature)),
            Limits("gpu", "gpu", T("Graphics temperature"), true, () => Degrees(Now.GpuTemperature)),
            Limits("disk", "ssd", T("Drive temperature"), true, () => Highest(Now.Drives.Select(d => d.Temperature), Degrees)),
            OwnLimits(),
            Limits("full", "ssd", T("Drive full"), false, () => Highest(Now.Drives.Select(d => (double?)d.UsedPercent), Format.Percent)),
            Limits("mem", "mem", T("Memory and video memory"), false, () => Highest([Snapshot.Percent(Now.MemoryUsed, Now.MemoryTotal), Snapshot.Percent(Now.VideoUsed, Now.VideoTotal)], Format.Percent)),
            Gap(Line(Row(Widths(-1, 0), Label(T("Warning stays after the value is fine again")), Stays())), 12),
            Line(Row(Widths(-1, 38), Label(T("Warn if the VPN is lost")), Switch(T("Warn if the VPN is lost"), S.WarnVpn, v => { S.WarnVpn = v; Changed(); }))),
            Line(Row(Widths(-1, 38), Label(T("Warn when a drive wears out or fails")), Switch(T("Warn when a drive wears out or fails"), S.WarnHealth, v => { S.WarnHealth = v; Changed(); }))),
            Now.Battery is null ? new FrameworkElement() : Line(Row(Widths(-1, 38), Label(T("Warn when the battery is low")), Switch(T("Warn when the battery is low"), S.WarnBattery, v => { S.WarnBattery = v; Changed(); }))));
    }

    /// <summary>Names the drives that warn at their own limits and not at the numbers above.</summary>
    private TextBlock OwnLimits()
    {
        TextBlock line = Gap(Quiet(""), 6, 28);
        void Fill()
        {
            string[] drives = [.. Now.Drives.Select(d => (d.Letter, Own: S.DriveLimit(d))).Where(d => d.Own != S.Limits["disk"]).Select(d => $"{d.Letter} {Format.ShortTemperature(d.Own.Amber, S.PcFahrenheit)} / {Format.ShortTemperature(d.Own.Red, S.PcFahrenheit)}")];
            string text = drives.Length == 0 ? "" : string.Format(T("Limits of the drive itself: {0}"), string.Join(", ", drives));
            if (line.Text != text || text.Length == 0) (line.Text, line.Visibility) = (text, text.Length == 0 ? Visibility.Collapsed : Visibility.Visible);
        }
        Fill();
        live.Add(Fill);
        return line;
    }

    private WrapPanel Stays()
    {
        // A time written into the file by hand stays among the choices.
        IEnumerable<int> times = new[] { 10, 30, 60, 300 }.Append(S.WarningStays).Distinct().Order();
        return Pick(T("Warning stays after the value is fine again"), S.WarningStays, [.. times.Select(t => (t, t >= 60 && t % 60 == 0 ? string.Format(T("{0} min"), t / 60) : string.Format(T("{0} s"), t)))], v => { S.WarningStays = v; Changed(); });
    }

    /// <summary>One limit: type a number, or change it with the arrow keys.</summary>
    private TextBox LimitBox(string key, bool red, bool temperature, string name)
    {
        int Value() => red ? S.Limits[key].Red : S.Limits[key].Amber;
        string Plain() => temperature ? Format.Degrees(Value(), S.PcFahrenheit).ToString("0") : Value().ToString();
        string Full() => temperature ? Format.ShortTemperature(Value(), S.PcFahrenheit) : Format.Percent(Value());
        TextBox box = Input(Full(), $"{name}, {T(red ? "red" : "yellow")}", null);
        (box.TextAlignment, box.FontWeight, box.BorderBrush, box.MaxLength, box.Margin) = (TextAlignment.Center, FontWeights.SemiBold, Paint(red ? "Red" : "Yellow"), 4, new Thickness(16, 0, 0, 0));
        void Put(int value) { S.SetLimit(key, red, value); Changed(); box.Text = box.IsKeyboardFocused ? Plain() : Full(); }
        void Typed()
        {
            if (box.Text != Plain() && int.TryParse(box.Text.Trim().Trim('°', '%'), out int v)) Put(temperature && S.PcFahrenheit ? (int)Math.Round((v - 32) / 1.8) : v);
            else box.Text = box.IsKeyboardFocused ? Plain() : Full();
        }
        box.GotKeyboardFocus += (_, _) => { box.Text = Plain(); box.SelectAll(); };
        // The first click chooses the whole number, so that typing replaces it.
        box.PreviewMouseLeftButtonDown += (_, e) => { if (!box.IsKeyboardFocusWithin) { e.Handled = true; box.Focus(); } };
        box.LostKeyboardFocus += (_, _) => Typed();
        box.PreviewKeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Up or Key.Down)) return;
            e.Handled = true;
            Typed();
            if (e.Key != Key.Enter) Put(Value() + (e.Key == Key.Up ? 1 : -1));
            box.SelectAll();
        };
        return box;
    }

    // ---------------------------------------------------------------- hardware

    /// <summary>Everything the page Hardware offers and names, without the values.</summary>
    private string Sources()
    {
        Collector c = panel.Collector;
        return string.Join('|', [c.Service.ToString(), c.Feed == FeedState.Live ? "aida" : "", c.FoundCpuSensor, c.FoundFan, c.FoundCard, panel.AdapterName("eth"), panel.AdapterName("vpn"), .. c.TemperatureSensors.Select(s => s.Id), .. c.FanSensors.Select(s => s.Id),
            .. c.GraphicsCards, .. c.AidaCards.Select(n => n.ToString()), .. c.AdapterChoices, .. c.DiskNames.Order(), .. c.Volumes.Select(v => v.Letter + v.Label + v.Kind + c.FoundDisk(v.Letter))]);
    }

    private StackPanel Hardware()
    {
        hardware = Sources();
        choosing = false;
        Collector source = panel.Collector;
        FrameworkElement Part(string icon, string name, FrameworkElement list, Func<string>? now) => Line(Row(Widths(28, 172, -1, 92), Mark(icon), Side(Label(name)), list, now is null ? null : Live(now)), 42);
        StackPanel all = Page(T("Hardware"), T("The number on the right is read now: it shows whether the sensor is the right one."), SensorCard());
        void Add(string icon, string name, ComboBox list, Func<string>? now) { AutomationProperties.SetName(list, name); all.Children.Add(Part(icon, name, list, now)); }
        string Degrees(double? v) => Format.ShortTemperature(v, S.PcFahrenheit);

        if (source.TemperatureSensors.Count > 0 || S.CpuSensor.Length > 0) Add("cpu", T("Processor temperature"), Source(source.FoundCpuSensor, source.TemperatureSensors, S.CpuSensor, v => S.CpuSensor = v, id => Degrees(source.ValueOf(id.Length > 0 ? id : source.FoundCpuId))), () => Degrees(Now.CpuTemperature));
        if (source.FanSensors.Count > 0 || S.FanSensor.Length > 0) Add("fan", T("Fan"), Source(source.FoundFan, source.FanSensors, S.FanSensor, v => S.FanSensor = v, id => Format.Number(source.ValueOf(id.Length > 0 ? id : source.FoundFanId))), () => Format.Number(Now.CpuFan));
        if (source.GraphicsCards.Count > 0 || S.GraphicsCard.Length > 0)
            Add("gpu", T("Graphics card"), Source(source.FoundCard, source.GraphicsCards.Select(n => (n, n)), S.GraphicsCard, v => S.GraphicsCard = v), () => Degrees(Now.GpuTemperature));
        if (source.CardInside is string automatic && S.GraphicsCard.Length == 0)
        {
            TextBlock how = Quiet(string.Format(T("\"Automatic\" shows the card that works: {0}, and the separate card while a game or another program uses it."), automatic));
            how.Margin = new Thickness(28, 6, 0, 10);
            all.Children.Add(how);
        }
        else if (source.CardInside is string inside)
        {
            ComboBox list = Combo(T("On battery"), [string.Format(T("Graphics inside the processor: {0}"), inside), T("The same card"), T("Read no graphics card")], (int)S.OnBattery, i => { S.OnBattery = (OnBattery)i; Changed(); });
            all.Children.Add(Line(Row(Widths(28, 172, -1), null, Side(Label(T("On battery"))), list), 42));
            TextBlock why = Quiet(T("Reading the separate card can keep it awake and empty the battery. When the PC is plugged in, it is shown again."));
            why.Margin = new Thickness(28, 6, 0, 10);
            all.Children.Add(why);
        }
        if (source.GraphicsCards.Count == 0 && S.GraphicsCard.Length == 0 && source.AidaCards.Count > 0)
            Add("gpu", T("Graphics card"), Source(null, source.AidaCards.Select(n => (n.ToString(), "GPU " + n)), S.GpuNumber == 0 ? "" : S.GpuNumber.ToString(), v => S.GpuNumber = v.Length == 0 ? 0 : int.Parse(v)), () => Degrees(Now.GpuTemperature));
        all.Children.Add(Line(Row(Widths(-1, 38), Label(T("Use AIDA64 for missing values when it is running")), Switch(T("Use AIDA64 for missing values when it is running"), S.UseAida, v => { S.UseAida = v; panel.ReadNow(); Changed(true); }))));

        // Which adapter the main line and the VPN line show.
        IReadOnlyList<string> names = source.AdapterChoices;
        string? Found(string id, string chosen) => chosen.Length == 0 && names.Contains(panel.AdapterName(id)) ? panel.AdapterName(id) : null;
        AdapterInfo? Adapter(string id) => Now.Adapters.FirstOrDefault(a => a.Id == id);
        all.Children.Add(Head(T("Networks")));
        Add("eth", T("Main network"), Source(Found("eth", S.MainAdapter), names.Select(n => (n, n)), S.MainAdapter, v => S.MainAdapter = v), () => Adapter("eth") is { Connected: true } a ? Format.Rate(a.Down, S.Megabits) + " " + T(S.Megabits ? "Mbit/s" : "MB/s") : Format.None);
        Add("vpn", "VPN", Source(Found("vpn", S.VpnAdapter), names.Select(n => (n, n)), S.VpnAdapter, v => S.VpnAdapter = v), () => Adapter("vpn") is { Exists: true } a ? T(a.Connected ? "connected" : "off") : Format.None);

        if (source.Volumes.Count == 0) return all;
        all.Children.Add(Head(T("Drives")));
        foreach (Drives.Volume v in source.Volumes) all.Children.Add(Drive(v));
        return all;
    }

    /// <summary>One drive: its kind, the disk its temperature comes from, and the temperature now.</summary>
    private FrameworkElement Drive(Drives.Volume v)
    {
        string letter = v.Letter;
        (DriveKind Kind, string Text)[] kinds = [.. new[] { DriveKind.Auto, DriveKind.Ssd, DriveKind.Hdd, DriveKind.Removable, DriveKind.Network, DriveKind.Cloud }.Select(k => (k, PanelView.KindName(k)))];
        var icon = new Grid();
        void Draw()
        {
            DriveKind kind = S.DriveKinds.GetValueOrDefault(letter) is var k && k != DriveKind.Auto ? k : v.Kind;
            icon.Children.Clear();
            icon.Children.Add(Mark(Icons.Of(kind)));
        }
        Draw();
        TextBlock name = Side(Label($"{letter}: {v.Label}"));
        (name.TextWrapping, name.TextTrimming) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
        ComboBox type = Combo($"{letter}: {T("Type")}", [.. kinds.Select(k => k.Text)], Array.FindIndex(kinds, k => k.Kind == S.DriveKinds.GetValueOrDefault(letter)), i => { S.DriveKinds[letter] = kinds[i].Kind; Draw(); Changed(); });
        // No entry: automatic. Empty: no temperature. Otherwise the chosen disk.
        string? now = S.DriveSensors.GetValueOrDefault(letter);
        List<string> disks = [Automatic(panel.Collector.FoundDisk(letter)), T("No temperature"), .. panel.Collector.DiskNames.Append(now).OfType<string>().Where(d => d.Length > 0).Distinct().Order()];
        ComboBox sensor = Combo($"{letter}: {T("Temperature from")}", [.. disks], now switch { null => 0, "" => 1, _ => disks.IndexOf(now, 2) }, i => { if (i == 0) S.DriveSensors.Remove(letter); else S.DriveSensors[letter] = i == 1 ? "" : disks[i]; Changed(); });
        return Line(Row(Widths(28, 172, 122, -1, 92), icon, name, type, Gap(sensor, left: 10), Live(() => Now.Drives.FirstOrDefault(d => d.Letter == letter) is { HasSensor: true } d && S.DriveSensors.GetValueOrDefault(letter) != "" ? Format.ShortTemperature(d.Temperature, S.PcFahrenheit) : "")), 42);
    }

    private static string Automatic(string? found) => string.IsNullOrEmpty(found) ? T("Automatic") : string.Format(T("Automatic: {0}"), found);

    /// <summary>A list with "Automatic" on top. A choice that is missing now stays visible.</summary>
    /// <param name="value">What the sensor of this id reads now, empty for the automatic one: it stands behind each name while the list is open.</param>
    private ComboBox Source(string? found, IEnumerable<(string Id, string Text)> all, string chosen, Action<string> set, Func<string, string>? value = null)
    {
        List<(string Id, string Text)> entries = [.. all];
        if (chosen.Length > 0 && !entries.Any(e => string.Equals(e.Id, chosen, StringComparison.OrdinalIgnoreCase))) entries.Insert(0, (chosen, string.Format(T("{0} (not found)"), chosen)));
        ComboBox list = Combo("", [Automatic(found), .. entries.Select(e => e.Text)], chosen.Length == 0 ? 0 : 1 + entries.FindIndex(e => string.Equals(e.Id, chosen, StringComparison.OrdinalIgnoreCase)), i =>
        {
            set(i == 0 ? "" : entries[i - 1].Id);
            panel.ReadNow();
            Changed(true);
        });
        if (value is null) return list;
        void Values()
        {
            for (int i = 0; i < list.Items.Count; i++)
            {
                var item = (ComboBoxItem)list.Items[i];
                string now = value(i == 0 ? "" : entries[i - 1].Id);
                if (now.Equals(item.Tag)) continue;
                item.Tag = now;
                AutomationProperties.SetItemStatus(item, now);
            }
        }
        list.DropDownOpened += (_, _) => Values();
        live.Add(() => { if (list.IsDropDownOpen) Values(); });
        return list;
    }

    private string? working, sensorProblem;

    /// <summary>What the sensor service does, with buttons to add and remove it.</summary>
    private Border SensorCard()
    {
        (bool installed, bool alive, string? driver) = panel.Collector.Service;
        bool aida = panel.Collector.Feed == FeedState.Live;
        (string light, string title, string now) = working is not null ? ("Dim", working, T("The temperature of the processor, the fan and the disks come from here."))
            : alive && driver is not null ? ("Good", T("The sensor service runs"), T("The temperature of the processor, the fan and the disks come from here.") + " PawnIO " + driver)
            : alive ? ("Yellow", T("The driver PawnIO is missing"), T("The sensor service runs, but only disks have a temperature."))
            : installed ? ("Red", T("The sensor service gives no values"), T("\"Repair\" sets it up again."))
            : aida ? ("Dim", T("The sensor service is not installed"), T("The temperature of the processor, the fan and the disks come from AIDA64."))
            : ("Dim", T("The sensor service is not installed"), T("Windows gives the temperature of the processor and the fan only to a driver. Installing asks for administrator rights and downloads PawnIO when it is missing."));
        StackPanel text = Stack(2, Label(title, 15, true), Quiet(now));
        if (sensorProblem is not null) text.Children.Add(Gap(Label(sensorProblem, 15, false, Paint("Yellow")), 4));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        void Add(string name, bool install, string style)
        {
            Button b = Push(name, () => ChangeSensors(install), style);
            b.IsEnabled = working is null;
            b.Margin = new Thickness(buttons.Children.Count == 0 ? 14 : 8, 0, 0, 0);
            buttons.Children.Add(b);
        }
        if (SensorPart.Possible || panel.Collector.IsSample)
        {
            if (!installed) Add(T("Install"), true, "Primary");
            else if (!alive) Add(T("Repair"), true, "Primary");
            else if (driver is null) Add(T("Install PawnIO"), true, "Primary");
            if (installed) Add(T("Remove"), false, "Push");
        }
        var dot = new System.Windows.Shapes.Ellipse { Width = 10, Height = 10, Fill = Paint(light), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 5, 0, 0) };
        Border line = Line(Row(Widths(18, -1, 0), dot, text, buttons));
        line.Padding = new Thickness(0, 6, 0, 10);
        return line;
    }

    private async void ChangeSensors(bool install)
    {
        (working, sensorProblem) = (T(install ? "Installing. This can take a minute ..." : "Removing ..."), null);
        Build();
        SensorSetup? result = await SensorPart.Run(install);
        sensorProblem = result switch
        {
            null or SensorSetup.Done => null,
            SensorSetup.Restart => T("Restart Windows to finish the driver."),
            SensorSetup.NoDownload => T("PawnIO could not be downloaded. Check the connection and try again."),
            SensorSetup.WrongFile or SensorSetup.DriverFailed => string.Format(T("PawnIO was not installed (code {0}). See install.log in the folder of the program."), (int)result),
            _ => string.Format(T(install ? "The sensor service was not installed (code {0}). See install.log in the folder of the program." : "The sensor service was not removed (code {0}). See install.log in the folder of the program."), (int)result),
        };
        // The panel looks for the service every five seconds.
        if (result is not null) for (int i = 0; i < 12 && (install ? !panel.Collector.Service.Live : panel.Collector.Service.Installed); i++) await Task.Delay(1000);
        working = null;
        panel.ReadNow();
        if (IsLoaded) Build();
    }

    // ---------------------------------------------------------------- general

    private string screens = "", sizesOf = "";

    private string ScreensNow() => string.Join('|', panel.Screens.Select(s => s.Id + s.Info + s.Main)) + "|" + panel.DisplayId;

    private StackPanel General()
    {
        screens = ScreensNow();
        return Page(T("General"), null,
            Choice(T("Language"), S.Language, [("en", "English"), ("tr", "Türkçe")], v => { S.Language = v; Changed(true); }),
            Check(T("Start with Windows"), S.StartWithWindows, v => { S.StartWithWindows = v; Changed(); }),
            Choice(T("Refresh every"), S.RefreshSeconds, [(1, T("1 s")), (2, T("2 s")), (5, T("5 s"))], v => { S.RefreshSeconds = v; Changed(); }),
            Head(T("Place of the panel")),
            Displays(),
            Choice(T("Screen edge"), S.Edge, [(ScreenEdge.Left, T("Left")), (ScreenEdge.Right, T("Right"))], v => { S.Edge = v; Changed(true); }),
            Choice(T("Layer"), S.Layer, [(PanelLayer.BehindWindows, T("Behind windows")), (PanelLayer.AlwaysOnTop, T("Always on top"))], v => { S.Layer = v; Changed(); }),
            Choice(T("When too tall"), S.TooTall, [(WhenTooTall.Shorten, T("Make cards smaller")), (WhenTooTall.Scroll, T("Scroll"))], v => { S.TooTall = v; Changed(); }),
            Field(T("Lock the position"), Row(Widths(52, -1), Switch(T("Lock the position"), S.LockPosition, v => { S.LockPosition = v; Changed(); }), Quiet(T("Unlocked: drag the clock up or down.")))),
            Head(T("Units")),
            Choice(T("Clock"), S.TwelveHours, [(false, T("24 hours")), (true, T("12 hours"))], v => { S.TwelveHours = v; Changed(); }),
            Choice(T("Weather"), S.Fahrenheit, [(false, T("°C, km/h, mm")), (true, T("°F, mph, inch"))], v => { (S.PcFahrenheit, S.Fahrenheit) = (S.PcFahrenheit, v); Changed(); }),
            Choice(T("Temperature of the PC"), S.PcFahrenheit, [(false, "°C"), (true, "°F")], v => { S.PcFahrenheit = v; Changed(); }),
            Choice(T("Speed of networks"), S.Megabits, [(false, T("MB/s")), (true, T("Mbit/s"))], v => { S.Megabits = v; Changed(); }),
            Head(T("Click")),
            Choice(T("Clicking a value"), S.Clicks, [(true, T("Opens its program")), (false, T("Does nothing"))], v => { S.Clicks = v; Changed(); }));
    }

    /// <summary>The displays side by side: a click brings the panel there. Nothing with a single one, unless another was chosen.</summary>
    private FrameworkElement? Displays()
    {
        IReadOnlyList<ScreenInfo> all = panel.Screens;
        bool off = S.Display.Length > 0 && !all.Any(s => string.Equals(s.Id, S.Display, StringComparison.OrdinalIgnoreCase));
        // For a moment there can be none, while displays change.
        if (all.Count == 0 || (all.Count < 2 && !off)) return null;
        void Take(string id) { S.Display = id; Changed(); Build(); }
        double tallest = all.Max(s => s.Info.Screen.Height / s.Info.Scale), widest = all.Sum(s => s.Info.Screen.Width / s.Info.Scale), k = Math.Min(84 / tallest, 390 / widest);
        var map = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (ScreenInfo s in all)
        {
            bool here = s.Id == panel.DisplayId;
            string size = $"{s.Info.Screen.Width} × {s.Info.Screen.Height}", name = string.Format(T("Display {0}, {1}"), s.Number, size) + (s.Main ? ", " + T("main display") : "");
            var bar = new Border { Width = 11, CornerRadius = new CornerRadius(3), Background = Paint("On"), Margin = new Thickness(5, 5, 5, 16), HorizontalAlignment = S.Edge == ScreenEdge.Right ? HorizontalAlignment.Right : HorizontalAlignment.Left, Visibility = here ? Visibility.Visible : Visibility.Hidden };
            StackPanel words = Stack(0, Label(s.Number.ToString(), 15, true), Label(size, 12, false, Dim));
            (words.VerticalAlignment, words.HorizontalAlignment) = (VerticalAlignment.Center, HorizontalAlignment.Center);
            Button b = Push("", () => Take(s.Id), "Quiet");
            b.Content = new Border { Width = Math.Max(92, s.Info.Screen.Width / s.Info.Scale * k), Height = Math.Max(54, s.Info.Screen.Height / s.Info.Scale * k), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(2), BorderBrush = Paint(here ? "On" : "Edge"), Background = Paint("Field"), Child = new Grid { Children = { words, bar } } };
            (b.Padding, b.Margin, b.VerticalAlignment) = (new Thickness(3), new Thickness(map.Children.Count == 0 ? -3 : 4, 0, 0, 0), VerticalAlignment.Bottom);
            AutomationProperties.SetName(b, name);
            if (here) AutomationProperties.SetItemStatus(b, "selected");
            map.Children.Add(b);
        }
        TextBlock about = Quiet(T(off ? "The chosen display is off. The panel comes back to it by itself." : S.Display.Length > 0 ? "When this display is off, the panel goes to the main one and comes back later." : "The panel follows the main display of Windows."));
        StackPanel right = Stack(8, map, Pick(T("Screen"), S.Display.Length > 0, [(false, T("Main display")), (true, T("Chosen display"))], v => Take(v ? panel.DisplayId : "")), about);
        right.Margin = new Thickness(0, 6, 0, 6);
        TextBlock label = Side(Label(T("Screen")));
        (label.VerticalAlignment, label.Margin) = (VerticalAlignment.Top, new Thickness(0, 14, 16, 0));
        return Line(Row(Widths(206, -1), label, right));
    }

    // ---------------------------------------------------------------- about

    private TextBlock? updateSays;

    private string UpdateSays() => panel.Updates.Step switch
    {
        UpdateStep.Loading => string.Format(T("Downloading, {0}%"), panel.Updates.Percent),
        UpdateStep.Allowing => T("Windows asks for your permission for PcPanel.Sensors.exe."),
        UpdateStep.Installing => T("Installing. The panel closes and comes back by itself."),
        UpdateStep.NoDownload => T("The download did not work. Try again later."),
        UpdateStep.NotTrusted => T("The file does not carry our signature. It was not installed. Do not install it by hand either."),
        UpdateStep.NotAllowed => T("Not installed: Windows did not get your permission."),
        UpdateStep.NotInstalled => T("The update was not installed. Try again."),
        _ => LookSays(panel.Updates),
    };

    private string LookSays(UpdateService u)
    {
        string when = u.Asked.Date == DateTime.Today ? string.Format(T("today {0}"), u.Asked.ToString("t")) : u.Asked.ToString("g");
        return u.State switch
        {
            UpdateState.Asking => T("Looking ..."),
            UpdateState.Newer => string.Format(T("Version {0} is available"), u.Found),
            UpdateState.Current => string.Format(T("Up to date ({0})"), when),
            UpdateState.NothingToSee => string.Format(T("No published version seen ({0})"), when),
            UpdateState.NoAnswer => string.Format(T("No answer. Check the connection ({0})"), when),
            _ => T("Not checked yet"),
        };
    }

    private StackPanel AboutPage()
    {
        UpdateService u = panel.Updates;
        updateSays = Side(Label(UpdateSays()));
        Button? get = u.Found is not null && !u.Busy && u.Step != UpdateStep.NotTrusted ? Push(u.CanInstall ? T("Update now") : panel.NewVersionWords(u.Found), panel.GetNewVersion, "Primary") : null;
        if (get is not null) get.Margin = new Thickness(0, 0, 8, 0);
        Button? look = u.Step == UpdateStep.Loading ? Push(T("Cancel"), u.Cancel) : u.Busy ? null : Push(T("Check now"), () => { u.Step = UpdateStep.None; _ = u.Look(); });
        if (look is not null) look.IsEnabled = u.State != UpdateState.Asking;
        StackPanel all = Page("PC Panel " + Program.Version, T("Shows on the desktop how your PC is doing."),
            Field(T("Update"), Row(Widths(-1, 0, 0), updateSays, get, look)),
            Check(T("Tell me about new versions"), S.LookForUpdates, v => { S.LookForUpdates = v; Changed(); }),
            Field(T("Settings and log"), Push(T("Open the folder"), Opener.OwnFolder)),
            Copying(),
            Head(T("Made with")), Gap(Quiet(T(".NET (Microsoft), LibreHardwareMonitor (MPL 2.0), PawnIO (GPL 2.0), Open-Meteo and GeoNames (CC BY 4.0), Sofia Sans (OFL)")), 4),
            Gap(Quiet(T("PC Panel: © 2026 orcunece, MIT license. All license texts are in the folder of the program.")), 4), Head(T("What changed")));
        foreach (Release r in Changelog.Read(Changes()))
        {
            var points = new StackPanel();
            foreach (string p in r.Points)
            {
                TextBlock dot = Quiet("•");
                dot.VerticalAlignment = VerticalAlignment.Top;
                points.Children.Add(Gap(Row(Widths(16, -1), dot, Label(p)), points.Children.Count == 0 ? 0 : 3));
            }
            StackPanel version = Stack(0, Label(r.Version, 15, true), Quiet(r.Date.ToString(S.Language == "tr" ? "d MMMM yyyy" : "MMMM d, yyyy", System.Globalization.CultureInfo.GetCultureInfo(S.Language))));
            version.VerticalAlignment = VerticalAlignment.Top;
            Border line = Line(Row(Widths(206, -1), version, points));
            line.Padding = new Thickness(0, 10, 0, 10);
            all.Children.Add(line);
        }
        return all;
    }

    /// <summary>For a person who helps with a problem: what was found, where it comes from and what went wrong.</summary>
    private FrameworkElement Copying()
    {
        TextBlock said = Quiet(T("Without the name of the PC, addresses, cities and programs."));
        Button copy = Push(T("Copy"), () => said.Text = T(DiagnosticsText.Copy(panel) ? "Copied. Paste it into a message." : "Another program holds the clipboard. Try again."));
        AutomationProperties.SetName(copy, T("Copy diagnostics"));
        return Field(T("Diagnostics"), Row(Widths(-1, 0), Side2(Stack(0, Label(T("Sensors, their sources and errors.")), said)), copy));
    }

    private static StackPanel Side2(StackPanel text) { text.Margin = new Thickness(0, 2, 16, 2); return text; }

    /// <summary>CHANGES.md in the language of the panel; it is inside the program.</summary>
    private string Changes()
    {
        using Stream file = typeof(SettingsWindow).Assembly.GetManifestResourceStream(S.Language == "tr" ? "CHANGES.tr.md" : "CHANGES.md")!;
        using var reader = new StreamReader(file);
        return reader.ReadToEnd();
    }
}
