using System.IO;
using System.Windows;
using PcPanel.Core;

namespace PcPanel;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args is ["--pictures", string folder])
        {
            try { Demo.Run(folder); File.WriteAllText(Path.Combine(folder, "done.txt"), "ok"); return 0; }
            catch (Exception e) { File.WriteAllText(Path.Combine(folder, "done.txt"), e.ToString()); return 1; }
        }
        using var single = new Mutex(false, @"Local\PcPanel.Panel");
        try { if (!single.WaitOne(0)) return 0; }
        catch (AbandonedMutexException) { }
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose, Resources = Styles.Load() };
        int errors = 0;
        app.DispatcherUnhandledException += (_, e) =>
        {
            // One failed part must not take the panel down; a flood of errors ends it.
            Store.Log("ERROR " + e.Exception);
            e.Handled = ++errors < 20;
        };
        Settings settings = Store.Load();
        Texts.Language = settings.Language;
        Store.Log($"start {typeof(Program).Assembly.GetName().Version}, Windows {Environment.OSVersion.Version}");
        Store.ApplyStart(settings.StartWithWindows);
        app.Run(new PanelWindow(settings));
        single.ReleaseMutex();
        return 0;
    }
}
