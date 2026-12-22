using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using PcPanel.Core;
using PcPanel.Desktop;
using static PcPanel.Texts;

namespace PcPanel;

/// <summary>What a click opens. Null when clicks are turned off.</summary>
internal sealed record PanelActions(Action Tasks, Action Gpu, Action Aida, Action Service, Action Network, Action<string> Drive, Action<City> Forecast, Action NewVersion, Action Changed);

/// <summary>
/// Builds the panel from the settings and fills it with values. The parts are built again only when
/// their number changes; every second only texts and graphs are updated.
/// </summary>
internal sealed class PanelView
{
    public static readonly (string Id, string Group, string Label)[] DetailRows =
    [
        ("cpuboard", "cpu", "Board sensor"), ("mult", "cpu", "Multiplier"), ("fsb", "cpu", "FSB"), ("vcore", "cpu", "Core voltage"), ("vid", "cpu", "VID"),
        ("gpudyn", "gpu", "Shared memory"),
        ("free", "mem", "Free memory"), ("virt", "mem", "Virtual memory"), ("mclk", "mem", "Speed"), ("mspd", "mem", "Type"), ("ratio", "mem", "DRAM:FSB ratio"), ("tim", "mem", "Timings"),
        ("link", "net", "Link speed"), ("extip", "net", "External IP"),
        ("d2", "disk", "Second drive sensor"),
        ("board", "board", "Motherboard"), ("aux", "board", "Aux"),
    ];

    public static string SectionName(string id) => id switch
    {
        "head" => T("Clock and mascot"), "weather" => T("Weather"), "cpu" => T("Processor"), "gpu" => T("Graphics"), "mem" => T("Memory"), "net" => T("Network"), "disk" => T("Drives"), "power" => T("Power"), "board" => T("Board"), _ => T("Details"),
    };

    private readonly PanelActions actions;
    private readonly Func<City, WeatherService.State> weather;
    private readonly ScrollViewer scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
    private readonly List<Action> updates = [];
    private readonly List<FrameworkElement> opened = [];
    private Settings settings;
    private Look look;
    private StackPanel stack = new();
    private Snapshot data = new();
    private Assessment state = new([], new Dictionary<string, Level>());
    private string builtKey = "";
    private int revision, shortened, city;
    private bool issuesOpen;
    private double width = 372, maxHeight = 1360;

    public Border Root { get; } = new();
    public double WantedHeight { get; private set; } = 600;
    public FrameworkElement? DragArea { get; private set; }

    public PanelView(Settings settings, PanelActions actions, Func<City, WeatherService.State> weather)
    {
        (this.settings, this.actions, this.weather) = (settings, actions, weather);
        look = new Look(settings, 14);
        Root.Child = scroll;
    }

    public void Apply(Settings s, double fontSize, double panelWidth, double largestHeight)
    {
        settings = s;
        (width, maxHeight) = (Math.Max(panelWidth, Settings.MinWidth(fontSize)), largestHeight);
        look = new Look(s, fontSize);
        Texts.Language = s.Language;
        if (city >= s.Cities.Count) city = 0;
        Root.Background = look.Panel;
        Root.CornerRadius = new CornerRadius(s.Corner);
        Root.Width = double.NaN;
        TextElement(Root);
        revision++;
    }

    public double Width => width;

    private void TextElement(FrameworkElement e)
    {
        System.Windows.Documents.TextElement.SetFontFamily(e, look.Font);
        System.Windows.Documents.TextElement.SetFontSize(e, look.Size);
        System.Windows.Documents.TextElement.SetForeground(e, look.Text);
        TextOptions.SetTextFormattingMode(e, TextFormattingMode.Display);
        e.UseLayoutRounding = true;
    }

    /// <returns>True when the wanted height changed.</returns>
    public bool Show(Snapshot snapshot, Assessment assessment)
    {
        (data, state) = (snapshot, assessment);
        if (state.Issues.Count < 2) issuesOpen = false;
        string key = Key();
        if (key == builtKey) { foreach (Action u in updates) u(); return false; }
        builtKey = key;
        double before = WantedHeight;
        bool mayShorten = settings.TooTall == WhenTooTall.Shorten;
        for (shortened = 0; ; shortened++)
        {
            Build();
            foreach (Action u in updates) u();
            stack.Measure(new Size(width, double.PositiveInfinity));
            WantedHeight = Math.Ceiling(stack.DesiredSize.Height);
            // Opened lists scroll; they do not decide how short the main part must be.
            double main = WantedHeight - opened.Sum(e => e.DesiredSize.Height);
            if (!mayShorten || main <= maxHeight || shortened == 3) break;
        }
        stack.InvalidateMeasure();
        double offset = scroll.VerticalOffset;
        scroll.Content = stack;
        scroll.ScrollToVerticalOffset(offset);
        return Math.Abs(before - WantedHeight) > 0.5;
    }

    /// <summary>Everything that changes which parts exist.</summary>
    private string Key()
    {
        // Hidden weather is not asked for either.
        WeatherService.State w = settings.Shows("weather") ? weather(settings.Cities[city]) : new(null, false);
        return string.Join('|', revision, data.NewVersion, issuesOpen, state.Issues.Count switch { 0 => 0, 1 => 1, _ => 2 }, issuesOpen ? string.Join(',', state.Issues.Select(i => i.Kind + i.Subject)) : "",
            string.Join(',', Shown(data.Adapters).Select(a => a.Id + a.Connected + a.Name)), string.Join(',', Shown(data.Drives).Select(d => d.Letter + d.Kind + d.HasSensor + (d.Activity is not null))),
            string.Join(',', data.Absent.Order()), data.GpuSecondName, data.VideoTotal is null, data.TopCpu.Count, data.TopMemory.Count, data.GpuLoad is null, city, w.Report?.Fetched.UtcTicks, w.Failed, Today(settings.Cities[city]), settings.DetailsOpen);
    }

