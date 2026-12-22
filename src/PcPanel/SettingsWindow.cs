using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using PcPanel.Core;
using PcPanel.Desktop;
using static PcPanel.Texts;

namespace PcPanel;

/// <summary>The settings window. Every change is applied and saved at once.</summary>
internal sealed class SettingsWindow : Window
{
    internal static readonly Brush Back = Look.Make("#1e1e23"), Edge = Look.Make("#34343c"), Field = Look.Make("#2b2b31"), FieldEdge = Look.Make("#80808f"), Ink = Look.Make("#f3f3f5"), Soft = Look.Make("#c9c9d3"), Accent = Look.Make("#a9c7ff"), OnAccent = Look.Make("#14203a"), Attention = Look.Make("#f3b562");
    private static readonly string[] Pages = ["Appearance", "Show and hide", "Weather", "Warnings", "General"];

    private readonly PanelWindow panel;
    private readonly ScrollViewer content = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(22, 20, 22, 20) };
    private readonly StackPanel tabs = new() { Width = 150, Margin = new Thickness(10, 14, 10, 14) };
    private readonly DockPanel frame = new();
    private readonly Border footerFrame = new();
    private readonly HashSet<string> open = [];
    private string page = Pages[0];
    private (string Label, string Json)? undo;

    private Settings S => panel.Settings;

    public SettingsWindow(PanelWindow panel)
    {
        this.panel = panel;
        Width = 760;
        Height = Math.Min(960, SystemParameters.WorkArea.Height - 60);
        MinWidth = 720;
        MinHeight = 420;
        Dress(this);
        Content = frame;
        Build();
        panel.Updates.Changed += Footer;
        Closed += (_, _) => panel.Updates.Changed -= Footer;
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

    private static readonly FontFamily Letters = new("Segoe UI Variable Text, Segoe UI, Arial");

    /// <summary>The look of the settings, also for the window of the first start.</summary>
    internal static void Dress(Window w)
    {
        w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        (w.Background, w.Foreground, w.FontFamily, w.FontSize, w.UseLayoutRounding) = (Back, Ink, Letters, 14, true);
        w.SourceInitialized += (_, _) => Styles.DarkTitleBar(w);
    }

    /// <summary>The same for the contents of a window that is only drawn.</summary>
    internal static FrameworkElement DressPicture(FrameworkElement e)
    {
        e.SetValue(e is Border ? Border.BackgroundProperty : Panel.BackgroundProperty, Back);
        System.Windows.Documents.TextElement.SetForeground(e, Ink);
        System.Windows.Documents.TextElement.SetFontFamily(e, Letters);
        System.Windows.Documents.TextElement.SetFontSize(e, 14);
        return e;
    }

    private void Build()
    {
        Title = T("PC Panel settings");
        frame.Children.Clear();
        var header = new DockPanel { Margin = new Thickness(20, 12, 20, 12), LastChildFill = false };
        header.Children.Add(Label(T("PC Panel settings"), 17, true));
        FrameworkElement side = undo is (string label, string json) ? Push(T(label), () => { undo = null; panel.Replace(Settings.FromJson(json)); Build(); }) : Label(T("Changes apply right away"), 13, false, Soft);
        DockPanel.SetDock(side, Dock.Right);
        header.Children.Add(side);
        Dockk(header, Dock.Top, new Thickness(0, 0, 0, 1));
        if (footerFrame.Parent is Border last) last.Child = null;
        Dockk(footerFrame, Dock.Bottom, new Thickness(0, 1, 0, 0));
        Footer();
        tabs.Children.Clear();
        foreach (string p in Pages) tabs.Children.Add(Tab(p));
        if (tabs.Parent is Border old) old.Child = null;
        Dockk(tabs, Dock.Left, new Thickness(0, 0, 1, 0));
        content.Content = page switch { "Show and hide" => ShowAndHide(), "Weather" => Weather(), "Warnings" => Warnings(), "General" => General(), _ => Appearance() };
        frame.Children.Add(content);
    }

    /// <summary>Built again on its own when a newer version is found: typed text on the page stays.</summary>
    private void Footer()
    {
        var footer = new DockPanel { Margin = new Thickness(20, 10, 20, 10), LastChildFill = false };
        footerFrame.Child = footer;
        footer.Children.Add(Push(T("Reset to defaults"), Reset));
        Button close = Push(T("Close"), Close, true);
        DockPanel.SetDock(close, Dock.Right);
        footer.Children.Add(close);
        if (panel.Updates.Newer is string newer)
        {
            Button get = Push(string.Format(T("Get version {0}"), newer), Opener.NewVersion);
            get.Margin = new Thickness(0, 0, 16, 0);
            DockPanel.SetDock(get, Dock.Right);
            footer.Children.Add(get);
        }
        TextBlock version = Label(string.Format(T("Version {0}"), Program.Version), 13, false, Soft);
        version.Margin = new Thickness(0, 0, 16, 0);
        DockPanel.SetDock(version, Dock.Right);
        footer.Children.Add(version);
    }

    private void Dockk(UIElement e, Dock side, Thickness line)
    {
        var b = new Border { BorderBrush = Edge, BorderThickness = line, Child = e };
        DockPanel.SetDock(b, side);
        frame.Children.Add(b);
    }

    private void Reset()
    {
        string before = S.ToJson();
        panel.Replace(Settings.FromJson(null));
        undo = ("Undo reset", before);
        Build();
    }

    /// <summary>Applies a change; the page is built again only when its parts change.</summary>
    private void Changed(bool rebuild = false)
    {
        panel.ApplySettings();
        if (rebuild) Build();
    }

    // ---------------------------------------------------------------- controls

    internal static TextBlock Label(string text, double size = 14, bool bold = false, Brush? color = null) =>
        new() { Text = text, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = color ?? Ink, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };

    private static readonly ControlTemplate Flat = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
        "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ButtonBase'>" +
        "<Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='6' Padding='{TemplateBinding Padding}'>" +
        "<ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/></Border>" +
        "<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.85'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='#a9c7ff'/></Trigger>" +
        "<Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='0.45'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");

    internal static Button Push(string text, Action run, bool primary = false)
    {
        var b = new Button { Template = Flat, Content = text, Padding = new Thickness(14, 6, 14, 6), MinHeight = 34, Background = primary ? Accent : Field, Foreground = primary ? OnAccent : Ink, BorderBrush = primary ? Accent : FieldEdge, BorderThickness = new Thickness(1), FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal, HorizontalAlignment = HorizontalAlignment.Left };
        b.Click += (_, _) => run();
        return b;
    }

    private Button Tab(string p)
    {
        bool on = p == page;
        Button b = Push(T(p), () => { page = p; Build(); content.ScrollToTop(); });
        b.HorizontalAlignment = HorizontalAlignment.Stretch;
        b.HorizontalContentAlignment = HorizontalAlignment.Left;
        b.MinHeight = 40;
        b.Margin = new Thickness(0, 0, 0, 4);
        b.Background = on ? Look.Make("#38383f") : Brushes.Transparent;
        b.BorderBrush = Brushes.Transparent;
        b.Foreground = on ? Ink : Soft;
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

    private static UniformGrid Columns(int columns, double gapX, double gapY, IEnumerable<FrameworkElement> parts)
    {
        var g = new UniformGrid { Columns = columns, Margin = new Thickness(0, 0, -gapX, -gapY) };
        foreach (FrameworkElement p in parts) { p.Margin = new Thickness(0, 0, gapX, gapY); g.Children.Add(p); }
        return g;
    }

    internal static CheckBox Check(string text, bool value, Action<bool> set, bool enabled = true)
    {
        var c = new CheckBox { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Foreground = Ink }, IsChecked = value, IsEnabled = enabled, VerticalContentAlignment = VerticalAlignment.Center, MinHeight = 24, Opacity = enabled ? 1 : 0.5 };
        c.Click += (_, _) => set(c.IsChecked == true);
        return c;
    }

    private static FrameworkElement Slide(string name, double value, double min, double max, double step, Func<double, string> show, Action<double> set)
    {
        var number = Label(show(value), 14, false, Soft);
        var top = new DockPanel { LastChildFill = false };
        top.Children.Add(Label(name));
        DockPanel.SetDock(number, Dock.Right);
        top.Children.Add(number);
        var s = new Slider { Minimum = min, Maximum = max, Value = value, SmallChange = step, LargeChange = step * 5, TickFrequency = step, IsSnapToTickEnabled = true, Margin = new Thickness(0, 6, 0, 0), MinHeight = 24 };
        AutomationProperties.SetName(s, name);
        s.ValueChanged += (_, e) => { number.Text = show(e.NewValue); set(e.NewValue); };
        return Stack(0, top, s);
    }

    internal static FrameworkElement Choice<T>(string name, T value, (T Value, string Text)[] options, Action<T> set, double labelWidth = 150)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        TextBlock label = Label(name);
        label.Width = labelWidth;
        row.Children.Add(label);
        var buttons = new List<Button>();
        void Paint(T now)
        {
            for (int i = 0; i < options.Length; i++)
            {
                bool on = EqualityComparer<T>.Default.Equals(options[i].Value, now);
                (buttons[i].Background, buttons[i].Foreground, buttons[i].BorderBrush) = (on ? Accent : Field, on ? OnAccent : Ink, on ? Accent : FieldEdge);
                AutomationProperties.SetItemStatus(buttons[i], on ? "selected" : "");
            }
        }
        foreach ((T v, string text) in options)
        {
            Button b = Push(text, () => { Paint(v); set(v); });
            b.Margin = new Thickness(0, 0, 6, 0);
            AutomationProperties.SetName(b, name + ": " + text);
            buttons.Add(b);
            row.Children.Add(b);
        }
        Paint(value);
        return row;
    }

    private static TextBox Input(string text, double width, string name, Action<string>? set)
    {
        var t = new TextBox { Text = text, MinHeight = 34, Padding = new Thickness(8, 6, 8, 6), Background = Field, Foreground = Ink, CaretBrush = Ink, BorderBrush = FieldEdge, VerticalContentAlignment = VerticalAlignment.Center };
        if (width > 0) t.Width = width;
        AutomationProperties.SetName(t, name);
        if (set is not null) t.TextChanged += (_, _) => set(t.Text);
        return t;
    }

    // ---------------------------------------------------------------- pages

    private FrameworkElement Appearance()
    {
        DisplaySize size = panel.Size();
        var themes = Themes.Names.Select(name =>
        {
            Theme t = Themes.Get(name);
            Border Dash(string color, double width) => new() { Width = width, Height = 5, CornerRadius = new CornerRadius(3), Background = Look.Make(color), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 4, 0) };
            var colors = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 0), Children = { Dash(t.Colors["cpu"], 26), Dash(t.Colors["gpu"], 26), Dash(t.Colors["eth"], 26) } };
            var card = new Border { Background = Look.Make(t.Panel), CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 14, 8, 14), Child = Stack(0, Dash(t.Text, 48), colors) };
            Button b = Push("", () =>
            {
                if (S.Theme == name) return;
                undo = ("Undo theme change", S.ToJson());
                (S.Theme, S.Background, S.Colors) = (name, t.Panel, new Dictionary<string, string>(t.Colors));
                Changed(true);
            });
            b.Content = Stack(6, card, Label(name, 13));
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            b.Padding = new Thickness(7);
            b.BorderThickness = new Thickness(2);
            b.BorderBrush = S.Theme == name ? Accent : Edge;
            AutomationProperties.SetName(b, name);
            return (FrameworkElement)b;
        });

        FrameworkElement Swatch(string name, Func<string> get, Action<string> set)
        {
            var box = new Border { Width = 40, Height = 26, CornerRadius = new CornerRadius(5), BorderBrush = FieldEdge, BorderThickness = new Thickness(1), Background = Look.Make(get()) };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Children = { box, Gap(Label(name), left: 10) } };
            Button b = Push("", () =>
            {
                using var dialog = new System.Windows.Forms.ColorDialog { FullOpen = true, AnyColor = true, Color = System.Drawing.ColorTranslator.FromHtml(get()) };
                if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                set(new Rgb(dialog.Color.R, dialog.Color.G, dialog.Color.B).ToString());
                box.Background = Look.Make(get());
                Changed();
            });
            (b.Content, b.Padding, b.Background, b.BorderBrush) = (row, new Thickness(2), Brushes.Transparent, Brushes.Transparent);
            AutomationProperties.SetName(b, name);
            return b;
        }
        FrameworkElement Color(string key, string name) => Swatch(name, () => S.Colors[key], v => S.Colors[key] = v);
        var swatches = new List<FrameworkElement> { Color("cpu", T("Processor")), Color("gpu", T("Graphics")), Color("mem", T("Memory")), Color("disk", T("Drives")) };
        swatches.AddRange(S.AdapterOrder.Where(id => S.Shows("nic:" + id)).Select(id => Color(id, panel.AdapterName(id))));
        swatches.AddRange([Color("down", T("Download")), Color("up", T("Upload")), Swatch(T("Background"), () => S.Background, v => S.Background = v)]);

        string Px(double v) => $"{v:0} px";
        var sliders = Columns(2, 26, 16,
        [
            Slide(T("Font size"), size.FontSize, 11, 24, 1, Px, v => { size.FontSize = v; Changed(); }),
            Slide(T("Graph height"), S.GraphHeight, 16, 90, 2, Px, v => { S.GraphHeight = (int)v; Changed(); }),
            Slide(T("Panel width"), Math.Max(size.Width, Settings.MinWidth(size.FontSize)), 256, 600, 4, v => Px(Math.Max(v, Settings.MinWidth(size.FontSize))), v => { size.Width = v; Changed(); }),
            Slide(T("Spacing"), S.Spacing, 6, 22, 1, Px, v => { S.Spacing = (int)v; Changed(); }),
            Slide(T("Background opacity"), S.Opacity, 75, 100, 1, v => $"{v:0}%", v => { S.Opacity = (int)v; Changed(); }),
            Slide(T("Corner rounding"), S.Corner, 0, 24, 1, Px, v => { S.Corner = (int)v; Changed(); }),
        ]);
        return Stack(20, Stack(10, Label(T("Theme"), 14, true), Columns(4, 10, 0, themes)), Stack(10, Label(T("Colors"), 14, true), Columns(3, 12, 8, swatches)), sliders,
            Choice(T("Font"), S.Font, [.. Settings.Fonts.Select(f => (f, f))], v => { S.Font = v; Changed(); }),
            Choice(T("Graph style"), S.GraphStyle, [(GraphStyle.Area, T("Area")), (GraphStyle.Line, T("Line")), (GraphStyle.Bars, T("Bars"))], v => { S.GraphStyle = v; Changed(); }),
            Check(T("Show section icons"), S.Icons, v => { S.Icons = v; Changed(); }));
    }

    private static readonly Dictionary<string, (string Id, string Name)[]> Rows = new()
    {
        ["head"] = [("clock", "Clock"), ("date", "Date"), ("uptime", "Uptime"), ("mascot", "Mascot"), ("status", "Status line")],
        ["weather"] = [("wxfeels", "Feels like, sunset"), ("wxair", "Humidity and wind"), ("wxdays", "Forecast")],
        ["cpu"] = [("cpugraph", "Graph"), ("cpuclock", "Speed"), ("cpupower", "Chip power"), ("cpufan", "Fan"), ("cpuapps", "Top programs")],
        ["gpu"] = [("gpugraph", "Graph"), ("gpuclock", "Speed"), ("gpusoc", "Second temperature"), ("gpupw", "Power"), ("vram", "Video memory")],
        ["power"] = [("powergraph", "Graph"), ("pwtoday", "Energy today")],
        ["mem"] = [("ram", "Memory"), ("memapps", "Top programs")],
        ["net"] = [("netgraph", "Graphs"), ("netip", "Address")],
        ["disk"] = [("diskfree", "Free space"), ("disktemp", "Temperatures"), ("diskactive", "Activity")],
    };

    private void Set(string id, bool visible) { if (visible) S.Hidden.Remove(id); else S.Hidden.Add(id); Changed(true); }

    private FrameworkElement ShowAndHide()
    {
        var list = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        foreach (string id in S.Order.Prepend("head")) list.Children.Add(Section(id));
        return Stack(0, Label(T("Choose what the panel shows. Drag the dotted handle to change the order, or focus it and press Alt with an arrow key."), 14, false, Soft), list);
    }

    private FrameworkElement Section(string id)
    {
        bool on = S.Shows(id);
        (string Id, string Name)[] rows = id == "more" ? [.. PanelView.DetailRows.Select(r => (r.Id, r.Label))] : Rows[id];
        List<string> items = id switch { "net" => S.AdapterOrder, "disk" => DriveLetters(), _ => [] };
        string prefix = id == "net" ? "nic:" : "drv:";
        int all = rows.Length + items.Count, shown = rows.Count(r => S.Shows(r.Id)) + items.Count(i => S.Shows(prefix + i));

        var head = new DockPanel { MinHeight = 34 };
        if (id != "head") head.Children.Add(Handle(S.Order, S.Order.IndexOf(id), PanelView.SectionName(id)));
        else head.Children.Add(new Border { Width = 36 });
        CheckBox check = Check(PanelView.SectionName(id), on, v => Set(id, v));
        ((TextBlock)check.Content).FontWeight = FontWeights.SemiBold;
        ((TextBlock)check.Content).FontSize = 15;
        Button more = Push(on ? string.Format(T("{0} of {1} shown"), shown, all) : T("Hidden"), () => { if (!open.Remove(id)) open.Add(id); Build(); });
        more.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { Label((string)more.Content, 13, false, Soft), Gap(new Glyph(14, 14, 14, 14, 1.8).Add(open.Contains(id) ? Icons.ChevronUp : Icons.ChevronDown, null, () => Soft), left: 8) } };
        (more.Background, more.BorderBrush, more.Foreground, more.FontSize) = (Brushes.Transparent, Brushes.Transparent, Soft, 13);
        AutomationProperties.SetName(more, PanelView.SectionName(id));
        DockPanel.SetDock(more, Dock.Right);
        head.Children.Add(more);
        head.Children.Add(check);
        StackPanel body = Stack(4, head);
        if (open.Contains(id))
        {
            body.Children.Add(Gap(Columns(3, 10, 4, rows.Select(r => (FrameworkElement)Check(DetailName(id, r.Id, r.Name), S.Shows(r.Id), v => Set(r.Id, v), on))), 4, 36));
            if (id is "cpu" or "mem" && S.Shows(id + "apps"))
                body.Children.Add(Gap(Slide(T("Number of programs"), id == "cpu" ? S.TopCpu : S.TopMemory, 1, 10, 1, v => $"{v:0}", v => { if (id == "cpu") S.TopCpu = (int)v; else S.TopMemory = (int)v; Changed(); }), 6, 36));
            foreach (string item in items)
            {
                string name = id == "net" ? panel.AdapterName(item) : $"{item}: {panel.Collector.Volumes.FirstOrDefault(v => v.Letter == item)?.Label}";
                var row = new DockPanel { MinHeight = 30, Margin = new Thickness(30, 2, 0, 0) };
                row.Children.Add(Handle(items, items.IndexOf(item), name));
                row.Children.Add(Check(item == "wifi" ? string.Format(T("{0} (only while connected)"), name) : name, S.Shows(prefix + item), v => Set(prefix + item, v), on));
                body.Children.Add(Target(row, items, items.IndexOf(item)));
            }
        }
        var box = new Border { BorderBrush = Edge, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 6, 0, 8), Child = body };
        return id == "head" ? box : Target(box, S.Order, S.Order.IndexOf(id));
    }

    private static string DetailName(string section, string id, string name)
    {
        string group = section == "more" ? PanelView.DetailRows.First(r => r.Id == id).Group : "";
        return group is "cpu" or "gpu" ? group.ToUpperInvariant() + ": " + T(name) : id is "mclk" or "mspd" or "tim" ? T("Memory") + ": " + T(name) : T(name);
    }

    private List<string> DriveLetters()
    {
        foreach (string letter in panel.Collector.Volumes.Select(v => v.Letter).Order()) if (!S.DriveOrder.Contains(letter)) S.DriveOrder.Add(letter);
        return S.DriveOrder;
    }

    // ---- order by dragging or with Alt and an arrow key

    private sealed record Dragged(object List, int At);

    private Button Handle<T>(List<T> list, int at, string name)
    {
        var dots = new Glyph(12, 16, 12, 16, 3).Add("M3 3 h0.01 M9 3 h0.01 M3 8 h0.01 M9 8 h0.01 M3 13 h0.01 M9 13 h0.01", null, () => Soft);
        Button b = Push("", () => { });
        (b.Content, b.Padding, b.Width, b.MinHeight, b.Background, b.BorderBrush, b.Cursor) = (dots, new Thickness(2), 28, 30, Brushes.Transparent, Brushes.Transparent, Cursors.SizeAll);
        AutomationProperties.SetName(b, name);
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
            if (!Settings.Move(list, at, at + (key == Key.Up ? -1 : 1))) return;
            Changed(true);
            Dispatcher.BeginInvoke(() => FocusHandle(content, name), System.Windows.Threading.DispatcherPriority.Input);
        };
        DockPanel.SetDock(b, Dock.Left);
        b.Margin = new Thickness(0, 0, 8, 0);
        return b;
    }

    private static bool FocusHandle(DependencyObject root, string name)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject c = VisualTreeHelper.GetChild(root, i);
            if (c is Button { Cursor: not null } b && AutomationProperties.GetName(b) == name) return b.Focus();
            if (FocusHandle(c, name)) return true;
        }
        return false;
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
            line.BorderBrush = d.At == at ? Brushes.Transparent : Accent;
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

    // ---- weather

    private FrameworkElement Weather()
    {
        var list = new StackPanel();
        for (int i = 0; i < S.Cities.Count; i++)
        {
            City c = S.Cities[i];
            int at = i;
            var row = new DockPanel { MinHeight = 40 };
            row.Children.Add(Handle(S.Cities, at, c.Name));
            Button remove = Push(T("Remove"), () => { S.Cities.RemoveAt(at); Changed(true); });
            remove.IsEnabled = S.Cities.Count > 1;
            DockPanel.SetDock(remove, Dock.Right);
            row.Children.Add(remove);
            TextBox brief = Input(c.Short, 84, c.Name, v => { c.Short = v.Trim(); Changed(); });
            brief.MaxLength = 6;
            brief.Margin = new Thickness(8, 0, 8, 0);
            DockPanel.SetDock(brief, Dock.Right);
            row.Children.Add(brief);
            row.Children.Add(Label(c.Name));
            list.Children.Add(Target(row, S.Cities, at));
        }
        StackPanel page = Stack(18, Choice(T("Forecast"), S.ForecastDays, [(3, T("3 days")), (5, T("5 days"))], v => { S.ForecastDays = v; Changed(); }),
            Stack(8, Label(T("Cities"), 14, true), Label(T("Up to five. The first one opens by default; the short name goes on its tab."), 14, false, Soft), list));
        if (S.Cities.Count < Settings.MaxCities) page.Children.Add(Gap(Stack(8, Label(T("Add a city"), 14, true), CitySearch(panel.Weather, S.Language, city =>
        {
            if (S.Cities.Count >= Settings.MaxCities || S.Cities.Any(c => c.Latitude == city.Latitude && c.Longitude == city.Longitude)) return;
            S.Cities.Add(city);
            Changed(true);
        })), 18));
        page.Children.Add(Gap(Label(T("Weather data: Open-Meteo.com (CC BY 4.0)"), 13, false, Soft), 18));
        return page;
    }

    /// <summary>A search field; the places it finds are buttons.</summary>
    internal static FrameworkElement CitySearch(WeatherService weather, string language, Action<City> chosen, double tallest = double.PositiveInfinity)
    {
        TextBox box = Input("", 260, T("Add a city"), null);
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
            if (found is null || found.Count == 0) { results.Children.Add(Label(T(found is null ? "The search did not work. Check the connection." : "No city found"), 14, false, Soft)); return; }
            foreach ((City city, string place) in found)
            {
                Button b = Push(city.Name + (place.Length > 0 ? ", " + place : ""), () => chosen(city));
                b.Margin = new Thickness(0, 0, 0, 4);
                results.Children.Add(b);
            }
        }
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Find(); } };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Children = { box, Gap(Push(T("Search"), Find), left: 8) } };
        return Stack(0, row, new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = tallest, Content = results });
    }

    // ---- warnings

    private FrameworkElement Warnings()
    {
        IEnumerable<FrameworkElement> Pair(string key, string name, bool temperature, int min, int max)
        {
            Limit l = S.Limits[key];
            string Show(double v) => temperature ? Format.Temperature(v, S.Fahrenheit) : $"{v:0}%";
            yield return Slide(string.Format(T("{0}, amber"), name), l.Amber, min, max, 1, v => Show(Math.Min(v, l.Red - 1)), v => { l.Amber = Math.Min((int)v, l.Red - 1); Changed(); });
            yield return Slide(string.Format(T("{0}, red"), name), l.Red, min, max, 1, v => Show(Math.Max(v, l.Amber + 1)), v => { l.Red = Math.Max((int)v, l.Amber + 1); Changed(); });
        }
        return Stack(20, Label(T("A value turns amber at the first limit and red at the second. A temperature must stay over the limit for 5 seconds, so short peaks do not flicker."), 14, false, Soft),
            Stack(12, Label(T("Temperature"), 14, true), Columns(2, 26, 14, [.. Pair("cpu", T("Processor"), true, 40, 110), .. Pair("gpu", T("Graphics"), true, 40, 110), .. Pair("disk", T("Drives"), true, 30, 90)])),
            Stack(12, Label(T("Space in use"), 14, true), Columns(2, 26, 14, [.. Pair("full", T("Drives"), false, 50, 100), .. Pair("mem", T("Memory and video"), false, 50, 100)])),
            Check(T("Warn in the panel when the VPN disconnects"), S.WarnVpn, v => { S.WarnVpn = v; Changed(); }));
    }

    // ---- general

    private FrameworkElement General()
    {
        StackPanel page = Stack(14,
            Choice(T("Screen edge"), S.Edge, [(ScreenEdge.Right, T("Right")), (ScreenEdge.Left, T("Left"))], v => { S.Edge = v; Changed(); }),
            Choice(T("Layer"), S.Layer, [(PanelLayer.BehindWindows, T("Behind windows")), (PanelLayer.AlwaysOnTop, T("Always on top"))], v => { S.Layer = v; Changed(); }),
            Choice(T("When too tall"), S.TooTall, [(WhenTooTall.Shorten, T("Shorten")), (WhenTooTall.Scroll, T("Scroll"))], v => { S.TooTall = v; Changed(); }),
            Choice(T("Temperature"), S.Fahrenheit, [(false, "°C"), (true, "°F")], v => { S.Fahrenheit = v; Changed(); }),
            Choice(T("Refresh every"), S.RefreshSeconds, [(1, "1 s"), (2, "2 s"), (5, "5 s")], v => { S.RefreshSeconds = v; Changed(); }),
            Choice(T("Language"), S.Language, [("en", "English"), ("tr", "Türkçe")], v => { S.Language = v; Changed(true); }),
            Check(T("Clicking a value opens its app or folder"), S.Clicks, v => { S.Clicks = v; Changed(); }),
            Check(T("Remember font size and width for each display (monitor, TV)"), S.PerDisplay, v => { S.PerDisplay = v; Changed(); }),
            Check(T("Start with Windows"), S.StartWithWindows, v => { S.StartWithWindows = v; Changed(); }),
            Check(T("Tell me when there is a new version"), S.LookForUpdates, v => { S.LookForUpdates = v; Changed(); }),
            Check(T("Lock the position"), S.LockPosition, v => { S.LockPosition = v; Changed(); }),
            Label(T("Unlocked: drag the clock up or down to move the panel."), 13, false, Soft));
        page.Children.Add(Gap(Stack(10, Label(T("Sensors"), 14, true), SensorTable()), 18));
        page.Children.Add(Gap(Stack(10, Label(T("Networks"), 14, true), NetworkTable()), 18));
        if (panel.Collector.Volumes.Count == 0) return page;
        // A table: one line per drive, the same columns for all.
        var drives = new Grid();
        foreach (GridLength w in (GridLength[])[new(28), new(1, GridUnitType.Star), new(124), new(236)]) drives.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        void Put(FrameworkElement e, int row, int column)
        {
            Grid.SetRow(e, row);
            Grid.SetColumn(e, column);
            drives.Children.Add(e);
        }
        drives.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Put(Label(T("Drive"), 13, false, Soft), 0, 1);
        Put(Gap(Label(T("Type"), 13, false, Soft), left: 2), 0, 2);
        Put(Gap(Label(T("Temperature from"), 13, false, Soft), left: 10), 0, 3);
        string none = T("No temperature");
        foreach (var v in panel.Collector.Volumes)
        {
            string letter = v.Letter;
            int line = drives.RowDefinitions.Count;
            drives.RowDefinitions.Add(new RowDefinition { Height = new GridLength(42) });
            (DriveKind Kind, string Text)[] kinds = [(DriveKind.Auto, T("Automatic")), (DriveKind.Ssd, "SSD"), (DriveKind.Hdd, "HDD"), (DriveKind.Cloud, T("Cloud"))];
            var icon = new Grid();
            void Draw()
            {
                DriveKind kind = S.DriveKinds.GetValueOrDefault(letter) is var k && k != DriveKind.Auto ? k : v.Kind;
                (Geometry fill, Geometry stroke) = Icons.Get(kind switch { DriveKind.Ssd => "ssd", DriveKind.Hdd => "hdd", _ => "cloud" });
                icon.Children.Clear();
                icon.Children.Add(new Glyph(20, 20, 20, 20) { HorizontalAlignment = HorizontalAlignment.Left }.Add(fill, () => Look.Fade(Soft, 0.26), null).Add(stroke, null, () => Soft));
            }
            Draw();
            Put(icon, line, 0);
            TextBlock name = Label($"{letter}: {v.Label}");
            (name.TextWrapping, name.TextTrimming) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
            Put(name, line, 1);
            ComboBox type = Combo([.. kinds.Select(k => k.Text)], Array.FindIndex(kinds, k => k.Kind == S.DriveKinds.GetValueOrDefault(letter)), i => { S.DriveKinds[letter] = kinds[i].Kind; Draw(); Changed(); });
            AutomationProperties.SetName(type, $"{letter}: {T("Type")}");
            Put(type, line, 2);
            // No entry: automatic. Empty: no temperature. Otherwise the chosen disk.
            string? now = S.DriveSensors.GetValueOrDefault(letter);
            string? auto = panel.Collector.FoundDisk(letter);
            List<string> disks = [auto is null ? T("Automatic") : string.Format(T("Automatic: {0}"), auto), none, .. panel.Collector.DiskNames.Append(now).OfType<string>().Where(d => d.Length > 0).Distinct().Order()];
            ComboBox sensor = Combo([.. disks], now switch { null => 0, "" => 1, _ => disks.IndexOf(now, 2) }, i => { if (i == 0) S.DriveSensors.Remove(letter); else S.DriveSensors[letter] = i == 1 ? "" : disks[i]; Changed(); });
            AutomationProperties.SetName(sensor, $"{letter}: {T("Temperature from")}");
            Put(Gap(sensor, left: 8), line, 3);
        }
        page.Children.Add(Gap(Stack(10, Label(T("Drives"), 14, true), drives), 18));
        return page;
    }

    /// <summary>Two columns: a name with its icon, and a list.</summary>
    private static Grid ChoiceTable(params (string Icon, string Name, ComboBox List)[] lines)
    {
        var table = new Grid();
        foreach (GridLength w in (GridLength[])[new(28), new(1, GridUnitType.Star), new(360)]) table.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        foreach ((string icon, string name, ComboBox list) in lines)
        {
            int row = table.RowDefinitions.Count;
            table.RowDefinitions.Add(new RowDefinition { Height = new GridLength(42) });
            (Geometry fill, Geometry stroke) = Icons.Get(icon);
            AutomationProperties.SetName(list, name);
            FrameworkElement[] cells = [new Glyph(20, 20, 20, 20) { HorizontalAlignment = HorizontalAlignment.Left }.Add(fill, () => Look.Fade(Soft, 0.26), null).Add(stroke, null, () => Soft), Label(name), list];
            for (int c = 0; c < cells.Length; c++)
            {
                Grid.SetRow(cells[c], row);
                Grid.SetColumn(cells[c], c);
                table.Children.Add(cells[c]);
            }
        }
        return table;
    }

    private static string Automatic(string? found) => string.IsNullOrEmpty(found) ? T("Automatic") : string.Format(T("Automatic: {0}"), found);

    /// <summary>A list with "Automatic" on top. A choice that is missing now stays visible.</summary>
    private ComboBox Source(string? found, IEnumerable<(string Id, string Text)> all, string chosen, Action<string> set)
    {
        List<(string Id, string Text)> entries = [.. all];
        if (chosen.Length > 0 && !entries.Any(e => string.Equals(e.Id, chosen, StringComparison.OrdinalIgnoreCase))) entries.Insert(0, (chosen, string.Format(T("{0} (not found)"), chosen)));
        return Combo([Automatic(found), .. entries.Select(e => e.Text)], chosen.Length == 0 ? 0 : 1 + entries.FindIndex(e => string.Equals(e.Id, chosen, StringComparison.OrdinalIgnoreCase)), i =>
        {
            set(i == 0 ? "" : entries[i - 1].Id);
            panel.ReadNow();
            Changed(true);
        });
    }

    private FrameworkElement SensorTable()
    {
        Collector source = panel.Collector;
        var lines = new List<(string, string, ComboBox)>();
        bool aida = source.Feed == FeedState.Live;
        (bool installed, bool live, string? driver) = source.Service;
        if (source.TemperatureSensors.Count > 0 || S.CpuSensor.Length > 0) lines.Add(("cpu", T("Processor"), Source(source.FoundCpuSensor, source.TemperatureSensors, S.CpuSensor, v => S.CpuSensor = v)));
        if (source.FanSensors.Count > 0 || S.FanSensor.Length > 0) lines.Add(("fan", T("Fan"), Source(source.FoundFan, source.FanSensors, S.FanSensor, v => S.FanSensor = v)));
        if (source.GraphicsCards.Count > 0 || S.GraphicsCard.Length > 0)
            lines.Add(("gpu", T("Graphics card"), Source(source.FoundCard, source.GraphicsCards.Select(n => (n, n)), S.GraphicsCard, v => S.GraphicsCard = v)));
        else if (source.AidaCards.Count > 0)
            lines.Add(("gpu", T("Graphics card"), Source(null, source.AidaCards.Select(n => (n.ToString(), "GPU " + n)), S.GpuNumber == 0 ? "" : S.GpuNumber.ToString(), v => S.GpuNumber = v.Length == 0 ? 0 : int.Parse(v))));
        var all = new List<FrameworkElement>();
        all.Add(SensorCard(installed, live, driver, aida));
        if (lines.Count > 0) all.Add(ChoiceTable([.. lines]));
        all.Add(Check(T("Use AIDA64 for missing values when it is running"), S.UseAida, v => { S.UseAida = v; panel.ReadNow(); Changed(true); }));
        return Stack(10, [.. all]);
    }

    private string? working, sensorProblem;

    /// <summary>What the sensor service does, with buttons to add and remove it.</summary>
    private Border SensorCard(bool installed, bool live, string? driver, bool aida)
    {
        string now = working
            ?? (live ? driver is null ? T("The sensor service runs, but the driver PawnIO is missing: only disks have a temperature.") : string.Format(T("The sensor service runs, PawnIO {0}"), driver)
            : installed ? T("The sensor service gives no values. \"Repair\" sets it up again.")
            : aida ? T("From AIDA64. The sensor service of PC Panel is not installed.")
            : T("Not installed. Windows gives these values only to a driver. Installing asks for administrator rights and downloads PawnIO when it is missing."));
        StackPanel text = Stack(2, Label(T("Processor temperature, fan and disks")), Label(now, 13, false, Soft));
        if (sensorProblem is not null) text.Children.Add(Gap(Label(sensorProblem, 13, false, Attention), 4));
        var line = new DockPanel();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        void Add(string name, bool install, bool primary)
        {
            Button b = Push(name, () => ChangeSensors(install), primary);
            b.IsEnabled = working is null;
            b.Margin = new Thickness(buttons.Children.Count == 0 ? 14 : 8, 0, 0, 0);
            buttons.Children.Add(b);
        }
        if (SensorPart.Possible || panel.Collector.IsSample)
        {
            if (!installed) Add(T("Install"), true, true);
            else if (!live) Add(T("Repair"), true, true);
            else if (driver is null) Add(T("Install PawnIO"), true, true);
            if (installed) Add(T("Remove"), false, false);
        }
        DockPanel.SetDock(buttons, Dock.Right);
        line.Children.Add(buttons);
        line.Children.Add(text);
        return new Border { BorderBrush = Edge, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 10, 14, 10), Child = line };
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

    /// <summary>Which adapter the main line and the VPN line show.</summary>
    private Grid NetworkTable()
    {
        IReadOnlyList<string> names = panel.Collector.AdapterChoices;
        string? Found(string id, string chosen) => chosen.Length == 0 && names.Contains(panel.AdapterName(id)) ? panel.AdapterName(id) : null;
        return ChoiceTable(
            ("eth", T("Main network"), Source(Found("eth", S.MainAdapter), names.Select(n => (n, n)), S.MainAdapter, v => S.MainAdapter = v)),
            ("vpn", "VPN", Source(Found("vpn", S.VpnAdapter), names.Select(n => (n, n)), S.VpnAdapter, v => S.VpnAdapter = v)));
    }

    private static ComboBox Combo(string[] items, int selected, Action<int> set)
    {
        var c = new ComboBox { Height = 34, VerticalAlignment = VerticalAlignment.Center };
        foreach (string i in items) c.Items.Add(new ComboBoxItem { Content = i });
        c.SelectedIndex = Math.Max(0, selected);
        c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0) set(c.SelectedIndex); };
        return c;
    }
}
