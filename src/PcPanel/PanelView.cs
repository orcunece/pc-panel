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
internal sealed record PanelActions(Action Tasks, Action Gpu, Action Aida, Action Service, Action Network, Action<string> Drive, Action<City> Forecast, Action NewVersion, Action<DriveInfoLine> Seen, Action Changed);

/// <summary>
/// Builds the panel from the settings and fills it with values. The parts are built again only when
/// their number changes; every second only texts and graphs that differ are updated.
/// All sizes are those of the design at font size 15; <see cref="Look.U"/> turns them into units.
/// </summary>
internal sealed class PanelView
{
    public static readonly (string Id, string Group, string Label)[] DetailRows =
    [
        ("hour", "hour", "Last hour"),
        ("busiest", "cpu", "Busiest core"), ("cpumax", "cpu", "Highest temperature"), ("threads", "cpu", "Cores, threads"), ("cpuboard", "cpu", "Board sensor"), ("mult", "cpu", "Multiplier"), ("fsb", "cpu", "FSB"), ("vcore", "cpu", "Core voltage"), ("vid", "cpu", "VID"), ("board", "cpu", "Motherboard"), ("aux", "cpu", "Aux"),
        ("gpumax", "gpu", "Highest temperature"), ("gpu2", "gpu", "Second temperature"), ("gpuvideo", "gpu", "Video playback"), ("gpumclk", "gpu", "Memory clock"), ("gpuvolt", "gpu", "Voltage"), ("gpudyn", "gpu", "Shared memory"), ("driver", "gpu", "Driver"),
        ("week", "week", "Energy, last 7 days"),
        ("mspd", "mem", "Type"), ("memmods", "mem", "Modules"), ("free", "mem", "Free memory"), ("virt", "mem", "Virtual memory"), ("mclk", "mem", "Speed"), ("ratio", "mem", "DRAM:FSB ratio"), ("tim", "mem", "Timings"),
        ("link", "net", "Link speed"), ("vpnip", "net", "VPN address"), ("extip", "net", "External IP"),
        ("health", "disk", "Health"), ("d2", "disk", "Second drive sensor"),
        ("own", "own", "Panel"), ("ownsvc", "own", "Sensor service"),
    ];

    public static string SectionName(string id) => id switch
    {
        "head" => T("Clock and mascot"), "weather" => T("Weather"), "cpu" => T("Processor"), "gpu" => T("Graphics"), "mem" => T("Memory"), "net" => T("Network"), "disk" => T("Drives"), "power" => T("Power"), "own" => "PC Panel", "hour" => T("Last hour"), "week" => T("Energy, last 7 days"), _ => T("Details"),
    };

    private readonly PanelActions actions;
    private readonly Func<City, WeatherService.State> weather;
    private readonly ScrollViewer scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
    /// <summary>The scrolling part above, the bottom row under it: the way back from Details never leaves the screen.</summary>
    private readonly Grid frame = new() { RowDefinitions = { new RowDefinition(), new RowDefinition { Height = GridLength.Auto } } };
    private readonly List<Action> updates = [];
    private Settings settings;
    private Look look;
    private StackPanel stack = new(), body = new();
    private FrameworkElement? issueList, foot;
    private Snapshot data = new();
    private Assessment state = new([], new Dictionary<string, Level>(), new Dictionary<string, TimeSpan>());
    private string builtKey = "";
    private int revision, shortened, city;
    private bool issuesOpen, toTop;
    private double width = 384, maxHeight = 1360;

    public Border Root { get; } = new();
    public double WantedHeight { get; private set; } = 600;
    public FrameworkElement? DragArea { get; private set; }
    /// <summary>What is left out so that the panel fits, for the log and the pictures: 0 nothing to 3.</summary>
    public int Shortened => shortened;

    public PanelView(Settings settings, PanelActions actions, Func<City, WeatherService.State> weather)
    {
        (this.settings, this.actions, this.weather) = (settings, actions, weather);
        look = new Look(settings, 15);
        frame.Children.Add(scroll);
        Root.Child = frame;
    }

    public void Apply(Settings s, double fontSize, double panelWidth, double largestHeight)
    {
        settings = s;
        (width, maxHeight) = (Math.Max(panelWidth, Settings.MinWidth(fontSize)), largestHeight);
        look = new Look(s, fontSize);
        Texts.Language = s.Language;
        if (city >= s.Cities.Count) city = 0;
        Root.Background = look.Ground;
        Root.CornerRadius = new CornerRadius(look.U(s.Corner));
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
        double before = WantedHeight;
        if (key == builtKey)
        {
            foreach (Action u in updates) u();
            // The words of a warning can need one more line.
            if (state.Issues.Count > 0) Measure();
            return Math.Abs(before - WantedHeight) > 0.5;
        }
        builtKey = key;
        bool details = settings.DetailsOpen && settings.Shows("more");
        // Details takes the place of the cards and keeps their height, so those are measured first.
        double cards = 0;
        for (shortened = 0; ; shortened++)
        {
            Build(false);
            foreach (Action u in updates) u();
            Measure();
            cards = body.DesiredSize.Height;
            // The open list of warnings scrolls; it does not decide how short the rest must be.
            double main = WantedHeight - (issueList?.DesiredSize.Height ?? 0);
            if (settings.TooTall != WhenTooTall.Shorten || main <= maxHeight || shortened == 3) break;
        }
        if (details)
        {
            Build(true);
            foreach (Action u in updates) u();
            body.MinHeight = cards - body.Margin.Top - body.Margin.Bottom;
            Measure();
        }
        stack.InvalidateMeasure();
        double offset = toTop ? 0 : scroll.VerticalOffset;
        toTop = false;
        scroll.Content = stack;
        if (frame.Children.Count > 1) frame.Children.RemoveAt(1);
        if (foot is not null) { Grid.SetRow(foot, 1); frame.Children.Add(foot); }
        scroll.ScrollToVerticalOffset(offset);
        return Math.Abs(before - WantedHeight) > 0.5;
    }

    private void Measure()
    {
        var room = new Size(width, double.PositiveInfinity);
        stack.Measure(room);
        foot?.Measure(room);
        WantedHeight = Math.Ceiling(stack.DesiredSize.Height + (foot?.DesiredSize.Height ?? 0));
    }