    /// <summary>The date in the city, not on this PC.</summary>
    private static DateOnly Today(City c)
    {
        try { return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.Now, TimeZoneInfo.FindSystemTimeZoneById(c.TimeZone)).DateTime); }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException) { return DateOnly.FromDateTime(DateTime.Now); }
    }

    private IEnumerable<AdapterInfo> Shown(IReadOnlyList<AdapterInfo> all) =>
        settings.AdapterOrder.Where(id => settings.Shows("nic:" + id)).Select(id => all.FirstOrDefault(a => a.Id == id)).OfType<AdapterInfo>()
            .Where(a => a.Id switch
            {
                // A PC without a VPN has no VPN line; a known or chosen one stays visible when it is off.
                "vpn" => a.Exists || settings.VpnAdapter.Length > 0 || settings.KnownVpn.Length > 0,
                "wifi" => a.Connected,
                // A laptop on Wi-Fi does not need to hear that its cable is missing.
                "eth" => a.Connected || settings.MainAdapter.Length > 0 || (a.Exists && !all.Any(w => w is { Id: "wifi", Connected: true })),
                _ => a.Exists,
            });

    private IEnumerable<DriveInfoLine> Shown(IReadOnlyList<DriveInfoLine> all) =>
        all.Where(d => settings.Shows("drv:" + d.Letter)).OrderBy(d => settings.DriveOrder.IndexOf(d.Letter) is int i && i >= 0 ? i : 100).ThenBy(d => d.Letter);

    // ---------------------------------------------------------------- building blocks

    private const string NoIcon = "no icon";

    private TextBlock Txt(Func<string> get, Brush? color = null, double em = 1, bool bold = false, bool wrap = false)
    {
        var t = new TextBlock { FontSize = look.Em(em), Foreground = color ?? look.Text, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap, TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        System.Windows.Documents.Typography.SetNumeralAlignment(t, FontNumeralAlignment.Tabular);
        updates.Add(() => { string s = get(); if (t.Text != s) t.Text = s; });
        return t;
    }

    private void On(Action update) => updates.Add(update);

    private static T At<T>(T e, double left = 0, double top = 0, double right = 0, double bottom = 0) where T : FrameworkElement
    {
        e.Margin = new Thickness(left, top, right, bottom);
        return e;
    }

    /// <summary>A row: the part marked as filler takes the free width.</summary>
    private static Grid Row(double gap, int filler, params UIElement[] parts)
    {
        var g = new Grid();
        for (int i = 0; i < parts.Length; i++)
        {
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = i == filler ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Grid.SetColumn(parts[i], i);
            // A left-out icon leaves no gap behind.
            if (i > 0 && parts[i - 1] is not FrameworkElement { Tag: NoIcon } && parts[i] is FrameworkElement f) f.Margin = new Thickness(f.Margin.Left + gap, f.Margin.Top, f.Margin.Right, f.Margin.Bottom);
            g.Children.Add(parts[i]);
        }
        return g;
    }

    private static StackPanel Column(double gap, params UIElement?[] parts)
    {
        var s = new StackPanel();
        foreach (UIElement? p in parts)
        {
            if (p is null) continue;
            if (s.Children.Count > 0 && p is FrameworkElement f) f.Margin = new Thickness(f.Margin.Left, f.Margin.Top + gap, f.Margin.Right, f.Margin.Bottom);
            s.Children.Add(p);
        }
        return s;
    }

    private TextBlock Right(TextBlock t, double minEm)
    {
        t.MinWidth = look.Em(minEm);
        t.TextAlignment = TextAlignment.Right;
        return t;
    }

    private UIElement Icon(string id, Brush color, double em = 1.35)
    {
        if (!settings.Icons) return new FrameworkElement { Width = 0, Height = 0, Tag = NoIcon };
        (Geometry fill, Geometry line) = Icons.Get(id);
        Brush soft = Look.Fade(color, 0.26);
        return new Glyph(look.Em(em), look.Em(em), 20, 20).Add(fill, () => soft, null).Add(line, null, () => color);
    }

    private FrameworkElement Warning(Func<Level> level, double em = 1.05)
    {
        Level now = Level.Amber;
        var triangle = new Glyph(look.Em(em), look.Em(em), 20, 20, 2);
        triangle.Add(Icons.Warning, () => look.For(now, look.Amber), () => look.For(now, look.Amber)).Add(Icons.WarningMark, null, () => look.Solid);
        AutomationProperties.SetName(triangle, "Warning");
        On(() =>
        {
            Level l = level();
            triangle.Visibility = l == Level.Ok ? Visibility.Collapsed : Visibility.Visible;
            if (l != Level.Ok && l != now) { now = l; triangle.InvalidateVisual(); }
        });
        return triangle;
    }

    private Glyph Chevron(bool up) => new Glyph(14, 14, 14, 14, 1.8).Add(up ? Icons.ChevronUp : Icons.ChevronDown, null, () => look.Text);

    private Hit Click(UIElement content, string name, Action? run) => new(look, content, name, settings.Clicks ? run : null) { MinHeight = 24 };

    private string Temp(double? c) => Format.Temperature(c, settings.Fahrenheit);

    // ---------------------------------------------------------------- parts

    private void Build()
    {
        updates.Clear();
        opened.Clear();
        DragArea = null;
        stack = new StackPanel { Margin = new Thickness(18) };
        TextElement(stack);
        FrameworkElement? head = settings.Shows("head") ? Head() : null;
        if (head is not null) stack.Children.Add(head);
        if (settings.Shows("head") && settings.Shows("status")) stack.Children.Add(At(Status(), top: stack.Children.Count > 0 ? settings.Spacing : 0));
        foreach (string id in settings.Order.Where(settings.Shows))
        {
            FrameworkElement? part = id switch { "weather" => Weather(), "cpu" => Cpu(), "gpu" => Gpu(), "power" => PowerPart(), "mem" => Memory(), "net" => Network(), "disk" => DriveList(), _ => Details() };
            if (part is null) continue;
            if (stack.Children.Count > 0) stack.Children.Add(new Border { Height = 1, Background = look.Line, Margin = new Thickness(0, settings.Spacing, 0, 0) });
            stack.Children.Add(At(part, top: stack.Children.Count > 0 ? settings.Spacing : 0));
        }
        if (shortened > 0)
            stack.Children.Add(At(Txt(() => T(shortened switch { 1 => "Shortened to fit: programs hidden", 2 => "Shortened to fit: programs and forecast hidden", _ => "Shortened to fit: programs, forecast and details hidden" }), look.Dim, 0.92, wrap: true), top: settings.Spacing));
    }

    private FrameworkElement? Head()
    {
        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        CultureInfo culture = CultureInfo.GetCultureInfo(settings.Language == "tr" ? "tr-TR" : "en-US");
        if (settings.Shows("clock"))
        {
            var time = Txt(() => data.Now.ToString("HH:mm", CultureInfo.InvariantCulture), em: 2.9, bold: true);
            var seconds = At(Txt(() => data.Now.ToString("ss", CultureInfo.InvariantCulture), look.Dim, 1.22), left: 5, bottom: look.Em(0.38));
            seconds.VerticalAlignment = VerticalAlignment.Bottom;
            var clock = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-1, -look.Em(0.55), 0, -look.Em(0.2)) };
            clock.Children.Add(time);
            clock.Children.Add(seconds);
            left.Children.Add(clock);
        }
        if (settings.Shows("date")) left.Children.Add(At(Txt(() => data.Now.ToString(settings.Language == "tr" ? "d MMMM dddd" : "dddd, MMMM d", culture)), top: 2));
        if (settings.Shows("uptime")) left.Children.Add(Txt(() => data.Machine + ", " + string.Format(T("up {0}"), data.Uptime.Days > 0 ? string.Format(T("{0}d {1}h {2}m"), data.Uptime.Days, data.Uptime.Hours, data.Uptime.Minutes) : string.Format(T("{0}h {1}m"), data.Uptime.Hours, data.Uptime.Minutes)), look.Dim));
        bool mascot = settings.Shows("mascot");
        if (left.Children.Count == 0 && !mascot) return null;
        var parts = new List<UIElement> { left };
        if (mascot)
        {
            var m = new Mascot(look);
            On(() =>
            {
                Issue? top = state.Issues.FirstOrDefault();
                m.Set(top switch { null => Mood.Calm, { Kind: IssueKind.NoSensors } => Mood.Asleep, { Level: Level.Red } => Mood.Alarmed, _ => Mood.Worried }, top?.Kind == IssueKind.Temperature);
            });
            parts.Add(m);
        }
        Grid row = Row(12, 0, [.. parts]);
        row.Background = Brushes.Transparent;
        DragArea = row;
        return row;
    }

    private string Say(Issue i)
    {
        string subject = i.Subject switch { "cpu" => T("Processor"), "gpu" => T("Graphics"), "mem" => T("Memory"), "vram" => T("Video memory"), _ => string.Format(T("Drive {0}"), i.Subject) };
        return i.Kind switch
        {
            IssueKind.Vpn => string.Format(T("{0} is disconnected"), data.Adapters.FirstOrDefault(a => a.Id == "vpn")?.Name ?? "VPN"),
            IssueKind.NoSensors => T(i.Subject == "service" ? "No sensor data. The sensor service does not run" : "No sensor data. Open AIDA64"),
            IssueKind.Temperature => string.Format(T("{0} at {1}"), subject, Temp(i.Value)),
            _ when i.Subject.Length == 1 => string.Format(T("Drive {0} is {1} full, {2} left"), i.Subject, Format.Percent(i.Value), Format.Space(i.Free)),
            _ => string.Format(T("{0} is {1} full"), subject, Format.Percent(i.Value)),
        };
    }

    private Action ActionFor(Issue i) => i.Kind switch
    {
        IssueKind.Vpn => actions.Network, IssueKind.NoSensors => i.Subject == "service" ? actions.Service : actions.Aida, _ when i.Subject == "gpu" => actions.Gpu, _ when i.Subject.Length == 1 => () => actions.Drive(i.Subject), _ => actions.Tasks,
    };

    private Glyph Unplugged() => new Glyph(look.Em(1.15), look.Em(1.15), 20, 20, 1.6).Add(Icons.Unplugged, null, () => look.Text);

    private FrameworkElement Status()
    {
        // A newer version is worth a word only while nothing is wrong.
        if (state.Issues.Count == 0 && data.NewVersion is string version)
        {
            string news = string.Format(T("PC Panel {0} is available"), version);
            return Click(Txt(() => news, look.Text), T("Open the download page"), actions.NewVersion);
        }
        if (state.Issues.Count == 0) return Txt(() => T("Everything is within your limits"), look.Dim);
        Issue? Top() => state.Issues.FirstOrDefault();
        var warn = Warning(() => Top()?.Level ?? Level.Ok, 1.15);
        var plug = Unplugged();
        On(() => plug.Visibility = Top()?.Kind == IssueKind.NoSensors ? Visibility.Visible : Visibility.Collapsed);
        var signs = new Grid();
        signs.Children.Add(warn);
        signs.Children.Add(plug);
        var text = Txt(() => Top() is not Issue i ? "" : issuesOpen ? string.Format(T("{0} things need attention"), state.Issues.Count) : Say(i), wrap: true);
        var more = Txt(() => state.Issues.Count > 1 && !issuesOpen ? "+" + (state.Issues.Count - 1) : "", bold: true);
        var frame = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(look.Em(0.75), look.Em(0.45), look.Em(0.75), look.Em(0.45)), Child = Row(8, 1, signs, text, more) };
        On(() =>
        {
            Level l = Top()?.Level ?? Level.Ok;
            frame.BorderBrush = look.For(l, look.Dim);
            frame.Background = look.BackFor(l);
        });
        var button = new Hit(look, frame, "", () =>
        {
            if (state.Issues.Count == 1) { if (settings.Clicks) ActionFor(state.Issues[0])(); return; }
            issuesOpen = !issuesOpen;
            actions.Changed();
        });
        On(() => AutomationProperties.SetName(button, text.Text));
        if (!issuesOpen) return button;
        var list = new StackPanel { Margin = new Thickness(look.Em(0.75), look.Em(0.4), 0, 0) };
        for (int n = 0; n < state.Issues.Count; n++)
        {
            int at = n;
            Issue? Item() => at < state.Issues.Count ? state.Issues[at] : null;
            UIElement sign = Item()?.Kind == IssueKind.NoSensors ? Unplugged() : Warning(() => Item()?.Level ?? Level.Ok);
            list.Children.Add(Click(Row(8, 1, sign, Txt(() => Item() is Issue i ? Say(i) : "", wrap: true)), "", () => { if (Item() is Issue i) ActionFor(i)(); }));
        }
        opened.Add(list);
        return Column(0, button, list);
    }

    // ---- weather

    private static string SkyName(Sky s, bool night) => T(s switch { Sky.Sun => night ? "Clear" : "Sunny", Sky.Part => "Partly cloudy", Sky.Fog => "Fog", Sky.Rain => "Rain", Sky.Snow => "Snow", Sky.Thunder => "Thunderstorm", _ => "Cloudy" });

    private Glyph SkyIcon(Sky sky, bool night, double em)
    {
        var g = new Glyph(look.Em(em), look.Em(em), 48, 48, 1);
        bool alone = sky == Sky.Sun;
        if (sky is Sky.Sun or Sky.Part)
        {
            Geometry light = night
                ? Icons.Parse(alone ? "M28 10 A14 14 0 1 0 38 30 A12 12 0 0 1 28 10 Z" : "M20 5 A9 9 0 1 0 26 18 A8 8 0 0 1 20 5 Z")
                : new EllipseGeometry(alone ? new Point(24, 24) : new Point(17, 15), alone ? 13 : 8, alone ? 13 : 8);
            g.Add(light, () => look.Sun, null);
        }
        if (!alone) g.Add(Icons.SkyCloud, () => look.Cloud, null);
        (string marks, Brush color, double w) = sky switch
        {
            Sky.Rain => ("M16 38 L12.5 46 M26 38 L22.5 46 M36 38 L32.5 46", look.Rain, 4.0),
            Sky.Snow => ("M11.6 42 h6.8 M13.3 39.1 l3.4 5.8 M16.7 39.1 l-3.4 5.8 M27.6 42 h6.8 M29.3 39.1 l3.4 5.8 M32.7 39.1 l-3.4 5.8", look.Text, 2.2),
            Sky.Thunder => ("M26 35 L20 42 H27 L22 48", look.Sun, 3.0),
            Sky.Fog => ("M9 39 H37 M13 44 H41", look.Dim, 3.0),
            _ => ("", look.Text, 1.0),
        };
        if (marks.Length > 0) g.Add(Icons.Parse(marks).GetWidenedPathGeometry(new Pen(color, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }), () => color, null);
        return g;
    }

    private FrameworkElement Weather()
    {
        City c = settings.Cities[city];
        WeatherService.State w = weather(c);
        var tabs = new StackPanel { Orientation = Orientation.Horizontal };
        if (settings.Cities.Count > 1)
            for (int i = 0; i < settings.Cities.Count; i++)
            {
                int index = i;
                City tab = settings.Cities[i];
                var label = Txt(() => tab.Short.Length > 0 ? tab.Short : tab.Name, i == city ? look.Text : look.Dim, 0.92, bold: true);
                var hit = new Hit(look, At(label, look.Em(0.65), 3, look.Em(0.65), 3), tab.Name, () => { city = index; actions.Changed(); }) { Normal = i == city ? look.Track : Brushes.Transparent, Margin = new Thickness(0, 0, 4, 0), MinHeight = 26 };
                tabs.Children.Add(hit);
            }
        string When() => weather(c) is { Report: WeatherReport r } s ? string.Format(T(s.Failed ? "Offline, {0}" : "Updated {0}"), r.Fetched.LocalDateTime.ToString(r.Fetched.LocalDateTime.Date == data.Now.Date ? "HH:mm" : "d.M. HH:mm", CultureInfo.InvariantCulture)) : "";
        FrameworkElement top = Row(8, 0, tabs, Txt(When, look.Dim, 0.92));
        if (w.Report is null) return Column(6, top, Txt(() => c.Name + ": " + T(w.Failed ? "Weather is not available" : "Loading the weather"), look.Dim, wrap: true));

        WeatherReport Now() => weather(c).Report ?? w.Report;
        string Deg(double t) => Format.ShortTemperature(t, settings.Fahrenheit);
        var holder = new Grid();
        (Sky, bool)? drawn = null;
        On(() => { WeatherReport r = Now(); if (drawn != (r.Sky, r.Night)) { drawn = (r.Sky, r.Night); holder.Children.Clear(); holder.Children.Add(SkyIcon(r.Sky, r.Night, 2.9)); } });
        FrameworkElement title = Column(0, Txt(() => c.Name + ", " + SkyName(Now().Sky, Now().Night).ToLower(CultureInfo.CurrentCulture), bold: true),
            settings.Shows("wxfeels") ? Txt(() => Now().Sunset is TimeOnly sunset ? string.Format(T("Feels like {0}, sunset {1}"), Deg(Now().FeelsLike), sunset.ToString("HH:mm", CultureInfo.InvariantCulture)) : string.Format(T("Feels like {0}"), Deg(Now().FeelsLike)), look.Dim) : null);
        var body = Column(look.Em(0.5), Row(10, 2, holder, Txt(() => Deg(Now().Now), em: 1.55, bold: true), title));
        if (settings.Shows("wxair") && shortened < 3)
        {
            var air = new Grid();
            (string, Func<string>)[] items = [("Humidity", () => Format.Percent(Now().Humidity)), ("Wind", () => Math.Round(Now().Wind) + " km/h"), ("Rain today", () => Now().RainToday.ToString("0.#", CultureInfo.CurrentCulture) + " mm")];
            for (int i = 0; i < items.Length; i++)
            {
                (string name, Func<string> value) = items[i];
                air.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                if (i < items.Length - 1) air.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                FrameworkElement pair = Row(5, -1, Txt(() => T(name), look.Dim), Txt(value));
                Grid.SetColumn(pair, i * 2);
                air.Children.Add(pair);
            }
            body.Children.Add(At(air, top: look.Em(0.5)));
        }
        if (settings.Shows("wxdays") && shortened < 2)
        {
            DateOnly today = Today(c);
            var days = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Columns = settings.ForecastDays };
            CultureInfo culture = CultureInfo.GetCultureInfo(settings.Language == "tr" ? "tr-TR" : "en-US");
            foreach (DayForecast d in OpenMeteo.Upcoming(w.Report, today, settings.ForecastDays))
            {
                Glyph icon = SkyIcon(d.Sky, false, 2.4);
                AutomationProperties.SetName(icon, SkyName(d.Sky, false));
                StackPanel column = Column(1, Txt(() => d.Date == today ? T("Today") : d.Date.ToString("ddd", culture), look.Dim), icon, Row(5, -1, Txt(() => Deg(d.High), bold: true), Txt(() => Deg(d.Low), look.Dim)));
                foreach (FrameworkElement e in column.Children) e.HorizontalAlignment = HorizontalAlignment.Center;
                days.Children.Add(column);
            }
            body.Children.Add(At(days, top: look.Em(0.6)));
        }
        return Column(look.Em(0.45), top, Click(body, T("Open the detailed forecast"), () => actions.Forecast(c)));
    }

    // ---- processor and graphics

    private FrameworkElement NoData() => new Grid
    {
        Height = settings.GraphHeight,
        Children =
        {
            new System.Windows.Shapes.Rectangle { Stroke = look.Dim, StrokeThickness = 1, StrokeDashArray = [4, 3], RadiusX = 6, RadiusY = 6 },
            new TextBlock { Text = T("No data"), Foreground = look.Dim, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        },
    };

    private FrameworkElement Programs(Func<IReadOnlyList<ProgramUse>> list, int count, Func<double, string> show)
    {
        var rows = new StackPanel();
        for (int i = 0; i < Math.Min(count, list().Count); i++)
        {
            int at = i;
            rows.Children.Add(Row(12, 0, Txt(() => at < list().Count ? list()[at].Name : "", look.Dim), Txt(() => at < list().Count ? show(list()[at].Value) : "")));
        }
        return rows;
    }

    private FrameworkElement Chip(string id, string name, Func<double?> load, Func<double?> temperature, History history, Action open, string tip, (string Id, string Name, Func<string> Value)[] facts, FrameworkElement? extra)
    {
        Brush color = look.Of(id);
        var title = Txt(() => name, color, 1.1, bold: true);
        var degrees = Right(Txt(() => Temp(temperature()), em: 1.55, bold: true), 0);
        On(() => degrees.Foreground = temperature() is null ? look.Dim : look.For(state[id], look.Text));
        var heat = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(3, 0, 3, 0) };
        heat.Children.Add(At(Warning(() => state[id], 1.2), right: 5));
        heat.Children.Add(degrees);
        // The temperature opens the program that measures it.
        bool aida = settings is { UseAida: true, KnownAida: true };
        Hit hot = Click(heat, aida ? T("Open AIDA64") : tip, aida ? actions.Aida : open);
        hot.MinWidth = look.Em(4.6);
        On(() => hot.Normal = look.BackFor(state[id]));
        Hit main = Click(Row(8, 1, Icon(id, color), title, Txt(() => Format.Percent(load()), em: 1.55, bold: true)), tip, open);
        FrameworkElement head = data.Absent.Contains(id + "temp") ? main : Row(8, 0, main, hot);
        FrameworkElement? graph = !settings.Shows(id + "graph") ? null : id == "gpu" && data.GpuLoad is null ? NoData()
            : new Graph(look, settings.GraphStyle, history, color, null, null, i => Format.Percent(history.Values[i]), () => string.Format(T("Peak {0}"), Format.Percent(history.Peak))) { Height = settings.GraphHeight };
        if (graph is not null) { AutomationProperties.SetName(graph, name); On(graph.InvalidateVisual); }
        WrapPanel? line = null;
        // The power of the chip has its own part when that is shown.
        bool own = settings.Shows("power") && !data.Absent.Contains("power");
        var shown = facts.Where(f => settings.Shows(f.Id) && !data.Absent.Contains(f.Id) && !(own && f.Id == "cpupower")).ToArray();
        if (shown.Length > 0 && shortened < 3)
        {
            line = new WrapPanel();
            foreach ((string _, string factName, Func<string> value) in shown) line.Children.Add(At(Row(5, -1, Txt(() => T(factName), look.Dim), Txt(value)), right: look.Em(1.1)));
        }
        return Column(look.Em(0.4), head, graph, line, extra);
    }

    private static string Fact(double? v, string unit, string format = "0", double factor = 1) => v is double d ? (d * factor).ToString(format, CultureInfo.CurrentCulture) + unit : Format.None;

    private FrameworkElement Cpu() => Chip("cpu", T("Processor"), () => data.CpuLoad, () => data.CpuTemperature, data.CpuHistory, actions.Tasks, T("Open Task Manager"),
        [("cpuclock", "Speed", () => Fact(data.CpuClock, " GHz", "0.00", 0.001)), ("cpupower", "Chip", () => Fact(data.CpuPower, " W")), ("cpufan", "Fan", () => Fact(data.CpuFan, " RPM"))],
        settings.Shows("cpuapps") && shortened < 1 && data.TopCpu.Count > 0 ? Click(Programs(() => data.TopCpu, settings.TopCpu, Format.Percent1), T("Open Task Manager"), actions.Tasks) : null);

    private FrameworkElement Gpu() => Chip("gpu", T("Graphics"), () => data.GpuLoad, () => data.GpuTemperature, data.GpuHistory, actions.Gpu, T("Open the graphics software"),
        [("gpuclock", "Speed", () => Fact(data.GpuClock, " GHz", "0.00", 0.001)), ("gpusoc", data.GpuSecondName, () => Temp(data.GpuSecondTemperature)), ("gpupw", "Power", () => Fact(data.GpuPower, " W"))], settings.Shows("vram") && !data.Absent.Contains("vram") ? At(VideoMemory(), top: look.Em(0.2)) : null);

    /// <summary>A quiet row inside the graphics part: no icon and no own color, only a bar.</summary>
    private FrameworkElement VideoMemory()
    {
        Brush color = look.Of("gpu");
        double? Share() => Snapshot.Percent(data.VideoUsed, data.VideoTotal);
        var percent = Right(Txt(() => Share() is double p ? Format.Percent(p) : data.VideoUsed is null ? T("No data") : "", bold: true), 2.8);
        var bar = new Bar(look);
        // With two different cards the size is not known: then only the used memory is shown.
        On(() => { bool sized = data.VideoTotal is not null || data.VideoUsed is null; bar.Visibility = percent.Visibility = sized ? Visibility.Visible : Visibility.Collapsed; });
        var row = new Border { CornerRadius = new CornerRadius(6), Child = Row(8, 0, Txt(() => T("Video memory"), look.Dim), Warning(() => state["vram"]), Txt(() => data.VideoUsed is not long u ? "" : data.VideoTotal is long t ? string.Format(T("{0} of {1} GB"), Format.Gigabytes(u), Format.Gigabytes(t)) : Format.Gigabytes(u) + " GB"), percent) };
        On(() =>
        {
            percent.Foreground = Share() is null ? look.Dim : look.For(state["vram"], look.Text);
            row.Background = look.BackFor(state["vram"]);
            bar.Set(Share(), look.For(state["vram"], color));
        });
        return Click(Column(look.Em(0.3), row, bar), T("Open the graphics software"), actions.Gpu);
    }

    // ---- power

    /// <summary>Which part of the PC uses how much: the parts add up to the number in the head.</summary>
    private FrameworkElement? PowerPart()
    {
        if (data.Absent.Contains("power")) return null;
        static string Watt(double? v) => v is double d ? d.ToString("0", CultureInfo.CurrentCulture) + " W" : Format.None;
        bool split = !data.Absent.Contains("pwcores");
        List<(string Name, Func<double?> Value, History Past, Brush Color)> parts = [];
        if (split) parts.Add(("Cores", () => data.Power.Cores, data.CoresPowerHistory, look.Of("cpu")));
        else if (!data.Absent.Contains("pwchip")) parts.Add(("Chip", () => data.Power.Chip, data.ChipPowerHistory, look.Of("cpu")));
        if (!data.Absent.Contains("pwgpu")) parts.Add(("GPU", () => data.Power.Gpu, data.GpuPowerHistory, look.Of("gpu")));
        if (split) parts.Add(("Rest", () => data.Power.Rest, data.RestPowerHistory, look.Rest));

        var today = Txt(() => settings.Shows("pwtoday") ? string.Format(T("Today {0} kWh"), data.EnergyToday.ToString("0.00", CultureInfo.CurrentCulture)) : "", look.Dim);
        var head = Row(8, 1, Icon("power", look.Text), Txt(() => T("Power"), em: 1.1, bold: true), today, At(Right(Txt(() => Watt(data.Power.Total), em: 1.55, bold: true), 3.4), right: 3));
        Hit button = Click(head, T("Open Task Manager"), actions.Tasks);
        On(() =>
        {
            var measured = TimeSpan.FromSeconds(data.EnergySeconds);
            button.ToolTip = string.Format(T("Processor and graphics, measured for {0} h {1} m. Not the whole PC."), (int)measured.TotalHours, measured.Minutes);
        });
        PartsGraph? graph = null;
        if (settings.Shows("powergraph") && parts.Count > 0)
        {
            graph = new PartsGraph(look, [.. parts.Select(p => (p.Past, p.Color))], i => string.Join(", ", parts.Select(p => T(p.Name) + " " + Watt(p.Past.Values[i])))) { Height = settings.GraphHeight };
            AutomationProperties.SetName(graph, T("Power"));
            On(graph.InvalidateVisual);
        }
        var legend = new WrapPanel();
        foreach (var p in parts)
        {
            var mark = new Border { Width = look.Em(0.6), Height = look.Em(0.6), CornerRadius = new CornerRadius(2), Background = p.Color, VerticalAlignment = VerticalAlignment.Center };
            legend.Children.Add(At(Row(5, -1, mark, Txt(() => T(p.Name), look.Dim), Txt(() => Watt(p.Value()))), right: look.Em(0.9)));
        }
        return Column(look.Em(0.4), button, graph, parts.Count > 1 && shortened < 3 ? legend : null);
    }

    // ---- memory

    private FrameworkElement? Memory()
    {
        Brush color = look.Of("mem");
        FrameworkElement Space(string id, string icon, string name, Func<long?> used, Func<long?> total, FrameworkElement? programs)
        {
            double? Share() => Snapshot.Percent(used(), total());
            var percent = Right(Txt(() => Share() is double p ? Format.Percent(p) : T("No data"), bold: true), 2.8);
            var bar = new Bar(look);
            var row = new Border { CornerRadius = new CornerRadius(6), Child = Row(8, 1, Icon(icon, color), Txt(() => name, color, bold: true), Warning(() => state[id]), Txt(() => used() is long u && total() is long t ? string.Format(T("{0} of {1} GB"), Format.Gigabytes(u), Format.Gigabytes(t)) : "", look.Dim), percent) };
            On(() =>
            {
                percent.Foreground = Share() is null ? look.Dim : look.For(state[id], look.Text);
                row.Background = look.BackFor(state[id]);
                bar.Set(Share(), look.For(state[id], color));
            });
            return Click(Column(look.Em(0.35), row, bar, programs), T("Open Task Manager"), actions.Tasks);
        }
        FrameworkElement? programs = settings.Shows("memapps") && shortened < 1 && data.TopMemory.Count > 0 ? Programs(() => data.TopMemory, settings.TopMemory, b => Format.Gigabytes(b) + " GB") : null;
        StackPanel all = Column(look.Em(0.65),
            settings.Shows("ram") ? Space("mem", "mem", T("Memory"), () => data.MemoryUsed, () => data.MemoryTotal, programs) : null);
        return all.Children.Count > 0 ? all : null;
    }

    // ---- network

    private FrameworkElement? Network()
    {
        AdapterInfo[] shown = [.. Shown(data.Adapters)];
        if (shown.Length == 0) return null;
        // The VPN runs through the line that carries the PC's own connection.
        bool vpnUp = data.Adapters.Any(a => a is { Id: "vpn", Connected: true }) && settings.Shows("nic:vpn");
        string carrier = data.Adapters.Any(a => a is { Id: "eth", Connected: true }) ? "eth" : "wifi";
        Brush down = look.Of("down"), up = look.Of("up");
        Glyph Arrow(string path, Brush b) => new Glyph(look.Em(0.8), look.Em(0.95), 12, 14, 2.6).Add(path, null, () => b);
        var list = new StackPanel();
        foreach (AdapterInfo first in shown)
        {
            string id = first.Id;
            AdapterInfo A() => data.Adapters.FirstOrDefault(a => a.Id == id) ?? first;
            bool live = first.Connected;
            Brush color = look.Of(id);
            var name = Txt(() => first.Name, color, bold: true);
            FrameworkElement head = live
                ? Row(6, 1, Icon(id, color), At(name, left: 2), Arrow(Icons.ArrowDown, down), Right(Txt(() => Format.Rate(A().Down), down, bold: true), 2.8), At(Arrow(Icons.ArrowUp, up), left: 6), Right(Txt(() => Format.Rate(A().Up), up, bold: true), 2.8), Txt(() => "MB/s", look.Dim))
                : Row(6, 1, Icon(id == "vpn" ? "vpnOff" : id, look.Amber), At(name, left: 2), new Border { CornerRadius = new CornerRadius(6), Background = look.AmberBack, Padding = new Thickness(7, 1, 7, 1), Child = Row(6, -1, Warning(() => Level.Amber), Txt(() => T("Disconnected"), look.Amber, bold: true)) });
            Graph? graph = null;
            FrameworkElement? note = null;
            if (live)
            {
                bool drawn = settings.Shows("netgraph");
                if (drawn)
                {
                    graph = new Graph(look, settings.GraphStyle, first.UpHistory, up, first.DownHistory, down, i => $"↓ {Format.Rate(first.DownHistory.Values[i])}  ↑ {Format.Rate(first.UpHistory.Values[i])}", () => $"↓ {Format.Rate1(first.DownHistory.Peak)}  ↑ {Format.Rate1(first.UpHistory.Peak)} MB/s") { Height = settings.GraphHeight };
                    AutomationProperties.SetName(graph, first.Name);
                    On(graph.InvalidateVisual);
                }
                string Note() => string.Join(", ", new[] { settings.Shows("netip") ? A().Address ?? "" : "", id == carrier && vpnUp ? T("includes VPN") : "" }.Where(s => s.Length > 0));
                if (shortened < 3 && (drawn || Note().Length > 0))
                    note = drawn ? Row(10, 0, Txt(Note, look.Dim), Row(5, -1, Txt(() => T("Peak"), look.Dim), Txt(() => Format.Rate1(first.DownHistory.Peak), down), Txt(() => Format.Rate1(first.UpHistory.Peak), up), Txt(() => "MB/s", look.Dim))) : Txt(Note, look.Dim);
            }
            StackPanel part = Column(look.Em(0.3), Click(head, T("Open Network and Sharing Center"), actions.Network), graph, note);
            list.Children.Add(At(part, top: list.Children.Count > 0 ? look.Em(0.65) : 0));
        }
        return list;
    }

    // ---- drives

    private FrameworkElement? DriveList()
    {
        DriveInfoLine[] shown = [.. Shown(data.Drives)];
        if (shown.Length == 0) return null;
        Brush color = look.Of("disk");
        var list = new StackPanel();
        foreach (DriveInfoLine first in shown)
        {
            string letter = first.Letter;
            DriveInfoLine D() => data.Drives.FirstOrDefault(d => d.Letter == letter) ?? first;
            Level Full() => state["full:" + letter];
            Level Hot() => state["temp:" + letter];
            Level Worst() => (Level)Math.Max((int)Full(), (int)Hot());
            var bar = new Bar(look);
            var percent = Right(Txt(() => Format.Percent(D().UsedPercent), bold: true), 2.6);
            var parts = new List<UIElement> { Icon(first.Kind switch { DriveKind.Ssd => "ssd", DriveKind.Hdd => "hdd", _ => "cloud" }, color), Txt(() => letter + ":", color, bold: true), bar, Warning(Worst), percent };
            ((TextBlock)parts[1]).Width = look.Em(1.4);
            if (settings.Shows("diskfree")) parts.Add(Right(Txt(() => string.Format(T("{0} free"), Format.Space(D().FreeBytes)), look.Dim), 6.2));
            if (settings.Shows("disktemp"))
            {
                bool has = first.HasSensor && first.Kind != DriveKind.Cloud;
                var t = Right(Txt(() => has ? Temp(D().Temperature) : "", bold: true), 2.9);
                On(() => t.Foreground = D().Temperature is null ? look.Dim : look.For(Hot(), look.Text));
                parts.Add(t);
            }
            Hit row = Click(Row(8, 2, [.. parts]), string.Format(T("{0}, open in Explorer"), $"{letter}: {first.Label} ({(first.Kind == DriveKind.Cloud ? T("Cloud") : first.Kind.ToString().ToUpperInvariant())})"), () => actions.Drive(letter));
            On(() =>
            {
                row.Normal = look.BackFor(Worst());
                percent.Foreground = look.For(Full(), look.Text);
                bar.Set(D().UsedPercent, look.For(Full(), color));
            });
            list.Children.Add(At(row, top: list.Children.Count > 0 ? 2 : 0));
        }
        DriveInfoLine[] busy = [.. shown.Where(d => d.Activity is not null)];
        if (settings.Shows("diskactive") && busy.Length > 0 && shortened < 3) list.Children.Add(At(Activity(busy, color), top: look.Em(0.5), right: -ActivityGap));
        return list;
    }

    private const double ActivityGap = 14;

    /// <summary>One small graph per drive, side by side: how busy it was in the last minute.</summary>
    private FrameworkElement Activity(DriveInfoLine[] drives, Brush color)
    {
        int columns = DiskActivity.Columns(drives.Length);
        var table = new System.Windows.Controls.Primitives.UniformGrid { Columns = columns };
        for (int i = 0; i < drives.Length; i++)
        {
            string letter = drives[i].Letter;
            History minute = drives[i].Activity!;
            var graph = new Graph(look, settings.GraphStyle, minute, color, null, null, s => Format.Percent(minute.Values[s]), () => "") { Height = Math.Max(16, Math.Round(settings.GraphHeight * 0.65)) };
            AutomationProperties.SetName(graph, letter + ": " + T("Activity"));
            On(graph.InvalidateVisual);
            var word = Txt(() => DiskActivity.HasWord(drives.Length) ? T("active") : "", look.Dim);
            Hit head = Click(Row(5, 1, Txt(() => letter + ":", color, bold: true), word, Txt(() => Format.Percent(minute.Last), bold: true)), T("Open Task Manager"), actions.Tasks);
            table.Children.Add(At(Column(2, head, graph), top: i >= columns ? look.Em(0.4) : 0, right: ActivityGap));
        }
        return table;
    }

    // ---- details

    private FrameworkElement Details()
    {
        var head = new Hit(look, Row(8, 1, Icon("more", look.Dim), Txt(() => T("Details"), bold: true), Chevron(settings.DetailsOpen)), "", () => { settings.DetailsOpen = !settings.DetailsOpen; actions.Changed(); }) { MinHeight = 24 };
        AutomationProperties.SetName(head, T("Details"));
        if (!settings.DetailsOpen) return head;
        var body = new StackPanel();
        opened.Add(body);
        foreach (var group in DetailRows.Where(r => settings.Shows(r.Id) && !data.Absent.Contains(r.Id)).GroupBy(r => r.Group))
        {
            Brush color = group.Key == "board" ? look.Text : look.Of(group.Key == "net" ? "eth" : group.Key);
            StackPanel rows = Column(0, Txt(() => SectionName(group.Key), color, bold: true));
            foreach ((string id, string _, string label) in group)
                rows.Children.Add(Row(12, 0, Txt(() => id == "d2" && data.SecondSensorDisk is string disk ? string.Format(T("{0}, sensor 2"), disk) : T(label), look.Dim), Txt(() => data.Details.GetValueOrDefault(id) ?? Format.None)));
            body.Children.Add(At(rows, top: look.Em(0.6)));
        }
        body.Children.Add(At(Row(12, 0, Txt(() => T("PC Panel version"), look.Dim), Txt(() => Program.Version, look.Dim)), top: look.Em(0.6)));
        return Column(0, head, body);
    }
}
