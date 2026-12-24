using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using PcPanel.Core;
using PcPanel.Desktop;
using static PcPanel.Texts;

namespace PcPanel;

internal sealed class PanelWindow : Window
{
    private const double Gap = 12;

    private readonly DesktopLayer layer;
    private readonly Collector collector = new(Store.LoadEnergy(), Store.Log);
    private readonly WeatherService weather = new();
    private readonly UpdateService updates = new(Program.Version, System.IO.Path.Combine(Store.Folder, "update"), SensorPart.Possible ? SensorPart.Update : null, Store.Log);
    private readonly Assessor assessor = new();
    private readonly PanelView view;
    private readonly DispatcherTimer tick = new(DispatcherPriority.Background), save = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private readonly System.Windows.Forms.NotifyIcon tray;
    private SettingsWindow? settingsWindow;
    private Snapshot snapshot = new();
    private string display = "all", displayId = "";
    /// <summary>The display the panel is on, by the name of Windows.</summary>
    public string DisplayId { get => displayId; set => displayId = value; }
    /// <summary>The displays that are on. Pictures have their own.</summary>
    public IReadOnlyList<ScreenInfo> Screens => SampleScreens ?? Monitors.All();
    public IReadOnlyList<ScreenInfo>? SampleScreens { get; set; }
    private FeedState? lastFeed;
    private double? dragFrom, dragTop;
    private TimeSpan energySaved;
    /// <summary>Somebody can see the panel. Otherwise values are read, but nothing is drawn.</summary>
    private bool seen = true;

    public Settings Settings { get; private set; }
    public WeatherService Weather => weather;
    public Collector Collector => collector;
    public UpdateService Updates => updates;
    /// <summary>The values of the last second. Pictures set them.</summary>
    public Snapshot Latest { get => snapshot; set => snapshot = value; }
    /// <summary>The size of the display the panel is on, such as 3840 × 2160; empty before the panel has its place.</summary>
    public string Display => display == "all" ? "" : display.Replace("x", " × ");
    /// <summary>New values were read. The settings show some of them.</summary>
    public event Action? Fresh;

    public PanelWindow(Settings settings)
    {
        Settings = settings;
        Title = "PC Panel";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Background = Brushes.Transparent;

        view = new PanelView(settings, new PanelActions(OpenFor, Opener.Tasks, Opener.Aida, Opener.Services, Opener.Network, () => OpenSettings(SettingsWindow.About), d => Settings.SeenHealth.Add(assessor.HealthKey(d)), () => { Redraw(); SaveSoon(); }), weather.Get);
        Content = view.Root;

        layer = new DesktopLayer(this) { MeasureHeight = Fit };
        layer.Happened += Store.Log;
        layer.DisplayChanged += d => { (display, displayId) = ($"{d.Screen.Width}x{d.Screen.Height}", layer.DisplayId); ApplySettings(false); };
        // Drawn with the values of the last second. An extra reading would push the graphs one second on.
        layer.Appeared += () => { NoteSeen(true); Redraw(); };
        weather.Changed += Redraw;
        updates.Changed += () => { snapshot = snapshot with { NewVersion = updates.Newer }; MakeMenus(); Redraw(); };
        tick.Tick += (_, _) => Tick();
        save.Tick += (_, _) => { save.Stop(); Store.Save(Settings); };

        tray = new System.Windows.Forms.NotifyIcon { Icon = TrayIcon.Make(), Text = "PC Panel", Visible = true };
        tray.MouseClick += (_, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) ToggleVisible(); };
        MakeMenus();

