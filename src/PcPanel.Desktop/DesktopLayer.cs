using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using PcPanel.Core;
using static PcPanel.Desktop.Native;

namespace PcPanel.Desktop;

public sealed record DisplayInfo(PixelRect Screen, PixelRect WorkArea, double Scale)
{
    public override string ToString() => $"{Screen.Width} x {Screen.Height}, {Scale * 100:0}%";
}

/// <summary>
/// Keeps a window directly above the desktop and below every normal window, never activates it,
/// and puts it back at the screen edge after display, taskbar and power changes.
/// </summary>
public sealed class DesktopLayer : IDisposable
{
    private readonly Window window;
    private readonly WinEventProc onForeground;
    private readonly DispatcherTimer watch, settle;
    private readonly int taskbarCreated;
    private HwndSource? source;
    private nint hwnd, hook, moveHook, minimizeHook, power;
    private bool moving, locked, dark, seen = true;
    private readonly long started = Environment.TickCount64;
    private int failures, settleRuns, orderNotes;
    private long orderMinute;

    public double PanelWidth { get; set; } = 384;
    public double Margin { get; set; } = 12;
    public double Top { get; set; } = 12;
    public ScreenEdge Edge { get; set; } = ScreenEdge.Right;
    public PanelLayer Layer { get; set; } = PanelLayer.BehindWindows;
    public DisplayInfo? Display { get; private set; }
    /// <summary>Which display the panel is on now.</summary>
    public string DisplayId { get; private set; } = "";
    /// <summary>The chosen display; empty for the main one, which also takes over while the chosen one is off.</summary>
    public string Wanted { get; set; } = "";

    /// <summary>Returns the wanted height for the given largest height, both in device independent units.</summary>
    public Func<double, double>? MeasureHeight { get; set; }

    public event Action<string>? Happened;
    public event Action<DisplayInfo>? DisplayChanged;
    /// <summary>The panel can be seen again after it was covered, locked or on a dark display.</summary>
    public event Action? Appeared;

    /// <summary>
    /// False when no pixel of the panel can be seen: windows cover all of it, the PC is locked or the display is off.
    /// When in doubt it is true: drawing for nobody costs little, a panel that stands still is wrong.
    /// </summary>
    public bool LookSeen()
    {
        bool before = seen;
        // The first seconds belong to the start, when the window is not in its place yet.
        seen = hwnd == 0 || Environment.TickCount64 - started < 5000 || (window.IsVisible && !locked && !dark && !Covered());
        if (seen && !before) Appeared?.Invoke();
        return seen;
    }

    public DesktopLayer(Window window)
    {
        this.window = window;
        onForeground = (_, _, _, _, _, _, _) => CheckSoon();
        taskbarCreated = RegisterWindowMessage("TaskbarCreated");
        watch = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
        watch.Tick += (_, _) => FixOrder();
        settle = new DispatcherTimer(DispatcherPriority.Background);
        settle.Tick += (_, _) => Settle();
        window.SourceInitialized += (_, _) => Attach();
        window.StateChanged += (_, _) =>
        {
            if (window.WindowState == WindowState.Normal) return;
            Happened?.Invoke($"window state became {window.WindowState}, restored");
            window.WindowState = WindowState.Normal;
        };
    }

