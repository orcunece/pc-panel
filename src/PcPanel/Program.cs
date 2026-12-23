using System.IO;
using System.Windows;
using PcPanel.Core;

namespace PcPanel;

internal static class Program
{
    /// <summary>The version from the project file, such as 0.3.2.</summary>
    public static string Version { get; } = typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "";

    [STAThread]
    private static int Main(string[] args)
    {
        if (args is ["--pictures", string folder, .. string[] names])
        {
            try { Demo.Run(folder, names); File.WriteAllText(Path.Combine(folder, "done.txt"), "ok"); return 0; }
            catch (Exception e) { File.WriteAllText(Path.Combine(folder, "done.txt"), e.ToString()); return 1; }
        }
        // Beside the panel that runs: before the look whether there is one.
        if (ChooseRequest.From(args) is ChooseRequest request) return FileChooser.Answer(request);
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
        bool first = Store.IsNew;
        Settings settings = Store.Load();
        // The panel always starts with the cards. Only here: reading settings while it runs must not close Details.
        if (settings.DetailsOpen)
        {
            settings.DetailsOpen = false;
            Store.Save(settings);
        }
        Texts.Language = settings.Language;
        Store.Log($"start {typeof(Program).Assembly.GetName().Version}, Windows {Environment.OSVersion.Version}");
        if (first)
        {
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var welcome = new FirstStart(settings);
            welcome.ShowDialog();
            if (!welcome.Finished) return 0;
            Store.Save(settings);
        }
        Store.ApplyStart(settings.StartWithWindows);
        _ = Task.Run(Store.RemoveOldCopy);
        var panel = new PanelWindow(settings);
        app.MainWindow = panel;
        app.ShutdownMode = ShutdownMode.OnMainWindowClose;
        app.Run(panel);
        single.ReleaseMutex();
        return 0;
    }
}