        PreviewMouseLeftButtonDown += StartDrag;
        ContextMenuOpening += (_, e) => NameTheClick(e.OriginalSource as DependencyObject);
        PreviewMouseMove += Drag;
        PreviewMouseLeftButtonUp += EndDrag;
        SourceInitialized += (_, _) => { updates.LookBack(); ApplySettings(false); Tick(); tick.Start(); };
        Closed += (_, _) =>
        {
            tick.Stop();
            if (save.IsEnabled) Store.Save(Settings);
            settingsWindow?.Close();
            tray.Visible = false;
            tray.Dispose();
            layer.Dispose();
            Store.SaveEnergy(collector.Energy);
            collector.Dispose();
            weather.Dispose();
            updates.Dispose();
            Store.Log("exit");
        };
    }

    private double Fit(double most)
    {
        DisplaySize size = Settings.SizeFor(display, displayId);
        if (Math.Abs(most - fitted) > 0.5) { fitted = most; view.Apply(Settings, size.FontSize, size.Width, most); view.Show(snapshot, assessor.Assess(snapshot, Settings, collector.Elapsed)); }
        return Math.Min(most, view.WantedHeight);
    }

    private double fitted = 1360;

    private void Tick()
    {
        updates.Tick(Settings.LookForUpdates);
        NoteSeen(layer.LookSeen());
        ReadNow();
        if (collector.Feed != lastFeed) Store.Log($"AIDA64 data: {collector.Feed}");
        lastFeed = collector.Feed;
        if (collector.Feed == FeedState.Live && Settings is { UseAida: true, KnownAida: false })
        {
            Settings.KnownAida = true;
            MakeMenus();
            SaveSoon();
        }
        if (collector.Elapsed - energySaved >= TimeSpan.FromMinutes(5))
        {
            energySaved = collector.Elapsed;
            Store.SaveEnergy(collector.Energy);
        }
        if (snapshot.Adapters.FirstOrDefault(a => a is { Id: "vpn", Connected: true }) is AdapterInfo vpn && (vpn.Name != Settings.KnownVpn || !Settings.VpnUsed))
        {
            (Settings.KnownVpn, Settings.VpnUsed) = (vpn.Name, true);
            SaveSoon();
        }
        Redraw();
        Fresh?.Invoke();
    }

    /// <summary>Reads all sources at once, so a new choice shows without waiting.</summary>
    public void ReadNow() => snapshot = collector.Read(Settings, seen) with { NewVersion = updates.Newer };

    private int seenNotes;

    private void NoteSeen(bool now)
    {
        if (now == seen) return;
        seen = now;
        // Enough to check that it works; a busy day would fill the log.
        if (++seenNotes <= 12) Store.Log(seen ? "panel is seen again" : "panel cannot be seen: values are read, nothing is drawn");
    }

    private string warned = "";
    private int warnedNotes;

    /// <summary>Which values warn, by their short names: explains later why the panel changed its height.</summary>
    private void NoteWarnings(Assessment state)
    {
        string now = string.Join(", ", state.Levels.Where(l => l.Value != Level.Ok).Select(l => l.Key).Order());
        if (now == warned) return;
        warned = now;
        if (++warnedNotes <= 20) Store.Log(now.Length > 0 ? "warnings: " + now : "no warning any more");
    }

    private void Redraw()
    {
        // Warnings count the time also while nobody looks.
        (int, int) seenDrives = (Settings.SeenHealth.Count, Settings.SeenCounts.Count);
        Assessment state = assessor.Assess(snapshot, Settings, collector.Elapsed);
        // A drive that is fine again or got worse is taken off the list of those the person has seen.
        if ((Settings.SeenHealth.Count, Settings.SeenCounts.Count) != seenDrives) SaveSoon();
        NoteWarnings(state);
        if (seen && view.Show(snapshot, state)) layer.Place();
    }

    /// <summary>Brings changed settings to the screen; the settings window calls this for every change.</summary>
    /// <returns>True when the colors of settings and menus changed too.</returns>
    public bool ApplySettings(bool store = true)
    {
        bool colors = Styles.Use(Themes.Get(Settings.Theme).On(Settings.Background));
        DisplaySize size = Settings.SizeFor(display, displayId);
        view.Apply(Settings, size.FontSize, size.Width, fitted);
        layer.PanelWidth = view.Width;
        layer.Margin = Gap;
        layer.Top = size.Top;
        layer.Edge = Settings.Edge;
        layer.Wanted = Settings.Display;
        if (layer.Layer != Settings.Layer) { layer.Layer = Settings.Layer; layer.ApplyLayer(); }
        tick.Interval = TimeSpan.FromSeconds(Settings.RefreshSeconds);
        MakeMenus();
        Redraw();
        layer.Place();
        if (!store) return colors;
        Settings.KeepSize(display, displayId);
        Store.ApplyStart(Settings.StartWithWindows);
        SaveSoon();
        return colors;
    }

    public string AdapterName(string id) => snapshot.Adapters.FirstOrDefault(a => a.Id == id)?.Name is { Length: > 0 } name ? name : id switch { "eth" => "Ethernet", "vpn" => "VPN", "ts" => "Tailscale", "wsl" => "WSL", "wwan" => T("Mobile broadband"), _ => "Wi-Fi" };

    public DisplaySize Size() => Settings.SizeFor(display, displayId);

    public void Replace(Settings s)
    {
        Settings = s;
        ApplySettings();
    }

    private void SaveSoon() { save.Stop(); save.Start(); }

    /// <summary>A click on a card. When the chosen program is gone, the settings open where another one can be chosen.</summary>
    private async void OpenFor(string section, string letter, City? city)
    {
        if (await Opener.Open(ClickTargets.Of(Settings, section), letter, city)) return;
        Store.Log($"the program or folder for the click on {section} is not there");
        OpenSettings("Sections");
        settingsWindow?.ShowClick(section);
    }

    private void OpenSettings() => OpenSettings("");

    public string NewVersionWords(string version) => string.Format(T(updates.CanInstall ? "Update to {0}" : "Get version {0}"), version);

    /// <summary>Installs the newer version, with the page that shows how far it is. A copy outside of Program Files opens the page of the release.</summary>
    public void GetNewVersion()
    {
        if (!updates.CanInstall) { Opener.NewVersion(); return; }
        OpenSettings(SettingsWindow.About);
        _ = updates.Update();
    }

    /// <param name="page">Empty: the page that is open, or the first one.</param>
    private void OpenSettings(string page)
    {
        if (settingsWindow is null)
        {
            settingsWindow = new SettingsWindow(this);
            settingsWindow.Closed += (_, _) => { settingsWindow = null; _ = CleanUp(); };
            settingsWindow.Show();
        }
        if (page.Length > 0) settingsWindow.Go(page);
        settingsWindow.Activate();
    }

    /// <summary>
    /// .NET keeps the memory of a closed window until it needs room, which can take hours in a program that does so little.
    /// Once after closing, the panel gives it back.
    /// </summary>
    private async Task CleanUp()
    {
        await Task.Delay(3000);
        if (settingsWindow is null) GC.Collect(2, GCCollectionMode.Aggressive, true, true);
    }

    private string menuKey = "";

    private MenuItem? action, twin;

    /// <summary>The menu begins with what a click on the card under the mouse does.</summary>
    private void NameTheClick(DependencyObject? at)
    {
        if (ContextMenu is not ContextMenu menu) return;
        if (action is not null) menu.Items.Remove(action);
        if (twin is not null) twin.Visibility = Visibility.Visible;
        action = twin = null;
        while (at is not null and not Hit { Run: not null, Does.Length: > 0 }) at = at is Visual ? VisualTreeHelper.GetParent(at) : LogicalTreeHelper.GetParent(at);
        if (at is not Hit { Run: Action run } hit) return;
        // "Open AIDA64" is in the menu anyway: over the temperature it stands on top instead.
        twin = menu.Items.OfType<MenuItem>().FirstOrDefault(i => i.Header as string == hit.Does);
        if (twin is not null) twin.Visibility = Visibility.Collapsed;
        action = new MenuItem { Header = hit.Does };
        action.Click += (_, _) => run();
        menu.Items.Insert(0, action);
    }

    private void MakeMenus()
    {
        // Every step of a slider comes here; the menus change only with these.
        string key = string.Join('|', Settings.Language, Settings.UseAida && Settings.KnownAida, updates.Newer, Styles.Now);
        if (key == menuKey) return;
        menuKey = key;
        (string Text, Action Run)[] items = [(T("Settings"), OpenSettings), (T("Open AIDA64"), Opener.Aida), (T("Update the weather"), () => { weather.RefreshAll(); Redraw(); }), (T("Hide the panel"), ToggleVisible), (T("Exit"), Close)];
        var menu = new ContextMenu();
        foreach ((string text, Action run) in items.Where(i => i.Run != Opener.Aida || Settings is { UseAida: true, KnownAida: true }))
        {
            var i = new MenuItem { Header = text };
            i.Click += (_, _) => run();
            menu.Items.Add(i);
        }
        string? newer = updates.Newer is string version ? NewVersionWords(version) : null;
        if (newer is not null)
        {
            var get = new MenuItem { Header = newer };
            get.Click += (_, _) => GetNewVersion();
            menu.Items.Insert(0, get);
        }
        ContextMenu = menu;
        action = twin = null;
        var strip = new System.Windows.Forms.ContextMenuStrip { Renderer = new Styles.TrayMenu(), ForeColor = Styles.TrayMenu.Of(Styles.Now.Ink), ShowImageMargin = false };
        if (newer is not null) strip.Items.Add(newer, null, (_, _) => GetNewVersion());
        strip.Items.Add(T("Show or hide"), null, (_, _) => ToggleVisible());
        strip.Items.Add(T("Settings"), null, (_, _) => OpenSettings());
        strip.Items.Add(T("Exit"), null, (_, _) => Close());
        System.Windows.Forms.ContextMenuStrip? old = tray.ContextMenuStrip;
        tray.ContextMenuStrip = strip;
        old?.Dispose();
    }

    private void ToggleVisible()
    {
        if (IsVisible) { Hide(); return; }
        Show();
        seen = true;
        Redraw();
        layer.Place();
    }

    // Unlocked: the clock area moves the panel up and down.
    private void StartDrag(object sender, MouseButtonEventArgs e)
    {
        if (Settings.LockPosition || view.DragArea is not { IsMouseOver: true }) return;
        dragFrom = PointToScreen(e.GetPosition(this)).Y;
        dragTop = Size().Top;
        CaptureMouse();
        e.Handled = true;
    }

    private void Drag(object sender, MouseEventArgs e)
    {
        if (dragFrom is not double from || dragTop is not double top) return;
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleY;
        Size().Top = Math.Clamp(Math.Round(top + (PointToScreen(e.GetPosition(this)).Y - from) / scale), 0, 2000);
        layer.Top = Size().Top;
        layer.Place();
    }

    private void EndDrag(object sender, MouseButtonEventArgs e)
    {
        if (dragFrom is null) return;
        dragFrom = dragTop = null;
        ReleaseMouseCapture();
        ApplySettings();
        e.Handled = true;
    }
}