    private void Attach()
    {
        hwnd = new WindowInteropHelper(window).Handle;
        long style = GetWindowLongPtr(hwnd, GWL_EXSTYLE);
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, (nint)(style | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE));
        source = HwndSource.FromHwnd(hwnd);
        source.AddHook(OnMessage);
        hook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, 0, onForeground, 0, 0, WINEVENT_OUTOFCONTEXT);
        if (hook == 0) Happened?.Invoke("foreground hook failed, only the regular check works");
        // A window that is moved away or minimized can uncover the panel.
        moveHook = SetWinEventHook(EVENT_SYSTEM_MOVESIZEEND, EVENT_SYSTEM_MOVESIZEEND, 0, onForeground, 0, 0, WINEVENT_OUTOFCONTEXT);
        minimizeHook = SetWinEventHook(EVENT_SYSTEM_MINIMIZESTART, EVENT_SYSTEM_MINIMIZEEND, 0, onForeground, 0, 0, WINEVENT_OUTOFCONTEXT);
        if (!WTSRegisterSessionNotification(hwnd, 0)) Happened?.Invoke("no news about locking: the panel is drawn also while the PC is locked");
        power = RegisterPowerSettingNotification(hwnd, GUID_CONSOLE_DISPLAY_STATE, 0);
        watch.Start();
        if (Layer == PanelLayer.AlwaysOnTop) ApplyLayer();
        PlaceSoon("start");
    }

    private nint OnMessage(nint h, int msg, nint w, nint l, ref bool handled)
    {
        switch (msg)
        {
            case WM_WTSSESSION_CHANGE when w == WTS_SESSION_LOCK: locked = true; break;
            case WM_WTSSESSION_CHANGE when w == WTS_SESSION_UNLOCK: locked = false; LookSeen(); break;
            // GUID, length, then 0: off, 1: on, 2: dimmed.
            case WM_POWERBROADCAST when w == PBT_POWERSETTINGCHANGE && Marshal.PtrToStructure<Guid>(l) == GUID_CONSOLE_DISPLAY_STATE:
                dark = Marshal.ReadInt32(l, 20) == 0;
                if (!dark) LookSeen();
                break;
            // A mouse over the panel is proof that somebody sees it, also when a message was lost.
            case WM_MOUSEMOVE when locked || dark: locked = dark = false; break;
            case WM_MOUSEACTIVATE:
                handled = true;
                return MA_NOACTIVATE;
            case WM_WINDOWPOSCHANGING when !moving:
                var pos = Marshal.PtrToStructure<WINDOWPOS>(l);
                pos.flags |= SWP_NOZORDER;
                Marshal.StructureToPtr(pos, l, false);
                break;
            case WM_DISPLAYCHANGE: PlaceSoon("display changed"); break;
            case WM_DPICHANGED: PlaceSoon($"scale changed to {(int)(w & 0xFFFF) * 100 / 96}%"); break;
            case WM_SETTINGCHANGE when w == SPI_SETWORKAREA: PlaceSoon("work area changed"); break;
            case WM_POWERBROADCAST when w == PBT_APMSUSPEND: Happened?.Invoke("sleep"); break;
            case WM_POWERBROADCAST when w == PBT_APMRESUMEAUTOMATIC: PlaceSoon("wake"); break;
            default:
                if (msg == taskbarCreated) PlaceSoon("Explorer restarted");
                break;
        }
        return 0;
    }

    /// <summary>Displays settle slowly (a TV can take seconds), so the place is set again a few times.</summary>
    public void PlaceSoon(string why)
    {
        Happened?.Invoke(why);
        settleRuns = 0;
        settle.Stop();
        settle.Interval = TimeSpan.FromMilliseconds(why == "start" ? 1 : 500);
        settle.Start();
    }

    private void Settle()
    {
        Place();
        FixOrder();
        settle.Interval = TimeSpan.FromSeconds(2);
        if (++settleRuns >= 4) settle.Stop();
    }

    public void Place()
    {
        if (hwnd == 0) return;
        IReadOnlyList<ScreenInfo> all = Monitors.All();
        int at = Placement.Choose([.. all.Select(m => (m.Id, m.Main))], Wanted);
        // For a moment there can be none, while displays change.
        if (at < 0) return;
        DisplayInfo display = all[at].Info;
        bool other = display != Display || all[at].Id != DisplayId;
        (Display, DisplayId) = (display, all[at].Id);
        if (other)
        {
            Happened?.Invoke($"{(all[at].Main ? "main" : "chosen")} display {display}, {all.Count} on, work area height {display.WorkArea.Height}");
            DisplayChanged?.Invoke(display);
        }
        double height = MeasureHeight?.Invoke(Placement.MaxHeight(display.WorkArea, display.Scale, Margin, Top)) ?? window.ActualHeight;
        PixelRect want = Placement.Compute(display.WorkArea, display.Scale, PanelWidth, height, Margin, Edge, Top);
        if (GetWindowRect(hwnd, out RECT now) && ToRect(now) == want) return;
        SetWindowPos(hwnd, 0, want.Left, want.Top, want.Width, want.Height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        GetWindowRect(hwnd, out now);
        Happened?.Invoke($"placed at {now.Left},{now.Top} size {now.Right - now.Left} x {now.Bottom - now.Top}{(ToRect(now) == want ? "" : " (wanted " + want + ")")}");
    }

    /// <summary>Switches between staying behind windows and staying on top.</summary>
    public void ApplyLayer()
    {
        if (hwnd == 0) return;
        moving = true;
        try { SetWindowPos(hwnd, Layer == PanelLayer.AlwaysOnTop ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER); }
        finally { moving = false; }
        FixOrder();
    }

    private static PixelRect ToRect(RECT r) => new(r.Left, r.Top, r.Right, r.Bottom);

    private void CheckSoon()
    {
        FixOrder();
        LookSeen();
        // The shell animates Win+D: look again when it is done.
        foreach (int ms in (int[])[150, 450])
        {
            var again = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(ms) };
            again.Tick += (_, _) => { again.Stop(); FixOrder(); LookSeen(); };
            again.Start();
        }
    }

    private void FixOrder()
    {
        if (hwnd == 0 || !window.IsVisible) return;
        if (Layer == PanelLayer.AlwaysOnTop) return;
        OrderAction action = DesktopOrder.Decide(ReadOrder(out nint desktop, out nint below));
        if (action == OrderAction.None) { failures = 0; return; }
        // Directly above the desktop is right in both cases. HWND_BOTTOM could end under the desktop.
        nint after = HWND_BOTTOM;
        if (desktop != 0)
        {
            nint above = GetWindow(desktop, GW_HWNDPREV);
            after = above == 0 ? HWND_TOP : above;
        }
        moving = true;
        try { SetWindowPos(hwnd, after, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER); }
        finally { moving = false; }
        bool good = DesktopOrder.Decide(ReadOrder(out _, out _)) == OrderAction.None;
        failures = good ? 0 : failures + 1;
        if (good) NoteOrder(action == OrderAction.LiftOverDesktop ? "desktop was over the panel: lifted" : $"window {ClassOf(below)} was under the panel: sent back");
        else if (failures is 1 or 10) NoteOrder($"ORDER NOT ACCEPTED: {action}, try {failures}, window {ClassOf(below)}");
    }

    /// <summary>Another tool that also wants the bottom place could cause a note every second.</summary>
    private void NoteOrder(string text)
    {
        long minute = Environment.TickCount64 / 60000;
        if (minute != orderMinute) { orderMinute = minute; orderNotes = 0; }
        if (++orderNotes <= 10) Happened?.Invoke(text + (orderNotes == 10 ? " (more of these in this minute are not shown)" : ""));
    }

    private List<WindowKind> ReadOrder(out nint desktop, out nint below)
    {
        var order = new List<WindowKind>();
        desktop = below = 0;
        int guard = 0;
        // Normally the desktop is a few steps under the panel, so this short walk is enough.
        for (nint h = hwnd; h != 0 && desktop == 0 && guard++ < 5000; h = GetWindow(h, GW_HWNDNEXT))
        {
            WindowKind kind = KindOf(h);
            if (kind == WindowKind.Desktop) desktop = h;
            else if (kind == WindowKind.App && below == 0) below = h;
            order.Add(kind);
        }
        if (desktop != 0) return order;
        // No desktop under the panel: look for it above (Win+D), from the top down to the panel.
        for (nint h = GetTopWindow(0); h != 0 && h != hwnd && desktop == 0 && guard++ < 10000; h = GetWindow(h, GW_HWNDNEXT))
            if (KindOf(h) == WindowKind.Desktop) desktop = h;
        if (desktop != 0) order.Insert(0, WindowKind.Desktop);
        return order;
    }

    private bool Covered()
    {
        if (!GetWindowRect(hwnd, out RECT own)) return false;
        PixelRect panel = ToRect(own);
        return Coverage.Hides(panel, Above(panel));
    }

    /// <summary>The solid windows above the panel that reach into its place.</summary>
    private IEnumerable<PixelRect> Above(PixelRect panel)
    {
        int guard = 0;
        for (nint h = GetWindow(hwnd, GW_HWNDPREV); h != 0 && guard++ < 5000; h = GetWindow(h, GW_HWNDPREV))
        {
            if (!IsWindowVisible(h) || IsIconic(h) || !GetWindowRect(h, out RECT r) || r.Right <= panel.Left || r.Left >= panel.Right || r.Bottom <= panel.Top || r.Top >= panel.Bottom) continue;
            if (SolidPart(h, r) is PixelRect solid) yield return solid;
        }
    }

    /// <summary>The part of a window that lets nothing through; null when it may be transparent.</summary>
    private static PixelRect? SolidPart(nint h, RECT r)
    {
        long more = GetWindowLongPtr(h, GWL_EXSTYLE);
        // Overlays of games and drivers lie over the whole screen and are empty.
        if ((more & WS_EX_TRANSPARENT) != 0) return null;
        if ((more & WS_EX_LAYERED) != 0 && !(GetLayeredWindowAttributes(h, out _, out byte alpha, out uint flags) && flags == LWA_ALPHA && alpha == 255)) return null;
        if ((more & WS_EX_NOREDIRECTIONBITMAP) != 0 && (GetWindowLongPtr(h, GWL_STYLE) & WS_CAPTION) != WS_CAPTION) return null;
        if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return null;
        // Without the invisible border that Windows adds for resizing.
        PixelRect frame = DwmGetWindowAttribute(h, DWMWA_EXTENDED_FRAME_BOUNDS, out RECT real, Marshal.SizeOf<RECT>()) == 0 ? ToRect(real) : ToRect(r);
        int region = GetWindowRgnBox(h, out RECT box);
        if (region == 0) return frame;
        if (region != SIMPLEREGION) return null;
        return new PixelRect(Math.Max(frame.Left, r.Left + box.Left), Math.Max(frame.Top, r.Top + box.Top), Math.Min(frame.Right, r.Left + box.Right), Math.Min(frame.Bottom, r.Top + box.Bottom));
    }

    private WindowKind KindOf(nint h)
    {
        if (h == hwnd) return WindowKind.Panel;
        if (!IsWindowVisible(h) || IsIconic(h)) return WindowKind.Ignored;
        if (!GetWindowRect(h, out RECT r) || r.Right <= r.Left || r.Bottom <= r.Top) return WindowKind.Ignored;
        string name = ClassOf(h);
        if (name is "Progman" or "WorkerW") return WindowKind.Desktop;
        if (name is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return WindowKind.Ignored;
        if (((long)GetWindowLongPtr(h, GWL_EXSTYLE) & WS_EX_TOOLWINDOW) != 0) return WindowKind.Ignored;
        if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return WindowKind.Ignored;
        return WindowKind.App;
    }

    public void Dispose()
    {
        watch.Stop();
        settle.Stop();
        foreach (nint each in (nint[])[hook, moveHook, minimizeHook]) if (each != 0) UnhookWinEvent(each);
        hook = moveHook = minimizeHook = 0;
        if (power != 0) UnregisterPowerSettingNotification(power);
        power = 0;
        if (hwnd != 0) WTSUnRegisterSessionNotification(hwnd);
        source?.RemoveHook(OnMessage);
    }
}