    /// <summary>Everything that changes which parts exist.</summary>
    private string Key()
    {
        // Hidden weather is not asked for either.
        WeatherService.State w = settings.Shows("weather") ? weather(settings.Cities[city]) : new(null, false);
        return string.Join('|', revision, data.NewVersion, issuesOpen, state.Issues.Count switch { 0 => 0, 1 => 1, _ => 2 }, state.Issues.FirstOrDefault()?.Kind, state.Issues.FirstOrDefault() is { Kind: IssueKind.Health } ill ? ill.Level + ill.Subject : "", issuesOpen ? string.Join(',', state.Issues.Select(i => i.Kind + i.Subject + (i.Kind == IssueKind.Health ? i.Level : null))) : "",
            string.Join(',', Shown(data.Adapters).Select(a => a.Id + a.Connected + a.Name + a.Route + a.Best)), string.Join(',', Shown(data.Drives).Select(d => d.Letter + d.Kind + d.HasSensor + (d.Activity is not null) + state["health:" + d.Letter] + (d.Health != DriveHealth.Unknown) + d.Asked)), data.CpuName, data.GpuName, HasWeek, data.Details.GetValueOrDefault("memmods"),
            string.Join(',', data.Absent.Order()), data.GpuSecondName, data.VideoTotal is null, data.TopCpu.Count, data.TopMemory.Count, city, w.Report?.Fetched.UtcTicks, w.Failed, w.Report is null ? w.Tried : null, Today(settings.Cities[city]), settings.DetailsOpen);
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
                "wifi" => a.Connected || !all.Any(o => o.Id is "eth" or "wwan" && (o.Connected || o.Exists)),
                "wwan" => a.Connected || (a.Exists && !all.Any(o => o.Id is "eth" or "wifi" && (o.Connected || o.Exists))),
                // A laptop on Wi-Fi does not need to hear that its cable is missing.
                "eth" => a.Connected || settings.MainAdapter.Length > 0 || (a.Exists && !all.Any(w => w is { Id: "wifi" or "wwan", Connected: true })),
                _ => a.Exists,
            });

    private IEnumerable<DriveInfoLine> Shown(IReadOnlyList<DriveInfoLine> all) =>
        all.Where(d => settings.Shows("drv:" + d.Letter)).OrderBy(d => settings.DriveOrder.IndexOf(d.Letter) is int i && i >= 0 ? i : 100).ThenBy(d => d.Letter);

    // ---------------------------------------------------------------- building blocks

    private const string NoIcon = "no icon";

    /// <param name="size">Font size in the design: 15 normal, 14 small.</param>
    /// <param name="line">Height of the line; without one it follows from the size.</param>
    private TextBlock Txt(Func<string> get, Brush? color = null, double size = 15, bool bold = false, bool wrap = false, double line = 0)
    {
        if (line == 0) line = size switch { 15 => 20, 14 => 19, _ => Math.Round(size * 1.2) };
        var t = new TextBlock
        {
            FontSize = look.Letters(size), LineHeight = look.U(line), LineStackingStrategy = LineStackingStrategy.BlockLineHeight, Foreground = color ?? look.Text, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center,
        };
        // Large letters keep their own distances; small ones are fitted to the pixels of the display.
        if (size >= 20) TextOptions.SetTextFormattingMode(t, TextFormattingMode.Ideal);
        // Equal widths keep columns in line; large numbers stand alone and look better with their own widths.
        System.Windows.Documents.Typography.SetNumeralAlignment(t, size >= 20 ? FontNumeralAlignment.Proportional : FontNumeralAlignment.Tabular);
        On(() => { string s = get(); if (t.Text != s) t.Text = s; });
        return t;
    }

    private TextBlock Small(Func<string> get, Brush? color = null, bool bold = false) => Txt(get, color, 14, bold);

    /// <summary>A name from outside the program: it may be cut, then the tool tip has all of it. Numbers are never cut.</summary>
    private TextBlock Name(Func<string> get, Brush? color = null, double size = 14, bool bold = false)
    {
        TextBlock t = Txt(get, color, size, bold);
        t.TextTrimming = TextTrimming.CharacterEllipsis;
        On(() => { string s = t.Text; if (t.ToolTip as string != s) t.ToolTip = s.Length > 0 ? s : null; });
        return t;
    }

    /// <summary>A large number with its small unit, both on one base line.</summary>
    private FrameworkElement Big(Func<string> number, string unit, double size, double line, Func<Brush>? color = null)
    {
        TextBlock n = Txt(number, size: size, line: line);
        n.VerticalAlignment = VerticalAlignment.Bottom;
        if (color is not null) On(() => n.Foreground = color());
        if (unit.Length == 0) return n;
        double small = Math.Round(size * 0.56), under = Math.Round(small * 1.2);
        TextBlock u = Txt(() => number() == Format.None ? "" : unit, look.Dim, small, line: under);
        u.VerticalAlignment = VerticalAlignment.Bottom;
        u.Margin = new Thickness(look.U(2), 0, 0, Math.Max(0, look.Below(look.U(line)) - look.Below(look.U(under))));
        return new StackPanel { Orientation = Orientation.Horizontal, Children = { n, u } };
    }

    /// <summary>The number at the right end of the head of a card.</summary>
    private FrameworkElement Head(Func<string> number, string unit, Func<Brush>? color = null) => Big(number, unit, 24, 28, color);

    private void On(Action update) => updates.Add(update);

    /// <summary>Margins in units of the design.</summary>
    private T At<T>(T e, double left = 0, double top = 0, double right = 0, double bottom = 0) where T : FrameworkElement
    {
        e.Margin = new Thickness(look.U(left), look.U(top), look.U(right), look.U(bottom));
        return e;
    }

    /// <summary>A row: the part marked as filler takes the free width.</summary>
    private Grid Row(double gap, int filler, params UIElement[] parts)
    {
        var g = new Grid();
        for (int i = 0; i < parts.Length; i++)
        {
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = i == filler ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Grid.SetColumn(parts[i], i);
            // A left-out icon leaves no gap behind.
            if (i > 0 && parts[i - 1] is not FrameworkElement { Tag: NoIcon } && parts[i] is FrameworkElement f) f.Margin = new Thickness(f.Margin.Left + look.U(gap), f.Margin.Top, f.Margin.Right, f.Margin.Bottom);
            g.Children.Add(parts[i]);
        }
        return g;
    }

    /// <summary>A row that ends with its last word: only its name gets shorter when there is no room.</summary>
    private static Grid GiveWay(Grid row)
    {
        row.HorizontalAlignment = HorizontalAlignment.Left;
        return row;
    }

    private static StackPanel Column(params UIElement?[] parts)
    {
        var s = new StackPanel();
        foreach (UIElement? p in parts) if (p is not null) s.Children.Add(p);
        return s;
    }

    private static FrameworkElement Space() => new() { Width = 0, Height = 0 };

    private UIElement Icon(string id, Brush color, double size = 18)
    {
        if (!settings.Icons) return new FrameworkElement { Width = 0, Height = 0, Tag = NoIcon };
        return new Glyph(look.U(size), look.U(size), 20, 20).Add(Icons.Get(id), null, () => color);
    }

    private TextBlock Title(string text) => Txt(() => text, bold: true);

    private Glyph Chevron(bool up) => new Glyph(look.U(14), look.U(14), 14, 14, 1.7).Add(up ? Icons.ChevronUp : Icons.ChevronDown, null, () => look.Dim);

    private Hit Click(UIElement content, string name, Action? run) => new(look, content, name, settings.Clicks ? run : null);

    /// <summary>A card; with a click it is a button as a whole.</summary>
    private Hit Card(UIElement content, string name = "", Action? run = null, double topAndBottom = 12)
    {
        Hit card = Click(content, name, run);
        (card.Normal, card.Over, card.Corner, card.Padding) = (look.Card, look.CardHover, new CornerRadius(look.U(Math.Min(12, settings.Corner))), new Thickness(look.U(14), look.U(topAndBottom), look.U(14), look.U(topAndBottom)));
        return card;
    }

    private string Temp(double? c) => Format.ShortTemperature(c, settings.Fahrenheit);
    private static string Fact(double? v, string unit, string format = "0", double factor = 1) => v is double d ? (d * factor).ToString(format, CultureInfo.CurrentCulture) + unit : Format.None;
    private bool Absent(string id) => data.Absent.Contains(id);
    private double GraphHeight => look.U(settings.GraphHeight);

    // ---------------------------------------------------------------- parts

    private void Build(bool details)
    {
        updates.Clear();
        DragArea = null;
        issueList = foot = null;
        stack = new StackPanel { Margin = new Thickness(look.U(10), look.U(18), look.U(10), 0) };
        TextElement(stack);
        if (settings.Shows("head") && Head() is FrameworkElement head) stack.Children.Add(head);
        if (state.Issues.Count > 0) stack.Children.Add(At(Warning(), bottom: settings.Spacing));
        body = details ? Details() : Cards();
        stack.Children.Add(body);
        foot = new Border { Padding = new Thickness(look.U(10), 0, look.U(10), look.U(10)), Child = settings.Shows("more") || data.NewVersion is not null ? Bottom(details) : null };
        TextElement(foot);
    }

    private StackPanel Cards()
    {
        var list = new StackPanel();
        foreach (string[] ids in Layout.Cards(settings.Order, settings.Shows))
        {
            FrameworkElement? row = ids switch
            {
                ["cpu", "gpu"] or ["gpu", "cpu"] => Pair(ids[0] == "gpu"),
                ["weather"] => Weather(), ["cpu"] => Cpu(true), ["gpu"] => Gpu(true), ["mem"] => Memory(), ["power"] => PowerPart(), ["net"] => Network(), ["disk"] => DriveList(), _ => null,
            };
            if (row is null) continue;
            list.Children.Add(At(row, top: list.Children.Count > 0 ? settings.Spacing : 0));
        }
        return list;
    }

    private FrameworkElement? Head()
    {
        var left = new StackPanel();
        CultureInfo culture = CultureInfo.GetCultureInfo(settings.Language == "tr" ? "tr-TR" : "en-US");
        if (settings.Shows("clock"))
        {
            // The line is lower than the letters: they are moved to the middle of it.
            TextBlock Digits(string format, Brush color, double size, double line)
            {
                TextBlock t = Txt(() => data.Now.ToString(format, CultureInfo.InvariantCulture), color, size, line: line);
                (t.FontWeight, t.VerticalAlignment) = (FontWeights.Light, VerticalAlignment.Bottom);
                return t;
            }
            TextBlock time = Digits("HH:mm", look.Text, 60, 50);
            var clock = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-look.U(1), look.U(4), 0, look.U(-4)), Children = { time } };
            if (settings.Shows("seconds"))
            {
                TextBlock seconds = Digits("ss", look.Dim, 24, 28);
                seconds.Margin = new Thickness(look.U(7), 0, 0, look.Below(look.U(50)) - look.Below(look.U(28)));
                clock.Children.Add(seconds);
            }
            left.Children.Add(clock);
        }
        if (settings.Shows("date")) left.Children.Add(At(Txt(() => data.Now.ToString(settings.Language == "tr" ? "d MMMM dddd" : "dddd, MMMM d", culture), bold: true), top: left.Children.Count > 0 ? 10 : 0));
        if (settings.Shows("uptime") && shortened < 3)
            left.Children.Add(GiveWay(Row(0, 0, Name(() => data.Machine, look.Dim), Small(() => ", " + string.Format(T("up {0}"), data.Uptime.Days > 0 ? string.Format(T("{0}d {1}h {2}m"), data.Uptime.Days, data.Uptime.Hours, data.Uptime.Minutes) : string.Format(T("{0}h {1}m"), data.Uptime.Hours, data.Uptime.Minutes)), look.Dim))));
        bool mascot = settings.Shows("mascot");
        if (left.Children.Count == 0 && !mascot) return null;
        var parts = new List<UIElement> { left };
        if (mascot)
        {
            var m = new Mascot(look);
            On(() =>
            {
                Issue? top = state.Issues.FirstOrDefault();
                m.Set(top switch { null => Mood.Calm, { Kind: IssueKind.NoSensors } => Mood.Asleep, { Level: Level.Red } => Mood.Alarmed, _ => Mood.Worried }, top is { Kind: IssueKind.Temperature, Level: Level.Red });
            });
            parts.Add(m);
        }
        Grid row = At(Row(6, 0, [.. parts]), 14, 0, 14, 14);
        row.Background = Brushes.Transparent;
        DragArea = row;
        return row;
    }

    // ---- warnings

    private static string Subject(Issue i) => i.Subject switch { "cpu" => T("Processor"), "gpu" => T("Graphics"), "mem" => T("Memory"), "vram" => T("Video memory"), _ => string.Format(T("Drive {0}"), i.Subject) };

    /// <summary>The first line: what is wrong, with its value.</summary>
    private string Say(Issue i)
    {
        switch (i.Kind)
        {
            case IssueKind.Vpn: return string.Format(T("{0} is disconnected"), data.Adapters.FirstOrDefault(a => a.Id == "vpn")?.Name ?? "VPN");
            case IssueKind.NoSensors: return T(i.Subject == "service" ? "No sensor data. The sensor service does not run" : "No sensor data. Open AIDA64");
            case IssueKind.Health: return string.Format(T(i.Level == Level.Red ? "Drive {0} reports a failure" : "Drive {0} is wearing out"), i.Subject);
            case IssueKind.Temperature:
                double over = Format.Degrees(i.Value, settings.Fahrenheit) - Format.Degrees(i.Limit, settings.Fahrenheit);
                // A warning stays for a few degrees under the limit, so that it does not flicker.
                return string.Format(T(over > 0 ? "{0} {1}, {2}° above the limit" : over < 0 ? "{0} {1}, {2}° below the limit" : "{0} {1}, at the limit"), Subject(i), Temp(i.Value), Math.Abs(over));
            default:
                return i.Subject.Length == 1 ? string.Format(T("Drive {0} is {1} full, {2} left"), i.Subject, Format.Percent(i.Value), Format.Space(i.Free)) : string.Format(T("{0} is {1} full"), Subject(i), Format.Percent(i.Value));
        }
    }

    private static string Lasting(Issue i)
    {
        if (i.Kind == IssueKind.Health) return T(i.Level == Level.Red ? "Back up your files now and replace it." : "It reports problems. Back up what matters.");
        if (i.Calm) return T("Below the limit again.");
        (int h, int m, int s) = Layout.Lasting(i.Lasting);
        return h > 0 && m > 0 ? string.Format(T("For {0} h {1} min."), h, m) : h > 0 ? string.Format(T("For {0} h."), h) : m > 0 ? string.Format(T("For {0} min."), m) : string.Format(T("For {0} seconds."), s);
    }

    /// <summary>The program that most likely causes it.</summary>
    private (string Name, string Value)? Cause(Issue i) => i.Calm ? null : i.Subject switch
    {
        "cpu" when settings.Shows("cpuapps") && data.TopCpu.Count > 0 => (data.TopCpu[0].Name, Format.Percent1(data.TopCpu[0].Value)),
        "mem" when settings.Shows("memapps") && data.TopMemory.Count > 0 => (data.TopMemory[0].Name, Format.Gigabytes(data.TopMemory[0].Value) + " GB"),
        _ => null,
    };

    private Action ActionFor(Issue i) => i.Kind switch
    {
        IssueKind.Vpn => actions.Network, IssueKind.NoSensors => i.Subject == "service" ? actions.Service : actions.Aida, _ when i.Subject == "gpu" => actions.Gpu, _ when i.Subject.Length == 1 => () => actions.Drive(i.Subject), _ => actions.Tasks,
    };

    /// <summary>The button that hides the first warning of a drive until it gets worse. A failure has none.</summary>
    private Hit? Seen(Issue? i)
    {
        if (i is not { Kind: IssueKind.Health, Level: Level.Amber } || data.Drives.FirstOrDefault(d => d.Letter == i.Subject) is not DriveInfoLine drive) return null;
        bool banner = ReferenceEquals(i, state.Issues[0]);
        Brush ink = banner ? look.YellowInk : look.Text;
        var frame = new Border { BorderBrush = ink, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(look.U(6)), Padding = new Thickness(look.U(9), 0, look.U(9), look.U(1)), Child = Small(() => T("Seen"), ink, true) };
        return new Hit(look, frame, T("Hide this warning until the drive gets worse"), () => { actions.Seen(drive); actions.Changed(); }) { VerticalAlignment = VerticalAlignment.Center, Over = Look.Fade(ink, 0.15) };
    }

    /// <summary>The worst warning in full. Missing sensors alone are no warning: then the box is quiet.</summary>
    private FrameworkElement Warning()
    {
        Issue Top() => state.Issues.Count > 0 ? state.Issues[0] : new Issue(IssueKind.NoSensors, Level.Ok, "");
        bool quiet = Top().Kind == IssueKind.NoSensors, several = state.Issues.Count > 1;
        // The name of a VPN gives way to the words behind it; everything else goes on in a second line.
        bool vpn = Top().Kind == IssueKind.Vpn;
        string[] words = T("{0} is disconnected").Split("{0}");
        TextBlock first = vpn ? Name(() => data.Adapters.FirstOrDefault(a => a.Id == "vpn")?.Name ?? "VPN", null, 15, true) : Txt(() => Say(Top()), bold: true, wrap: true), rest = Txt(() => words[^1], bold: true), more = Txt(() => state.Issues.Count > 1 ? string.Format(T("+{0} more"), state.Issues.Count - 1) : "", bold: true);
        List<TextBlock> texts = [first, rest, more];
        if (several) more.TextDecorations = TextDecorations.Underline;
        FrameworkElement line = quiet ? Row(10, 1, new Glyph(look.U(18), look.U(18), 20, 20).Add(Icons.Unplugged, null, () => look.Dim), first) : Row(8, 0, [vpn ? GiveWay(Row(0, 0, first, rest)) : first, .. Seen(Top()) is Hit seen ? several ? new UIElement[] { seen, more } : [seen] : [more]]);
        FrameworkElement? second = null;
        if (!quiet)
        {
            TextBlock time = Small(() => Lasting(Top()) + (Cause(Top()) is null ? "" : " " + T("Using most:"))), name = Name(() => Cause(Top())?.Name ?? ""), value = Small(() => Cause(Top())?.Value ?? "");
            texts.AddRange([time, name, value]);
            second = GiveWay(Row(4, 1, time, name, value));
        }
        Hit box = Card(Column(line, second), "", null, 10);
        On(() =>
        {
            Level l = Top().Level;
            (Brush back, Brush ink) = l switch { Level.Red => (look.RedBack, look.RedInk), Level.Amber => (look.YellowBack, look.YellowInk), _ => (look.Card, look.Text) };
            if (ReferenceEquals(box.Normal, back)) return;
            box.Normal = box.Over = back;
            foreach (TextBlock t in texts) t.Foreground = ink;
        });
        if (several || settings.Clicks)
        {
            box.Cursor = System.Windows.Input.Cursors.Hand;
            box.Click += (_, e) =>
            {
                e.Handled = true;
                if (state.Issues.Count == 1) { if (settings.Clicks) ActionFor(state.Issues[0])(); return; }
                issuesOpen = !issuesOpen;
                actions.Changed();
            };
        }
        On(() => AutomationProperties.SetName(box, Say(Top())));
        if (!issuesOpen) return box;
        var list = new StackPanel();
        for (int n = 1; n < state.Issues.Count; n++)
        {
            int at = n;
            Issue? Item() => at < state.Issues.Count ? state.Issues[at] : null;
            var dot = new Border { Width = look.U(9), Height = look.U(9), CornerRadius = new CornerRadius(look.U(5)), VerticalAlignment = VerticalAlignment.Center };
            On(() => dot.Background = look.For(Item()?.Level ?? Level.Ok, look.Dim));
            list.Children.Add(At(Click(Row(9, 1, [dot, Txt(() => Item() is Issue i ? Say(i) : "", wrap: true), .. Seen(Item()) is Hit button ? new UIElement[] { button } : []]), "", () => { if (Item() is Issue i) ActionFor(i)(); }), top: at > 1 ? 5 : 0));
        }
        issueList = At(Card(list, topAndBottom: 10), top: settings.Spacing);
        return Column(box, issueList);
    }

    // ---- weather

    private static string SkyName(Sky s, bool night) => T(s switch { Sky.Sun => night ? "Clear" : "Sunny", Sky.Part => "Partly cloudy", Sky.Fog => "Fog", Sky.Rain => "Rain", Sky.Snow => "Snow", Sky.Thunder => "Thunderstorm", _ => "Cloudy" });

    private Glyph SkyIcon(Sky sky, bool night, double size)
    {
        var g = new Glyph(look.U(size), look.U(size), 26, 26, 1.9);
        if (sky is Sky.Sun or Sky.Part)
        {
            Geometry light = night ? Icons.Parse(sky == Sky.Sun ? Icons.Moon : Icons.SmallMoon) : sky == Sky.Sun ? new EllipseGeometry(new Point(13, 13), 6.2, 6.2) : new EllipseGeometry(new Point(17.5, 8.5), 5, 5);
            g.Add(light, () => look.Sun, null);
        }
        if (sky != Sky.Sun) g.Add(sky is Sky.Part or Sky.Cloud ? Icons.SkyCloud : Icons.SkyCloudHigh, () => look.Cloud, null);
        switch (sky)
        {
            case Sky.Rain: g.Add("M8.5 21.5 L7.5 24.5 M13 21.5 L12 24.5 M17.5 21.5 L16.5 24.5", null, () => look.Down); break;
            case Sky.Snow: g.Add("M8 22.5 h0.01 M12.5 24 h0.01 M17 22.5 h0.01", null, () => look.Down); break;
            case Sky.Thunder: g.Add("M13.6 19.6 L11 22.6 H14 L11.8 25.2", null, () => look.Sun); break;
            case Sky.Fog: g.Add("M7 21.4 H17 M9.5 24.4 H19.5", null, () => look.Dim); break;
        }
        return g;
    }

    private FrameworkElement Weather()
    {
        City c = settings.Cities[city];
        WeatherService.State w = weather(c);
        int count = settings.Cities.Count;
        var tabs = new FitRow { Gap = look.U(count > 3 ? 11 : 14) };
        for (int i = 0; i < count; i++)
        {
            int index = i;
            City tab = settings.Cities[i];
            bool open = i == city;
            TextBlock label = Name(() => Layout.CityLabel(tab, open, count), open ? look.Text : look.Dim, bold: open);
            label.ToolTip = tab.Name;
            var under = new Border { BorderThickness = new Thickness(0, 0, 0, look.U(2)), BorderBrush = open ? look.Text : Brushes.Transparent, Child = label };
            tabs.Children.Add(open ? under : new Hit(look, under, tab.Name, () => { city = index; actions.Changed(); }));
        }
        if (w.Report is null)
        {
            FrameworkElement line = Row(10, 1, Icon("weather", look.Dim), Small(() => !w.Failed ? T("Loading the weather") : w.Tried is DateTimeOffset at ? string.Format(T("Weather is not available, last try {0}"), at.LocalDateTime.ToString("HH:mm", CultureInfo.InvariantCulture)) : T("Weather is not available"), look.Dim));
            return Card(count > 1 ? Column(At(tabs, bottom: 8), line) : line);
        }

        WeatherReport Now() => weather(c).Report ?? w.Report;
        string Deg(double t) => Format.ShortTemperature(t, settings.Fahrenheit);
        string When()
        {
            if (weather(c) is not { Report: WeatherReport r } s) return "";
            string at = r.Fetched.LocalDateTime.ToString(r.Fetched.LocalDateTime.Date == data.Now.Date ? "HH:mm" : "d.M. HH:mm", CultureInfo.InvariantCulture);
            return s.Failed ? string.Format(T("Offline, {0}"), at) : count > 2 ? at : string.Format(T("Updated {0}"), at);
        }
        FrameworkElement top = At(Row(8, 0, tabs, Small(When, look.Dim)), bottom: 8);
        var holder = new Grid();
        (Sky, bool)? drawn = null;
        On(() => { WeatherReport r = Now(); if (drawn != (r.Sky, r.Night)) { drawn = (r.Sky, r.Night); holder.Children.Clear(); holder.Children.Add(SkyIcon(r.Sky, r.Night, 42)); } });
        // A long temperature leaves less room beside it.
        string Feels() => Now().Sunset is not TimeOnly sunset ? string.Format(T("Feels like {0}"), Deg(Now().FeelsLike))
            : string.Format(T(Deg(Now().Now).Length > 3 ? "Feels like {0}, set {1}" : "Feels like {0}, sunset {1}"), Deg(Now().FeelsLike), sunset.ToString("HH:mm", CultureInfo.InvariantCulture));
        StackPanel words = At(Column(Txt(() => SkyName(Now().Sky, Now().Night), bold: true), settings.Shows("wxfeels") ? Small(Feels, look.Dim) : null), left: 4);
        words.VerticalAlignment = VerticalAlignment.Center;
        FrameworkElement degrees = Big(() => Deg(Now().Now), "", 36, 36);
        degrees.VerticalAlignment = VerticalAlignment.Center;
        StackPanel all = Column(Row(12, 2, holder, degrees, words));
        if (settings.Shows("wxair") && shortened < 3)
        {
            var air = new Grid();
            (string, Func<string>)[] items = [("Humidity", () => Format.Percent(Now().Humidity)), ("Wind", () => Format.Number(Now().Wind) + T(" km/h")), ("Rain today", () => Now().RainToday.ToString(Now().RainToday < 10 ? "0.#" : "0", CultureInfo.CurrentCulture) + " mm")];
            for (int i = 0; i < items.Length; i++)
            {
                (string name, Func<string> value) = items[i];
                air.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                if (i < items.Length - 1) air.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                FrameworkElement pair = Row(4, -1, Small(() => T(name), look.Dim), Small(value));
                Grid.SetColumn(pair, i * 2);
                air.Children.Add(pair);
            }
            all.Children.Add(At(air, top: 10));
        }
        if (settings.Shows("wxdays") && shortened < 2)
        {
            DateOnly today = Today(c);
            var days = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Columns = settings.ForecastDays };
            CultureInfo culture = CultureInfo.GetCultureInfo(settings.Language == "tr" ? "tr-TR" : "en-US");
            foreach (DayForecast d in OpenMeteo.Upcoming(w.Report, today, settings.ForecastDays))
            {
                // Two long numbers side by side: a little smaller, so that the days stay apart.
                bool cold = Deg(d.High).Length + Deg(d.Low).Length > 7;
                Glyph icon = At(SkyIcon(d.Sky, false, 24), top: 2, bottom: 2);
                AutomationProperties.SetName(icon, SkyName(d.Sky, false));
                StackPanel column = Column(Small(() => d.Date == today ? T("Today") : d.Date.ToString("ddd", culture), look.Dim), icon, Row(cold ? 2 : 4, -1, Txt(() => Deg(d.High), size: cold ? 13 : 14, bold: true, line: 19), Txt(() => Deg(d.Low), look.Dim, cold ? 13 : 14, line: 19)));
                foreach (FrameworkElement e in column.Children) e.HorizontalAlignment = HorizontalAlignment.Center;
                days.Children.Add(column);
            }
            all.Children.Add(At(days, top: 12));
        }
        return Card(Column(top, Click(all, T("Open the detailed forecast"), () => actions.Forecast(c))));
    }

    // ---- processor and graphics

    /// <summary>A PC without graphics that Windows or a driver knows: then the processor has the whole width.</summary>
    private bool NoGraphics => Absent("gpuload") && Absent("gputemp") && Absent("vram");

    private FrameworkElement Pair(bool graphicsFirst)
    {
        if (NoGraphics) return Cpu(true);
        FrameworkElement cpu = Cpu(false), gpu = Gpu(false);
        var two = new Grid { ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = new GridLength(look.U(settings.Spacing)) }, new ColumnDefinition() } };
        Grid.SetColumn(cpu, graphicsFirst ? 2 : 0);
        Grid.SetColumn(gpu, graphicsFirst ? 0 : 2);
        two.Children.Add(cpu);
        two.Children.Add(gpu);
        return two;
    }

    private FrameworkElement Chip(string id, string name, Func<double?> load, Func<double?> temperature, History history, Action open, string tip, List<FrameworkElement> facts, FrameworkElement? extra)
    {
        FrameworkElement title = Row(8, 1, Icon(id, look.Icon), Title(name));
        FrameworkElement numbers;
        if (Absent(id + "temp")) numbers = Big(() => Format.Number(load()), "%", 36, 36);
        else
        {
            FrameworkElement heat = Big(() => Temp(temperature()), "", 36, 36, () => temperature() is null ? look.Dim : look.For(state[id], look.Text));
            // The temperature opens the program that measures it.
            if (settings is { UseAida: true, KnownAida: true }) heat = Click(heat, T("Open AIDA64"), actions.Aida);
            heat.HorizontalAlignment = HorizontalAlignment.Left;
            FrameworkElement use = Head(() => Format.Number(load()), "%");
            use.VerticalAlignment = VerticalAlignment.Bottom;
            use.Margin = new Thickness(0, 0, 0, Math.Max(0, look.Below(look.U(36)) - look.Below(look.U(28))));
            numbers = Row(4, 0, heat, use);
        }
        Graph? graph = null;
        if (settings.Shows(id + "graph"))
        {
            bool solid = settings.GraphStyle == GraphStyle.Solid;
            graph = new Graph(look, settings.GraphStyle, history, () => (Layout.WarnFrom(state.Lasting(id)), state[id]), i => Format.Percent(history.Values[i]), () => string.Format(T("Peak {0}"), Format.Percent(history.Peak))) { Height = GraphHeight };
            // Solid graphs reach both edges of the card.
            graph = solid ? At(graph, -14, 9, -14, 9) : At(graph, 0, 10, 0, 8);
            AutomationProperties.SetName(graph, name);
            On(graph.Refresh);
        }
        // Two facts share a line: the first at the left, the second at the right.
        StackPanel? lines = null;
        if (facts.Count > 0)
        {
            lines = new StackPanel();
            for (int i = 0; i < facts.Count; i += 2) lines.Children.Add(Row(8, 0, facts[i], i + 1 < facts.Count ? facts[i + 1] : Space()));
            if (graph is null) At(lines, top: 8);
        }
        return Card(Column(title, At(numbers, top: 10), graph, lines, extra), tip, open);
    }

    private FrameworkElement Named(string name, Func<string> value) => Small(() => name + " " + value(), look.Dim);

    private FrameworkElement Cpu(bool wide)
    {
        bool programs = settings.Shows("cpuapps") && shortened < 1 && data.TopCpu.Count > 0;
        // The power of the chip has its own card when that is shown.
        bool watts = settings.Shows("cpupower") && !Absent("cpupower") && (!settings.Shows("power") || Absent("power")), clock = settings.Shows("cpuclock") && !Absent("cpuclock"), fan = settings.Shows("cpufan") && !Absent("cpufan");
        string Clock() => Fact(data.CpuClock, " GHz", "0.00", 0.001);
        if (wide && Absent("cputemp"))
        {
            FrameworkElement head = Row(8, 1, Icon("cpu", look.Icon), Title(T("Processor")), Small(() => string.Join(", ", new[] { clock ? Clock() : "", fan ? T("Fan") + " " + Fact(data.CpuFan, "") : "", watts ? Fact(data.CpuPower, " W") : "" }.Where(f => f.Length > 0)), look.Dim), At(Head(() => Format.Number(data.CpuLoad), "%"), left: 6));
            Graph? graph = settings.Shows("cpugraph") ? At(new Graph(look, settings.GraphStyle, data.CpuHistory, () => (History.Length, Level.Ok), i => Format.Percent(data.CpuHistory.Values[i]), () => string.Format(T("Peak {0}"), Format.Percent(data.CpuHistory.Peak))) { Height = GraphHeight }, 0, 8, 0, 8) : null;
            if (graph is not null) On(graph.Refresh);
            return Card(Column(head, graph, programs ? Side(() => data.TopCpu, settings.TopCpu, Format.Percent1) : null), T("Open Task Manager"), actions.Tasks);
        }
        List<FrameworkElement> facts = [];
        if (clock) facts.Add(Small(Clock));
        if (fan) facts.Add(Named(T("Fan"), () => Fact(data.CpuFan, "")));
        if (watts) facts.Add(Named(T("Chip"), () => Fact(data.CpuPower, " W")));
        FrameworkElement? extra = null;
        if (programs)
        {
            var rows = new StackPanel();
            for (int i = 0; i < Math.Min(settings.TopCpu, data.TopCpu.Count); i++)
            {
                int at = i;
                rows.Children.Add(Row(8, 0, Name(() => at < data.TopCpu.Count ? data.TopCpu[at].Name : "", look.Dim), Small(() => at < data.TopCpu.Count ? Format.Percent1(data.TopCpu[at].Value) : "")));
            }
            extra = At(rows, top: 8);
        }
        return Chip("cpu", T("Processor"), () => data.CpuLoad, () => data.CpuTemperature, data.CpuHistory, actions.Tasks, T("Open Task Manager"), facts, extra);
    }

    /// <summary>Programs side by side, three in a line.</summary>
    private StackPanel Side(Func<IReadOnlyList<ProgramUse>> list, int count, Func<double, string> show)
    {
        var lines = new StackPanel();
        FitRow row = new();
        for (int i = 0; i < Math.Min(count, list().Count); i++)
        {
            int at = i;
            if (i % 3 == 0) lines.Children.Add(row = new FitRow { Gap = look.U(14) });
            row.Children.Add(Row(5, 0, Name(() => at < list().Count ? list()[at].Name : "", look.Dim), Small(() => at < list().Count ? show(list()[at].Value) : "")));
        }
        return lines;
    }

    private FrameworkElement Gpu(bool wide)
    {
        double? Share() => Snapshot.Percent(data.VideoUsed, data.VideoTotal);
        bool memory = settings.Shows("vram") && !Absent("vram");
        List<FrameworkElement> facts = [];
        // On a low screen there is one line for two facts: the memory and the fan say more than the clock.
        bool fan = settings.Shows("gpufan") && !Absent("gpufan"), low = shortened > 0;
        if (settings.Shows("gpuclock") && !Absent("gpuclock") && !(low && memory && fan)) facts.Add(Small(() => Fact(data.GpuClock, " GHz", "0.00", 0.001)));
        else if (!fan && !wide) facts.Add(Small(() => ""));
        if (fan) facts.Add(Named(T("Fan"), () => Fact(data.GpuFan, "")));
        // Without room the video memory becomes one value in the place of the second temperature.
        if (low && memory)
        {
            TextBlock value = Small(() => data.VideoTotal is null ? data.VideoUsed is long u ? Format.Gigabytes(u) + " GB" : Format.None : Format.Percent(Share()));
            On(() => value.Foreground = look.For(state["vram"], look.Text));
            facts.Add(Row(4, -1, Small(() => T("Memory"), look.Dim), value));
        }
        else if (settings.Shows("gpusoc") && !Absent("gpusoc") && !(low && fan)) facts.Add(Named(T(data.GpuSecondName == "Hot spot" ? "Spot" : data.GpuSecondName), () => Temp(data.GpuSecondTemperature)));
        if (settings.Shows("gpupw") && !Absent("gpupw") && (!settings.Shows("power") || Absent("power"))) facts.Add(Named(T("Power"), () => Fact(data.GpuPower, " W")));
        FrameworkElement? extra = null;
        if (memory && shortened == 0)
        {
            TextBlock label = At(Small(() => T("Video memory"), look.Dim), top: 12);
            if (data.VideoTotal is null) extra = Column(label, At(Small(() => data.VideoUsed is long u ? string.Format(T("{0} GB in use"), Format.Gigabytes(u)) : Format.None), top: 3));
            else
            {
                TextBlock percent = Small(() => Format.Percent(Share()));
                var bar = new Bar(look, look.U(6));
                On(() =>
                {
                    percent.Foreground = look.For(state["vram"], look.Text);
                    percent.FontWeight = state["vram"] == Level.Ok ? FontWeights.Normal : FontWeights.SemiBold;
                    bar.Set(Share(), look.For(state["vram"], look.Fill));
                });
                extra = Column(label, At(bar, top: 6, bottom: 5), Row(8, 0, Small(() => data.VideoUsed is long u && data.VideoTotal is long t ? string.Format(T("{0} / {1} GB"), Format.Gigabytes(u), Format.Gigabytes(t)) : Format.None), percent));
            }
        }
        return Chip("gpu", T("Graphics"), () => data.GpuLoad, () => data.GpuTemperature, data.GpuHistory, actions.Gpu, T("Open the graphics software"), facts, extra);
    }

    // ---- memory

    private FrameworkElement Mark(Brush color) => new Border { Width = look.U(9), Height = look.U(9), CornerRadius = new CornerRadius(look.U(2)), Background = color, VerticalAlignment = VerticalAlignment.Center };

    private FrameworkElement? Memory()
    {
        if (!settings.Shows("ram")) return null;
        double? Share() => Snapshot.Percent(data.MemoryUsed, data.MemoryTotal);
        FrameworkElement head = Row(8, 1, Icon("mem", look.Icon), Title(T("Memory")), Small(() => data.MemoryTotal > 0 ? string.Format(T("{0} / {1} GB"), Format.Gigabytes(data.MemoryUsed), Format.Gigabytes(data.MemoryTotal)) : "", look.Dim),
            At(Head(() => Format.Number(Share()), "%", () => look.For(state["mem"], look.Text)), left: 6));
        Brush[] colors = [look.Fill, look.Plot, look.Soft];
        bool programs = settings.Shows("memapps") && data.TopMemory.Count > 0;
        int count = Math.Min(settings.TopMemory, data.TopMemory.Count);
        var bar = new Bar(look, look.U(12));
        On(() =>
        {
            if (Share() is not double all) { bar.Set(null); return; }
            var parts = new List<(double, Brush)>();
            double rest = all;
            for (int i = 0; programs && i < count && i < data.TopMemory.Count; i++)
            {
                // Programs can have more than is in memory now: the parts never pass the used share.
                double part = Math.Min(rest, 100 * data.TopMemory[i].Value / data.MemoryTotal);
                parts.Add((part, colors[i]));
                rest -= part;
            }
            parts.Add((rest, programs ? look.Others : look.Fill));
            bar.Set([.. parts]);
        });
        FitRow? names = null;
        if (programs && shortened < 1)
        {
            names = new FitRow { Gap = look.U(14) };
            int Named() => Math.Min(count, Layout.NamedPrograms(data.TopMemory.Take(count).Select(p => p.Name)));
            for (int i = 0; i < count; i++)
            {
                int at = i;
                Grid one = Row(5, 1, Mark(colors[i]), Name(() => at < data.TopMemory.Count ? data.TopMemory[at].Name : "", look.Dim), Small(() => at < data.TopMemory.Count ? Format.Gigabytes(data.TopMemory[at].Value) + (at == Named() - 1 ? " GB" : "") : ""));
                On(() => one.Visibility = at < Named() ? Visibility.Visible : Visibility.Collapsed);
                names.Children.Add(one);
            }
        }
        return Card(Column(head, At(bar, top: 6, bottom: names is null ? 2 : 7), names), T("Open Task Manager"), actions.Tasks);
    }

    // ---- power

    /// <summary>The processor does not tell its power: the number is not that of the PC, and the card says so.</summary>
    private bool OnlyGraphics => Absent("pwchip") && !Absent("pwgpu");

    /// <summary>Which part of the PC uses how much: the parts add up to the number in the head.</summary>
    private FrameworkElement? PowerPart()
    {
        if (Absent("power")) return null;
        bool split = !Absent("pwcores");
        List<(string Name, Func<double?> Value, History Past, Brush Color)> parts = [];
        if (split) parts.Add(("Cores", () => data.Power.Cores, data.CoresPowerHistory, look.Fill));
        else if (!Absent("pwchip")) parts.Add(("Chip", () => data.Power.Chip, data.ChipPowerHistory, look.Fill));
        if (!Absent("pwgpu")) parts.Add(("GPU", () => data.Power.Gpu, data.GpuPowerHistory, look.Plot));
        if (split) parts.Add(("Rest", () => data.Power.Rest, data.RestPowerHistory, look.Track));

        FrameworkElement head = Row(8, 1, Icon("power", look.Icon), Title(T(OnlyGraphics ? "Graphics power" : "Power")), Small(() => settings.Shows("pwtoday") ? string.Format(T("Today {0} kWh"), data.EnergyToday.ToString("0.00", CultureInfo.CurrentCulture)) : "", look.Dim), At(Head(() => Format.Number(data.Power.Total), "W"), left: 6));
        PartsGraph? graph = null;
        if (settings.Shows("powergraph") && parts.Count > 0)
        {
            graph = new PartsGraph(look, settings.GraphStyle, [.. parts.Select(p => (p.Past, p.Color))], i => string.Join(", ", parts.Select(p => T(p.Name) + " " + Fact(p.Past.Values[i], " W")))) { Height = look.U(Math.Max(16, settings.GraphHeight - 2)) };
            AutomationProperties.SetName(graph, T("Power"));
            At(graph, top: 8, bottom: 8);
            On(graph.Refresh);
        }
        var key = new FitRow { Gap = look.U(14) };
        foreach (var p in parts) key.Children.Add(Row(5, -1, Mark(p.Color), Small(() => T(p.Name), look.Dim), Small(() => Fact(p.Value(), ""))));
        Hit card = Card(Column(head, graph, parts.Count > 1 ? key : null), T("Open Task Manager"), actions.Tasks);
        string? tip = null;
        On(() =>
        {
            var measured = TimeSpan.FromSeconds(data.EnergySeconds);
            string now = string.Format(T(OnlyGraphics ? "Now only the graphics card: the power of the processor is not known. Measured today for {0} h {1} m." : "Processor and graphics, measured for {0} h {1} m. Not the whole PC."), (int)measured.TotalHours, measured.Minutes);
            if (now != tip) card.ToolTip = tip = now;
        });
        return card;
    }

    // ---- network

    /// <summary>One graph: the line that carries the PC's own connection. Every other network is a row with its speeds.</summary>
    private FrameworkElement? Network()
    {
        AdapterInfo[] shown = [.. Shown(data.Adapters)];
        if (shown.Length == 0) return null;
        bool vpnUp = data.Adapters.Any(a => a is { Id: "vpn", Connected: true }) && settings.Shows("nic:vpn");
        string? carrier = AdapterPicker.Carrier(data.Adapters)?.Id;
        AdapterInfo? main = AdapterPicker.Carrier(shown) ?? shown.FirstOrDefault(a => AdapterPicker.IsOwn(a.Id));
        AdapterInfo A(AdapterInfo first) => data.Adapters.FirstOrDefault(a => a.Id == first.Id) ?? first;
        // A fixed width: the numbers beside do not move when one gets a digit more.
        TextBlock Rate(string arrow, Func<double?> value, Brush color, double size, bool bold)
        {
            TextBlock t = Txt(() => arrow + " " + Format.Rate(value()), color, size, bold);
            (t.MinWidth, t.TextAlignment) = (look.U(size * 2.95), TextAlignment.Right);
            return t;
        }
        var all = new StackPanel();
        if (main is AdapterInfo m)
        {
            if (!m.Connected) all.Children.Add(Row(8, 1, Icon(m.Id, look.Icon), Name(() => m.Name, look.Text, 15, true), Txt(() => T("Disconnected"), look.Dim)));
            else
            {
                all.Children.Add(Row(8, 1, Icon(m.Id, look.Icon), Name(() => m.Name, look.Text, 15, true), Rate("↓", () => A(m).Down, look.Down, 15, true), At(Rate("↑", () => A(m).Up, look.Up, 15, true), left: 4), Small(() => T("MB/s"), look.Dim)));
                if (settings.Shows("netgraph"))
                {
                    var graph = new NetGraph(look, settings.GraphStyle, m.UpHistory, m.DownHistory, i => $"↓ {Format.Rate(m.DownHistory.Values[i])}  ↑ {Format.Rate(m.UpHistory.Values[i])}", () => "") { Height = look.U(Math.Round(settings.GraphHeight * 62 / 48.0)) };
                    AutomationProperties.SetName(graph, m.Name);
                    On(graph.Refresh);
                    all.Children.Add(At(graph, top: 8, bottom: 6));
                }
                if (shortened < 3)
                {
                    string Note() => string.Join(", ", new[] { settings.Shows("netip") ? A(m).Address ?? "" : "", m.Id == carrier && vpnUp ? T("includes VPN") : "" }.Where(s => s.Length > 0));
                    FrameworkElement peak = settings.Shows("netgraph") ? Row(7, -1, Small(() => T("Peak"), look.Dim), Small(() => Format.Peak(m.DownHistory.Peak), look.Down), Small(() => Format.Peak(m.UpHistory.Peak), look.Up)) : Space();
                    all.Children.Add(Row(8, 0, Small(Note, look.Dim), peak));
                }
            }
        }
        foreach (AdapterInfo first in shown.Where(a => a.Id != main?.Id))
        {
            // A long name takes the place of the address; that is in Details then.
            bool address = settings.Shows("netip") && shortened < 3 && first.Name.Length <= 16;
            List<UIElement> parts = [Icon(first.Id, look.Dim, 16), Name(() => first.Name), Rate("↓", () => A(first).Down, look.Down, 14, false), Rate("↑", () => A(first).Up, look.Up, 14, false)];
            if (address) parts.Add(At(Small(() => A(first).Address ?? "", look.Dim), left: 6));
            Grid row = first.Connected ? Row(7, 1, [.. parts])
                : Row(7, 1, Icon(first.Id == "vpn" ? "vpnOff" : first.Id, look.Dim, 16), Name(() => first.Name), Small(() => T("Disconnected"), first.Id == "vpn" && settings.WarnVpn ? look.Yellow : look.Dim));
            if (all.Children.Count == 0) { all.Children.Add(row); continue; }
            all.Children.Add(new Border { BorderBrush = look.Track, BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(0, look.U(9), 0, 0), Padding = new Thickness(0, look.U(8), 0, 0), Child = row });
        }
        return Card(all, T("Open Network and Sharing Center"), actions.Network);
    }

    // ---- drives

    public static string KindName(DriveKind kind) => kind switch { DriveKind.Auto => T("Automatic"), DriveKind.Cloud => T("Cloud"), DriveKind.Network => T("Network drive"), DriveKind.Removable => T("Removable"), _ => kind.ToString().ToUpperInvariant() };

    private FrameworkElement? DriveList()
    {
        DriveInfoLine[] shown = [.. Shown(data.Drives)];
        if (shown.Length == 0) return null;
        bool free = settings.Shows("diskfree"), active = settings.Shows("diskactive") && shown.Any(d => d.Activity is not null), warm = settings.Shows("disktemp") && shown.Any(d => d.HasSensor && !d.Kind.IsFar());
        double height = look.U(shown.Length > 5 ? 24 : 27);
        var list = new StackPanel();
        foreach (DriveInfoLine first in shown)
        {
            string letter = first.Letter;
            DriveInfoLine D() => data.Drives.FirstOrDefault(d => d.Letter == letter) ?? first;
            Level Full() => state["full:" + letter];
            Level Hot() => state["temp:" + letter];
            var row = new Grid { Height = height };
            void Cell(double width, UIElement e, bool last = false)
            {
                Grid.SetColumn(e, row.ColumnDefinitions.Count);
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = double.IsNaN(width) ? new GridLength(1, GridUnitType.Star) : new GridLength(look.U(width)) });
                if (!last) row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(look.U(8)) });
                row.Children.Add(e);
            }
            TextBlock End(TextBlock t) { t.HorizontalAlignment = HorizontalAlignment.Right; return t; }
            var bar = new Bar(look, look.U(6));
            TextBlock percent = End(Txt(() => Format.Percent(D().UsedPercent), bold: true));
            On(() => { percent.Foreground = look.For(Full(), look.Text); bar.Set(D().UsedPercent, look.For(Full(), look.Fill)); });
            // A drive that is not well keeps its color, also after its warning was seen.
            Level ill = state["health:" + letter];
            if (settings.Icons) Cell(18, Icon(Icons.Of(first.Kind), look.For(ill, look.Dim), 17));
            Cell(13, Txt(() => letter, look.For(ill, look.Text), bold: true));
            Cell(free ? warm ? 62 : 92 : double.NaN, bar);
            Cell(44, percent, !free && !active && !warm);
            if (free)
            {
                // The word is quiet, the number is not. In both languages the word stands behind.
                var room = Row(3, -1, Small(() => Format.Space(D().FreeBytes)), Small(() => T("free"), look.Dim));
                room.HorizontalAlignment = HorizontalAlignment.Right;
                Cell(double.NaN, room, !active && !warm);
            }
            if (active)
            {
                FrameworkElement busy = Space();
                if (first.Activity is History h) { var g = new SmallGraph(look, settings.GraphStyle, h) { Height = look.U(16), VerticalAlignment = VerticalAlignment.Center }; On(g.Refresh); AutomationProperties.SetName(g, letter + ": " + T("Activity")); busy = g; }
                Cell(44, busy, !warm);
            }
            if (warm)
            {
                bool has = first.HasSensor && !first.Kind.IsFar();
                TextBlock heat = End(Txt(() => has ? Temp(D().Temperature) : "", bold: true));
                On(() => heat.Foreground = D().Temperature is null ? look.Dim : look.For(Hot(), look.Text));
                Cell(settings.Fahrenheit ? 34 : 28, heat, true);
            }
            Hit hit = Click(row, "", () => actions.Drive(letter));
            string kind = KindName(first.Kind), told = "";
            On(() =>
            {
                string about = string.Format(T("{0}, open in Explorer"), $"{letter}: {first.Label} ({kind})" + (D().Activity?.Last is double busy ? ", " + string.Format(T("{0} active"), Format.Percent(busy)) : ""));
                if (about == told) return;
                AutomationProperties.SetName(hit, about);
                hit.ToolTip = told = about;
            });
            list.Children.Add(hit);
        }
        return Card(list, topAndBottom: 8);
    }

    // ---- details and the bottom row

    private static string DetailIcon(string group) => group switch { "net" => "eth", "disk" => "ssd", _ => group };

    /// <summary>Details stands in the place of the cards.</summary>
    private StackPanel Details()
    {
        var list = new StackPanel();
        foreach (var group in DetailRows.Where(r => settings.Shows(r.Id) && !Absent(r.Id)).GroupBy(r => r.Group))
        {
            if (group.Key is "hour" or "week")
            {
                // Saved days are shown also while the power cannot be read.
                if (group.Key == "hour" || !Absent("power") || HasWeek) list.Children.Add(At(group.Key == "hour" ? LastHour() : LastWeek(), top: list.Children.Count > 0 ? settings.Spacing : 0));
                continue;
            }
            // What does not change stands beside the title and takes no row.
            // Modules of several sizes are too long for that: a number is never cut.
            string[] fixedFacts = [.. group.Select(r => r.Id).Where(id => id == "mspd" || (id == "memmods" && data.Details.GetValueOrDefault(id)?.Contains(',') != true))];
            TextBlock model = Name(() => group.Key switch { "cpu" => data.CpuName, "gpu" => data.GpuName, "mem" => fixedFacts.All(id => data.Details.GetValueOrDefault(id) is null) ? fixedFacts.Length > 0 ? Format.None : "" : string.Join(", ", fixedFacts.Select(id => data.Details.GetValueOrDefault(id) ?? Format.None)), _ => "" }, look.Dim);
            model.HorizontalAlignment = HorizontalAlignment.Right;
            StackPanel rows = Column(At(Row(8, 2, Icon(DetailIcon(group.Key), look.Icon), Title(SectionName(group.Key)), model), bottom: 3));
            void Line(FrameworkElement name, TextBlock value)
            {
                value.HorizontalAlignment = HorizontalAlignment.Right;
                Grid row = Row(12, 1, name, value);
                row.Height = look.U(24);
                rows.Children.Add(row);
            }
            foreach ((string id, string _, string label) in group)
            {
                if (fixedFacts.Contains(id)) continue;
                if (id == "health")
                {
                    foreach (DriveInfoLine d in Shown(data.Drives).Where(d => d.Asked || d.Health != DriveHealth.Unknown || state["health:" + d.Letter] != Level.Ok))
                    {
                        string letter = d.Letter;
                        Level level = state["health:" + letter];
                        Line(Small(() => string.Format(T("Health of {0}"), letter), look.Dim), Name(() => Condition(letter), look.For(level, d.Health == DriveHealth.Unknown ? look.Dim : look.Text), bold: level != Level.Ok));
                    }
                    continue;
                }
                string Label() => id switch { "d2" when data.SecondSensorDisk is string disk => string.Format(T("{0}, sensor 2"), disk), "gpu2" => T(data.GpuSecondName), _ => T(label) };
                Line(Small(Label, look.Dim), Name(() => data.Details.GetValueOrDefault(id) ?? Format.None));
            }
            // Only the head: no drive says how it is.
            if (rows.Children.Count == 1 && fixedFacts.Length == 0) continue;
            Hit card = Card(rows);
            card.Padding = new Thickness(look.U(14), look.U(10), look.U(14), look.U(7));
            list.Children.Add(At(card, top: list.Children.Count > 0 ? settings.Spacing : 0));
        }
        return list;
    }

    /// <summary>Processor and graphics during the last hour. The mouse over one graph shows the same moment in both.</summary>
    private FrameworkElement LastHour()
    {
        int mine = updates.Count;
        int? at = null;
        Action[] texts = [];
        var graphs = new List<HourGraph>();
        // The panel is built once before the first reading: then there is no time yet.
        string Clock(int point) => data.CpuHour.Load.TimeOf(point) is DateTime t ? t.ToLocalTime().ToString("HH:mm") : "";
        StackPanel rows = Column(Row(8, 2, Icon("head", look.Icon), Title(T("Last hour")), Right(Small(() => T(data.CpuHour is { Temperature.Highest: null, Load.Highest: not null } && data.GpuHour.Temperature.Highest is null ? "load" : "line temperature, area load"), look.Dim))));
        void Part(string id, string name, Func<Hour> hour)
        {
            Limit Limits() => settings.Limits[id];
            // Beside the name: the highest values, or those of the moment under the mouse.
            double? Heat() => at is int i ? hour().Temperature[i] : hour().Temperature.Highest;
            TextBlock heat = Small(() => Heat() is double c ? Temp(c) : at is null || hour().Temperature.Highest is null ? "" : Format.None);
            On(() =>
            {
                Level l = Heat() is double c ? c >= Limits().Red ? Level.Red : c >= Limits().Amber ? Level.Amber : Level.Ok : Level.Ok;
                (heat.Foreground, heat.FontWeight) = (look.For(l, look.Text), l == Level.Ok ? FontWeights.Normal : FontWeights.SemiBold);
            });
            rows.Children.Add(At(Row(7, 2, Icon(id, look.Dim, 16), Small(() => name), Right(Small(() => at is int i ? Clock(i) : T("highest"), look.Dim)), heat, Small(() => Format.Percent(at is int i ? hour().Load[i] : hour().Load.Highest))), top: 7));
            var graph = new HourGraph(look, hour(), Limits) { Height = look.U(46), Margin = new Thickness(0, look.U(4), 0, 0) };
            graph.Pointed += point =>
            {
                at = point;
                foreach (HourGraph g in graphs) g.Marker = point;
                foreach (Action u in texts) u();
            };
            On(graph.Refresh);
            On(() => AutomationProperties.SetName(graph, $"{name}: {T("Last hour")}, {T("highest")} {heat.Text}"));
            graphs.Add(graph);
            rows.Children.Add(graph);
        }
        Part("cpu", T("Processor"), () => data.CpuHour);
        if (!Absent("gpuload") || !Absent("gputemp")) Part("gpu", T("Graphics"), () => data.GpuHour);
        TextBlock Hours(int point, HorizontalAlignment side) { TextBlock t = Small(() => Clock(point), look.Dim); t.HorizontalAlignment = side; return t; }
        rows.Children.Add(At(new Grid { Children = { Hours(0, HorizontalAlignment.Left), Hours(HourLog.Points / 2, HorizontalAlignment.Center), Hours(HourLog.Points, HorizontalAlignment.Right) } }, top: 4));
        texts = [.. updates.Skip(mine)];
        Hit card = Card(rows);
        card.Padding = new Thickness(look.U(14), look.U(10), look.U(14), look.U(8));
        return card;

        static TextBlock Right(TextBlock t) { t.HorizontalAlignment = HorizontalAlignment.Right; return t; }
    }

    private bool HasWeek => data.EnergyWeek.Any(d => d.KilowattHours is not null);

    /// <summary>One bar per day. The mouse over a day shows how long was measured.</summary>
    private FrameworkElement LastWeek()
    {
        const double Tall = 30;
        int mine = updates.Count;
        int? at = null;
        Action[] texts = [];
        CultureInfo culture = CultureInfo.GetCultureInfo(settings.Language == "tr" ? "tr-TR" : "en-US");
        (DateOnly Day, double? Energy, double Seconds)? Of(int i) => i < data.EnergyWeek.Count ? data.EnergyWeek[i] : null;
        string Called(int i) => i == 6 ? T("Today") : Of(i) is { } d ? d.Day.ToString("ddd", culture) : "";
        string Measured(double seconds) => seconds >= 3600 ? string.Format(T("{0} h measured"), Math.Round(seconds / 3600)) : string.Format(T("{0} min measured"), Math.Round(seconds / 60));
        // Half a watt all day is no reason for a full bar.
        double Top() => Math.Max(0.1, data.EnergyWeek.Max(d => d.KilowattHours) ?? 0);
        string Sum() => HasWeek ? Format.Energy(data.EnergyWeek.Sum(d => d.KilowattHours ?? 0)) + " kWh" : Format.None;
        TextBlock what = Small(() => at is not int i ? T("total") : Of(i) is { Energy: not null } d ? Measured(d.Seconds) : T("not measured"), look.Dim);
        what.HorizontalAlignment = HorizontalAlignment.Right;
        Grid head = Row(8, 2, Icon("power", look.Icon), Txt(() => at is int i ? string.Format(T("Energy, {0}"), Called(i)) : T("Energy, last 7 days"), bold: true), what, Small(() => at is not int i ? Sum() : Of(i)?.Energy is double k ? Format.Energy(k) + " kWh" : Format.None));
        head.Background = Brushes.Transparent;
        head.ToolTip = T("Only processor and graphics, while the panel runs. Not the whole PC.");
        var days = new Grid { Height = look.U(Tall + 36) };
        for (int n = 0; n < 7; n++)
        {
            int day = n;
            var bar = new Border { CornerRadius = new CornerRadius(look.U(2), look.U(2), 0, 0) };
            TextBlock value = Txt(() => Format.Energy(Of(day)?.Energy), size: 13), name = Txt(() => Called(day), day == 6 ? look.Text : look.Dim, 13);
            (value.HorizontalAlignment, name.HorizontalAlignment) = (HorizontalAlignment.Center, HorizontalAlignment.Center);
            On(() =>
            {
                double? k = Of(day)?.Energy;
                value.Foreground = k is null ? look.Dim : look.Text;
                bar.Height = k is double v ? Math.Max(look.U(2), look.U(Tall * v / Top())) : 1;
                bar.Background = k is null ? look.Track : day == 6 || day == at ? look.Fill : look.Plot;
            });
            var column = new Grid { Background = Brushes.Transparent, Children = { At(new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Children = { value, At(bar, top: 2), At(name, top: 2) } }, 4, 0, 4) } };
            void Point(int? to) { at = to; foreach (Action u in texts) u(); }
            column.MouseEnter += (_, _) => Point(day);
            column.MouseLeave += (_, _) => Point(null);
            On(() => AutomationProperties.SetName(column, $"{name.Text}: {value.Text} kWh"));
            Grid.SetColumn(column, n);
            days.ColumnDefinitions.Add(new ColumnDefinition());
            days.Children.Add(column);
        }
        // The first and the last bar end with the text above.
        days.Margin = new Thickness(look.U(-4), look.U(5), look.U(-4), 0);
        texts = [.. updates.Skip(mine)];
        Hit card = Card(Column(head, days));
        card.Padding = new Thickness(look.U(14), look.U(10), look.U(14), look.U(8));
        return card;
    }

    private string Condition(string letter)
    {
        DriveInfoLine? drive = data.Drives.FirstOrDefault(d => d.Letter == letter);
        string word = T(state["health:" + letter] switch { Level.Red => "fails", Level.Amber => "wears out", _ when drive is not { Health: DriveHealth.Good } => "not known", _ => "good" });
        return drive?.Life is double life ? string.Format(T("{0}, {1} of its life left"), word, Format.Percent(life)) : word;
    }

    private FrameworkElement Bottom(bool details)
    {
        // The word of the new version is quiet but always there, also during a warning.
        FrameworkElement news = data.NewVersion is string version ? new Hit(look, Small(() => string.Format(T("New version {0}"), version)), T("Open the settings"), actions.NewVersion)
            : details ? Small(() => string.Format(T("Version {0}"), Program.Version), look.Dim) : Space();
        if (!settings.Shows("more")) { news.HorizontalAlignment = HorizontalAlignment.Right; return At(news, 14, 12, 14, 6); }
        string text = T(details ? "Back to the panel" : "Details");
        var hit = new Hit(look, At(Row(10, 0, Txt(() => text, look.Dim), news, Chevron(details)), 6, 4, 6, 4), "", () => { settings.DetailsOpen = !settings.DetailsOpen; toTop = true; actions.Changed(); });
        AutomationProperties.SetName(hit, text);
        return At(hit, 8, 8, 8, 2);
    }
}