/// <summary>The mascot's head as an icon next to the clock.</summary>
internal static class TrayIcon
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool DestroyIcon(nint icon);

    /// <summary>The same picture for the title bar of a window.</summary>
    public static System.Windows.Media.ImageSource Picture()
    {
        using System.Drawing.Icon icon = Make();
        return System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
    }

    public static System.Drawing.Icon Make()
    {
        using var bitmap = new System.Drawing.Bitmap(32, 32);
        using (var g = System.Drawing.Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var body = new System.Drawing.SolidBrush(System.Drawing.ColorTranslator.FromHtml("#f3b562"));
            using var face = new System.Drawing.Pen(System.Drawing.ColorTranslator.FromHtml("#38220f"), 3) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round };
            using var shape = new System.Drawing.Drawing2D.GraphicsPath();
            shape.AddArc(1, 5, 12, 12, 180, 90); shape.AddArc(19, 5, 12, 12, 270, 90); shape.AddArc(19, 17, 12, 12, 0, 90); shape.AddArc(1, 17, 12, 12, 90, 90); shape.CloseFigure();
            g.FillPath(body, shape);
            g.DrawLine(face, 11, 13, 11, 16);
            g.DrawLine(face, 21, 13, 21, 16);
            g.DrawArc(face, 11, 15, 10, 8, 20, 140);
        }
        nint handle = bitmap.GetHicon();
        try { return (System.Drawing.Icon)System.Drawing.Icon.FromHandle(handle).Clone(); }
        finally { DestroyIcon(handle); }
    }
}
