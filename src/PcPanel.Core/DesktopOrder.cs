namespace PcPanel.Core;

public enum WindowKind { Panel, Desktop, App, Ignored }

public enum OrderAction { None, SendBehindApps, LiftOverDesktop }

public static class DesktopOrder
{
    /// <summary>
    /// Decides how to keep the panel directly above the desktop. The list is the current window
    /// order from top to bottom.
    /// Win+D lifts the desktop over the panel: put the panel right above the desktop.
    /// When windows come back they can be under the panel: move the panel down to the desktop.
    /// </summary>
    public static OrderAction Decide(IReadOnlyList<WindowKind> topToBottom)
    {
        int panel = -1, desktop = -1;
        for (int i = 0; i < topToBottom.Count; i++)
        {
            if (panel < 0 && topToBottom[i] == WindowKind.Panel) panel = i;
            if (desktop < 0 && topToBottom[i] == WindowKind.Desktop) desktop = i;
        }
        if (panel < 0) return OrderAction.None;
        if (desktop >= 0 && desktop < panel) return OrderAction.LiftOverDesktop;
        int end = desktop >= 0 ? desktop : topToBottom.Count;
        for (int i = panel + 1; i < end; i++)
            if (topToBottom[i] == WindowKind.App) return OrderAction.SendBehindApps;
        return OrderAction.None;
    }
}
